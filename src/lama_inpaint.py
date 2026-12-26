"""Local LaMa worker. Parent owns process-tree cancellation and atomic delivery."""
import collections
import json
import os
import subprocess
import sys
import threading

# The bundled Windows Python uses isolated ._pth paths.
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

import cv2
import numpy as np
import onnxruntime as ort

DLL_HANDLES = []


def log(message):
    print("status=" + message, flush=True)


def session_for(model, gpu):
    if gpu:
        from gpu_runtime import prepare
        prepare()
    options = ort.SessionOptions()
    options.log_severity_level = 3
    options.intra_op_num_threads = max(1, min(6, (os.cpu_count() or 4) // 2))
    options.inter_op_num_threads = 1
    options.graph_optimization_level = ort.GraphOptimizationLevel.ORT_ENABLE_ALL
    providers = ["CPUExecutionProvider"]
    available = ort.get_available_providers()
    if gpu:
        if "CUDAExecutionProvider" in available:
            import glob
            import site
            for root in site.getsitepackages() + [site.getusersitepackages()]:
                for folder in glob.glob(os.path.join(root, "nvidia", "*", "bin")) + glob.glob(os.path.join(root, "nvidia", "*", "bin", "x64")):
                    try:
                        DLL_HANDLES.append(os.add_dll_directory(folder))
                    except OSError:
                        pass
            providers.insert(0, "CUDAExecutionProvider")
        elif "DmlExecutionProvider" in available:
            options.enable_mem_pattern = False
            options.execution_mode = ort.ExecutionMode.ORT_SEQUENTIAL
            providers.insert(0, "DmlExecutionProvider")
    try:
        session = ort.InferenceSession(model, sess_options=options, providers=providers)
        names = [item.name for item in session.get_inputs()]
        session.run(None, {names[0]: np.zeros((1, 3, 512, 512), np.float32), names[1]: np.zeros((1, 1, 512, 512), np.float32)})
    except Exception as exc:
        if providers == ["CPUExecutionProvider"]:
            raise
        log("GPU unavailable, using CPU: " + str(exc)[:200])
        session = ort.InferenceSession(model, sess_options=options, providers=["CPUExecutionProvider"])
    active = session.get_providers()[0]
    if gpu and active != "CUDAExecutionProvider" and active != "DmlExecutionProvider":
        log("GPU 未启用，当前实际使用 CPU；请查看设备检测结果。")
    log("实际推理设备：" + active)
    return session


def repair(session, frame, box, feather):
    x, y, width, height = box
    full_h, full_w = frame.shape[:2]
    padding = max(48, int(max(width, height) * 0.6)) + feather + 2
    left, top = max(0, x - padding), max(0, y - padding)
    right, bottom = min(full_w, x + width + padding), min(full_h, y + height + padding)
    crop = frame[top:bottom, left:right]
    crop_h, crop_w = crop.shape[:2]
    alpha = np.zeros((crop_h, crop_w), np.float32)
    for spread in range(feather, -1, -1):
        x0 = max(0, x - left - 2 - spread)
        y0 = max(0, y - top - 2 - spread)
        x1 = min(crop_w, x + width - left + 2 + spread)
        y1 = min(crop_h, y + height - top + 2 + spread)
        alpha[y0:y1, x0:x1] = (feather - spread + 1) / (feather + 1)
    mask = (alpha > 0).astype(np.uint8)
    image = cv2.resize(crop, (512, 512), interpolation=cv2.INTER_AREA)
    image = np.transpose(image[:, :, ::-1].astype(np.float32) / 255.0, (2, 0, 1))[None]
    mask = cv2.resize(mask, (512, 512), interpolation=cv2.INTER_NEAREST).astype(np.float32)[None, None]
    names = [item.name for item in session.get_inputs()]
    result = session.run(None, {names[0]: image, names[1]: mask})[0]
    result = np.clip(result[0].transpose(1, 2, 0), 0, 255).astype(np.uint8)[:, :, ::-1]
    result = cv2.resize(result, (crop_w, crop_h), interpolation=cv2.INTER_LINEAR)
    alpha = alpha[:, :, None]
    frame[top:bottom, left:right] = np.clip(result * alpha + crop * (1 - alpha), 0, 255).astype(np.uint8)


def drain(stream, tail):
    for line in iter(stream.readline, b""):
        tail.append(line.decode("utf-8", errors="replace").rstrip())


def read_frame(stream, size):
    chunks = []
    remaining = size
    while remaining:
        chunk = stream.read(remaining)
        if not chunk:
            if remaining != size:
                raise RuntimeError("Decoder returned a truncated frame")
            return None
        chunks.append(chunk)
        remaining -= len(chunk)
    return b"".join(chunks)


def main():
    if len(sys.argv) not in (17, 18):
        raise ValueError("Expected 16 worker arguments")
    src, dst, boxes_json, model = sys.argv[1:5]
    width, height = int(sys.argv[5]), int(sys.argv[6])
    fps, ffmpeg = sys.argv[7], sys.argv[8]
    gpu = sys.argv[10] == "1"
    start, duration = float(sys.argv[11]), float(sys.argv[12])
    quality, preset, feather = int(sys.argv[13]), sys.argv[14], int(sys.argv[15])
    encoder = sys.argv[17] if len(sys.argv) > 17 else "libx264"
    # Last argument is reserved for the protocol version.
    if sys.argv[16] != "2":
        raise ValueError("Unsupported worker protocol")
    boxes = json.loads(boxes_json)
    if not boxes or width < 4 or height < 4:
        raise ValueError("Invalid frame or selection")
    for x, y, w, h in boxes:
        if min(x, y) < 0 or min(w, h) < 4 or x + w > width or y + h > height:
            raise ValueError("Selection is outside the video")
    if os.path.exists(dst) or os.path.normcase(os.path.abspath(src)) == os.path.normcase(os.path.abspath(dst)):
        raise ValueError("Refusing to overwrite a file")
    cv2.setNumThreads(1)
    session = session_for(model, gpu)
    seek = ["-ss", str(start)] if start else []
    clip = ["-t", str(duration)] if duration else []
    decoder_args = [ffmpeg, "-hide_banner", "-loglevel", "error", "-nostdin"] + seek + ["-i", src] + clip + ["-map", "0:v:0", "-vf", "fps=" + fps, "-f", "rawvideo", "-pix_fmt", "bgr24", "pipe:1"]
    encoder_args = [ffmpeg, "-hide_banner", "-loglevel", "error", "-nostdin", "-n", "-f", "rawvideo", "-pix_fmt", "bgr24", "-s", f"{width}x{height}", "-r", fps, "-i", "pipe:0"] + seek + ["-i", src, "-map", "0:v:0", "-map", "1:a?", "-map_metadata", "1", "-sn", "-c:v", "libx264", "-crf", str(quality), "-preset", preset, "-pix_fmt", "yuv420p" if width % 2 == 0 and height % 2 == 0 else "yuv444p", "-c:a", "aac" if duration else "copy"] + clip
    if dst.lower().endswith((".mp4", ".mov")):
        encoder_args += ["-movflags", "+faststart"]
    encoder_args += [dst]
    if encoder == "h264_nvenc":
        at = encoder_args.index("-c:v")
        encoder_args[at:at + 6] = ["-c:v", "h264_nvenc", "-cq", str(quality), "-preset", "p4", "-b:v", "0"]
    read = write = None
    tails = [collections.deque(maxlen=30), collections.deque(maxlen=30)]
    threads = []
    try:
        read = subprocess.Popen(decoder_args, stdout=subprocess.PIPE, stderr=subprocess.PIPE, creationflags=subprocess.CREATE_NO_WINDOW)
        write = subprocess.Popen(encoder_args, stdin=subprocess.PIPE, stderr=subprocess.PIPE, creationflags=subprocess.CREATE_NO_WINDOW)
        for proc, tail in zip((read, write), tails):
            thread = threading.Thread(target=drain, args=(proc.stderr, tail), daemon=True)
            thread.start()
            threads.append(thread)
        count = 0
        while True:
            raw = read_frame(read.stdout, width * height * 3)
            if raw is None:
                break
            frame = np.frombuffer(raw, np.uint8).reshape(height, width, 3).copy()
            for box in boxes:
                repair(session, frame, box, feather)
            write.stdin.write(frame.tobytes())
            count += 1
            print("frame=" + str(count), flush=True)
        read.stdout.close()
        write.stdin.close()
        read.wait(timeout=30)
        write.wait(timeout=120)
        for thread in threads:
            thread.join(timeout=5)
        if read.returncode or write.returncode or count == 0:
            raise RuntimeError("Decoder/encoder failure: " + "\n".join(list(tails[0]) + list(tails[1])))
        log(f"Completed {count} frames")
    except Exception as exc:
        log(str(exc) + "\n" + "\n".join(list(tails[0]) + list(tails[1])))
        raise
    finally:
        for proc in (read, write):
            if proc is not None and proc.poll() is None:
                proc.kill()
                proc.wait(timeout=10)


if __name__ == "__main__":
    try:
        main()
    except Exception as error:
        log("AI repair failed: " + str(error))
        sys.exit(1)
