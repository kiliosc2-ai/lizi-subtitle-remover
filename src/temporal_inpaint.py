"""Bounded-memory adapters for the original STTN and ProPainter models.

Only masked pixels are composited back at source resolution. Adjacent frame
context is retained across overlapping windows; model inputs are cropped ROIs.
"""
import collections
import json
import os
import subprocess
import sys
import threading

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

import cv2
import numpy as np

from gpu_runtime import prepare
from lama_inpaint import drain, log, read_frame


class TemporalModel:
    def __init__(self, name, root, gpu):
        if gpu:
            prepare()
        import torch
        self.torch = torch
        torch.set_num_threads(max(1, min(6, (os.cpu_count() or 4) // 2)))
        self.device = torch.device("cuda" if gpu and torch.cuda.is_available() else "cpu")
        self.name = name
        self.half = self.device.type == "cuda" and name == "propainter"
        torch.backends.cudnn.benchmark = False
        vendor = os.path.join(root, "vendor", "STTN" if name == "sttn" else "ProPainter")
        sys.path.insert(0, vendor)
        if name == "sttn":
            from model.sttn import InpaintGenerator
            self.model = InpaintGenerator(init_weights=False)
            checkpoint = torch.load(os.path.join(root, "models", "sttn", "sttn.pth"), map_location="cpu", weights_only=True)
            self.model.load_state_dict(checkpoint.get("netG", checkpoint))
            self.model = self.model.to(self.device).eval()
            self.size = (432, 240)
        else:
            from model.modules.flow_comp_raft import RAFT_bi
            from model.recurrent_flow_completion import RecurrentFlowCompleteNet
            from model.propainter import InpaintGenerator
            weights = os.path.join(root, "models", "propainter")
            self.raft = RAFT_bi(os.path.join(weights, "raft-things.pth"), self.device).eval()
            self.flow = RecurrentFlowCompleteNet(os.path.join(weights, "recurrent_flow_completion.pth")).to(self.device).eval()
            self.model = InpaintGenerator(model_path=os.path.join(weights, "ProPainter.pth")).to(self.device).eval()
            if self.half:
                self.flow.half()
                self.model.half()
            self.size = (512, 256)
        log("模型：" + name + " · 实际设备：" + (torch.cuda.get_device_name(0) if self.device.type == "cuda" else "CPU"))
        if gpu and self.device.type != "cuda":
            log("GPU 不可用，时序模型正在使用 CPU。")

    def predict(self, crops, mask):
        torch = self.torch
        frames = np.stack([cv2.resize(crop[:, :, ::-1], self.size) for crop in crops]).astype(np.float32) / 127.5 - 1
        images = torch.from_numpy(frames.transpose(0, 3, 1, 2)).unsqueeze(0).to(self.device)
        small_mask = cv2.resize(mask, self.size, interpolation=cv2.INTER_NEAREST)
        masks = torch.from_numpy((small_mask > 0).astype(np.float32)).view(1, 1, 1, self.size[1], self.size[0]).repeat(1, len(crops), 1, 1, 1).to(self.device)
        with torch.inference_mode():
            if self.name == "sttn":
                n = len(crops)
                feat = self.model.encoder((images * (1 - masks)).view(n, 3, self.size[1], self.size[0]))
                feat = self.model.infer(feat, masks[0])
                result = torch.tanh(self.model.decoder(feat))
            else:
                # RAFT is kept in float32; completed flow and transformer use fp16 on CUDA.
                flows = self.raft(images, iters=12)
                if self.half:
                    images, masks = images.half(), masks.half()
                    flows = tuple(item.half() for item in flows)
                completed, _ = self.flow.forward_bidirect_flow(flows, masks)
                completed = self.flow.combine_flow(flows, completed, masks)
                propagated, remaining = self.model.img_propagation(images * (1 - masks), completed, masks, "nearest")
                n = len(crops)
                propagated = propagated.view(1, n, 3, self.size[1], self.size[0])
                remaining = remaining.view(1, n, 1, self.size[1], self.size[0])
                updated = images * (1 - masks) + propagated * masks
                result = self.model(updated, completed, masks, remaining, n).view(n, 3, self.size[1], self.size[0])
            return ((result.float().clamp(-1, 1) + 1) * 127.5).cpu().permute(0, 2, 3, 1).numpy().astype(np.uint8)[:, :, :, ::-1]


def repair_window(model, frames, boxes, feather):
    height, width = frames[0].shape[:2]
    output = [frame.copy() for frame in frames]
    for x, y, bw, bh in boxes:
        pad = max(48, int(max(bw, bh) * 0.45))
        left, top = max(0, x - pad), max(0, y - pad)
        right, bottom = min(width, x + bw + pad), min(height, y + bh + pad)
        cw, ch = right - left, bottom - top
        alpha = np.zeros((ch, cw), np.float32)
        for spread in range(feather, -1, -1):
            a, b = max(0, x - left - 2 - spread), max(0, y - top - 2 - spread)
            c, d = min(cw, x + bw - left + 2 + spread), min(ch, y + bh - top + 2 + spread)
            alpha[b:d, a:c] = (feather - spread + 1) / (feather + 1)
        crops = [frame[top:bottom, left:right] for frame in frames]
        padded = crops if len(crops) > 1 else crops * 2
        prediction = model.predict(padded, (alpha > 0).astype(np.uint8))
        blend = alpha[:, :, None]
        for i, image in enumerate(output):
            recovered = cv2.resize(prediction[i], (cw, ch), interpolation=cv2.INTER_CUBIC)
            original = image[top:bottom, left:right]
            image[top:bottom, left:right] = np.clip(recovered * blend + original * (1 - blend), 0, 255).astype(np.uint8)
    return output


def windows(stream, frame_size, width, height, chunk=8, context=2):
    buffer = []
    left_context = 0
    while True:
        eof = False
        while len(buffer) < left_context + chunk + context:
            raw = read_frame(stream, frame_size)
            if raw is None:
                eof = True
                break
            buffer.append(np.frombuffer(raw, np.uint8).reshape(height, width, 3).copy())
        if len(buffer) <= left_context:
            return
        count = min(chunk, len(buffer) - left_context)
        yield buffer, left_context, count
        if eof and left_context + count == len(buffer):
            return
        boundary = left_context + count
        retained = min(context, boundary)
        buffer = buffer[boundary - retained:]
        left_context = retained


def main():
    # Same base protocol as LaMa, plus engine name and the selected encoder.
    if len(sys.argv) != 19:
        raise ValueError("Expected temporal worker protocol v3")
    src, dst, boxes_json, root = sys.argv[1:5]
    width, height = int(sys.argv[5]), int(sys.argv[6])
    fps, ffmpeg = sys.argv[7], sys.argv[8]
    gpu = sys.argv[10] == "1"
    start, duration = float(sys.argv[11]), float(sys.argv[12])
    quality, preset, feather = int(sys.argv[13]), sys.argv[14], int(sys.argv[15])
    name, encoder = sys.argv[17], sys.argv[18]
    boxes = json.loads(boxes_json)
    if name not in ("sttn", "propainter") or sys.argv[16] != "3":
        raise ValueError("Invalid model protocol")
    if os.path.exists(dst) or not boxes:
        raise ValueError("Output exists or no selected regions")
    for x, y, w, h in boxes:
        if min(x, y) < 0 or min(w, h) < 4 or x + w > width or y + h > height:
            raise ValueError("Selection outside frame bounds")
    cv2.setNumThreads(1)
    model = TemporalModel(name, root, gpu)
    seek = ["-ss", str(start)] if start else []
    clip = ["-t", str(duration)] if duration else []
    decoder_args = [ffmpeg, "-hide_banner", "-loglevel", "error", "-nostdin"] + seek + ["-i", src] + clip + ["-map", "0:v:0", "-vf", "fps=" + fps, "-f", "rawvideo", "-pix_fmt", "bgr24", "pipe:1"]
    encoding = ["-c:v", "h264_nvenc", "-cq", str(quality), "-b:v", "0", "-preset", "p4"] if encoder == "h264_nvenc" else ["-c:v", "libx264", "-crf", str(quality), "-preset", preset]
    encoder_args = [ffmpeg, "-hide_banner", "-loglevel", "error", "-nostdin", "-n", "-f", "rawvideo", "-pix_fmt", "bgr24", "-s", f"{width}x{height}", "-r", fps, "-i", "pipe:0"] + seek + ["-i", src, "-map", "0:v:0", "-map", "1:a?", "-map_metadata", "1", "-sn"] + encoding + ["-pix_fmt", "yuv420p" if width % 2 == 0 and height % 2 == 0 else "yuv444p", "-c:a", "aac" if duration else "copy"] + clip
    if dst.lower().endswith((".mp4", ".mov")):
        encoder_args += ["-movflags", "+faststart"]
    encoder_args.append(dst)
    decoder = writer = None
    tails = [collections.deque(maxlen=25), collections.deque(maxlen=25)]
    threads = []
    try:
        decoder = subprocess.Popen(decoder_args, stdout=subprocess.PIPE, stderr=subprocess.PIPE, creationflags=subprocess.CREATE_NO_WINDOW)
        writer = subprocess.Popen(encoder_args, stdin=subprocess.PIPE, stderr=subprocess.PIPE, creationflags=subprocess.CREATE_NO_WINDOW)
        for proc, tail in zip((decoder, writer), tails):
            thread = threading.Thread(target=drain, args=(proc.stderr, tail), daemon=True)
            thread.start()
            threads.append(thread)
        count = 0
        chunk = max(2, min(8, 180 * 1024 * 1024 // (width * height * 3)))
        for frames, offset, length in windows(decoder.stdout, width * height * 3, width, height, chunk):
            log(f"{name} 正在处理第 {count + 1}–{count + length} 帧")
            recovered = repair_window(model, frames, boxes, feather)
            for frame in recovered[offset:offset + length]:
                writer.stdin.write(frame.tobytes())
                count += 1
                print("frame=" + str(count), flush=True)
        decoder.stdout.close()
        writer.stdin.close()
        decoder.wait(timeout=30)
        writer.wait(timeout=120)
        for thread in threads:
            thread.join(timeout=5)
        if decoder.returncode or writer.returncode or count == 0:
            raise RuntimeError("Decoder or encoder failed: " + "\n".join(list(tails[0]) + list(tails[1])))
        log(f"{name} 完成，共 {count} 帧")
    finally:
        for proc in (decoder, writer):
            if proc is not None and proc.poll() is None:
                proc.kill()
                proc.wait(timeout=10)


if __name__ == "__main__":
    try:
        main()
    except Exception as exc:
        import traceback
        traceback.print_exc()
        print("时序修复失败：" + str(exc), file=sys.stderr, flush=True)
        sys.exit(1)
