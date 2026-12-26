"""
lama_inpaint.py —— 用 LaMa 模型修补视频里的指定区域（去字幕用）

用法：
  python lama_inpaint.py <输入视频> <输出视频> <BoxesJson> <模型路径> <宽> <高> <帧率>

BoxesJson 形如 "[[x,y,w,h],[x,y,w,h]]"（视频像素坐标）

原理：逐帧把每个擦除区连同周围上下文裁出来交给 LaMa 重建，再把重建结果贴回原处。
      和 ffmpeg 的 delogo/拉伸完全不是一个路子——模型是"理解"周围画面后重新画出来的，
      所以不会有糊块、色阶断层、拉伸条纹这类硬痕迹。
"""
import sys, os, json, subprocess
import numpy as np
import cv2
import onnxruntime as ort

FFMPEG = None
FFPROBE = None


def log(msg):
    print(msg, file=sys.stderr, flush=True)


def _setup_cuda_dlls():
    """onnxruntime-gpu 需要 CUDA/cuDNN 的 dll，pip 装的 nvidia-* 包里带着，手动加进搜索路径"""
    import site, glob
    dirs = []
    for sp in site.getsitepackages() + [site.getusersitepackages()]:
        if not sp or not os.path.isdir(sp):
            continue
        dirs += glob.glob(os.path.join(sp, 'nvidia', '*', 'bin'))
        dirs += glob.glob(os.path.join(sp, 'nvidia', '*', 'bin', 'x64'))
    for d in dirs:
        try:
            os.add_dll_directory(d)
        except Exception:
            pass
        os.environ['PATH'] = d + os.pathsep + os.environ.get('PATH', '')
    return dirs


def _try_session(model_path, providers, so):
    try:
        return ort.InferenceSession(model_path, sess_options=so, providers=providers)
    except Exception as e:
        log('  ' + providers[0] + ' 不可用: ' + str(e)[:180])
        return None


def pick_session(model_path, use_gpu=True):
    so = ort.SessionOptions()
    so.graph_optimization_level = ort.GraphOptimizationLevel.ORT_ENABLE_ALL
    avail = ort.get_available_providers()
    log('可用 providers: ' + ', '.join(avail))

    sess = None
    if use_gpu:
        if 'CUDAExecutionProvider' in avail:
            dlls = _setup_cuda_dlls()
            log('CUDA dll 目录: ' + str(len(dlls)) + ' 个')
            sess = _try_session(model_path, ['CUDAExecutionProvider', 'CPUExecutionProvider'], so)
        elif 'DmlExecutionProvider' in avail:
            so.enable_mem_pattern = False
            so.execution_mode = ort.ExecutionMode.ORT_SEQUENTIAL
            sess = _try_session(model_path, ['DmlExecutionProvider', 'CPUExecutionProvider'], so)
    if sess is None:
        sess = ort.InferenceSession(model_path, sess_options=so, providers=['CPUExecutionProvider'])
        log('推理设备: CPU')

    # 真跑一次确认（有的机器 provider 建得起来但一跑就挂）
    try:
        dummy_img = np.zeros((1, 3, 512, 512), np.float32)
        dummy_mask = np.zeros((1, 1, 512, 512), np.float32)
        sess.run(None, {sess.get_inputs()[0].name: dummy_img, sess.get_inputs()[1].name: dummy_mask})
        log('推理设备就绪: ' + sess.get_providers()[0])
    except Exception as e:
        log('GPU 试跑失败，退回 CPU: ' + str(e)[:150])
        sess = ort.InferenceSession(model_path, sess_options=so, providers=['CPUExecutionProvider'])
        log('推理设备: CPU')
    ins = sess.get_inputs()
    log('模型输入: ' + ', '.join(f'{i.name}{i.shape}' for i in ins))
    img_name = ins[0].name
    mask_name = ins[1].name if len(ins) > 1 else None
    return sess, img_name, mask_name


def inpaint_region(sess, img_name, mask_name, frame, x, y, bw, bh):
    """裁区域 + 上下文，交给模型重建，只把遮罩内的像素贴回"""
    h, w = frame.shape[:2]
    pad = max(48, int(max(bw, bh) * 0.6))
    x0 = max(0, x - pad); y0 = max(0, y - pad)
    x1 = min(w, x + bw + pad); y1 = min(h, y + bh + pad)
    crop = frame[y0:y1, x0:x1]
    ch, cw = crop.shape[:2]

    mask = np.zeros((ch, cw), np.uint8)
    mx0 = max(0, x - x0); my0 = max(0, y - y0)
    mask[my0:my0 + bh, mx0:mx0 + bw] = 255

    # LaMa ONNX 固定 512x512 输入：整块拉伸进去，出来再拉回原尺寸
    img_r = cv2.resize(crop, (512, 512), interpolation=cv2.INTER_AREA)
    mask_r = cv2.resize(mask, (512, 512), interpolation=cv2.INTER_NEAREST)

    inp = img_r[:, :, ::-1].astype(np.float32) / 255.0        # BGR -> RGB
    inp = np.transpose(inp, (2, 0, 1))[None]
    m = (mask_r > 127).astype(np.float32)[None, None]

    feed = {img_name: inp}
    if mask_name:
        feed[mask_name] = m
    out = sess.run(None, feed)[0]
    out = out[0].transpose(1, 2, 0)
    out = np.clip(out, 0, 255).astype(np.uint8)[:, :, ::-1]   # 模型输出已经是 0-255
    out = cv2.resize(out, (cw, ch), interpolation=cv2.INTER_LINEAR)

    crop_out = np.where(mask[:, :, None] > 0, out, crop)
    frame[y0:y1, x0:x1] = crop_out
    return frame


def main():
    global FFMPEG, FFPROBE
    if len(sys.argv) < 8:
        log('参数不足')
        return 2
    src, dst, boxes_json, model_path = sys.argv[1], sys.argv[2], sys.argv[3], sys.argv[4]
    W, H, FPS = int(sys.argv[5]), int(sys.argv[6]), sys.argv[7]
    FFMPEG, FFPROBE = sys.argv[8], sys.argv[9]

    boxes = json.loads(boxes_json)
    use_gpu = True
    if len(sys.argv) > 10:
        use_gpu = (sys.argv[10].lower() in ('1', 'gpu', 'true'))
    prog_path = sys.argv[11] if len(sys.argv) > 11 else None
    total_frames = int(sys.argv[12]) if len(sys.argv) > 12 else 0
    sess, img_name, mask_name = pick_session(model_path, use_gpu)

    read = subprocess.Popen(
        [FFMPEG, '-v', 'error', '-i', src, '-f', 'rawvideo', '-pix_fmt', 'bgr24', '-'],
        stdout=subprocess.PIPE, bufsize=10 ** 8)
    write = subprocess.Popen(
        [FFMPEG, '-v', 'error', '-y',
         '-f', 'rawvideo', '-pix_fmt', 'bgr24', '-s', f'{W}x{H}', '-r', FPS, '-i', '-',
         '-i', src,
         '-map', '0:v', '-map', '1:a?',
         '-c:v', 'libx264', '-crf', '18', '-preset', 'medium', '-pix_fmt', 'yuv420p',
         '-c:a', 'copy', '-shortest', '-movflags', '+faststart', dst],
        stdin=subprocess.PIPE, bufsize=10 ** 8)

    frame_bytes = W * H * 3
    n = 0
    while True:
        buf = read.stdout.read(frame_bytes)
        if not buf or len(buf) < frame_bytes:
            break
        frame = np.frombuffer(buf, np.uint8).reshape(H, W, 3).copy()
        for bx, by, bw, bh in boxes:
            frame = inpaint_region(sess, img_name, mask_name, frame, int(bx), int(by), int(bw), int(bh))
        write.stdin.write(frame.tobytes())
        n += 1
        if n % 3 == 0 or (total_frames and n >= total_frames):
            if prog_path:
                try:
                    with open(prog_path, 'w', encoding='utf-8') as f:
                        f.write(f'frame={n}\ntotal={total_frames}\n')
                except Exception:
                    pass
            if n % 60 == 0:
                log(f'已处理 {n}/{total_frames} 帧')

    read.stdout.close()
    write.stdin.close()
    read.wait()
    write.wait()
    if write.returncode != 0:
        log(f'写视频失败: {write.returncode}')
        return 3
    log(f'完成，共 {n} 帧')
    return 0


if __name__ == '__main__':
    sys.exit(main())
