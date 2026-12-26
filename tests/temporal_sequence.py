"""Exercise ProPainter's maximum window and verify audio/frame preservation."""
import json
import os
import subprocess
import sys
import numpy as np

assets, build, data = sys.argv[1:]
source = os.path.join(data, "tests", "sample source 中文.mp4")
output = os.path.join(data, "upgrade", "propainter-full.mkv")
ffmpeg = os.path.join(assets, "bin", "ffmpeg.exe")
ffprobe = os.path.join(assets, "bin", "ffprobe.exe")
if os.path.exists(output):
    os.remove(output)
command = [sys.executable, "-X", "utf8", os.path.join(build, "temporal_inpaint.py"), source, output,
           "[[64,134,196,32]]", assets, "320", "180", "12/1", ffmpeg, ffprobe,
           "1", "0", "0", "20", "veryfast", "4", "3", "propainter", "h264_nvenc"]
result = subprocess.run(command, capture_output=True, encoding="utf-8", timeout=240)
print(result.stdout)
assert result.returncode == 0, result.stderr

def probe(path):
    return json.loads(subprocess.check_output([ffprobe, "-v", "error", "-count_frames", "-show_streams", "-of", "json", path]))

streams = probe(output)["streams"]
video = next(s for s in streams if s["codec_type"] == "video")
assert int(video["nb_read_frames"]) == 24
assert (video["width"], video["height"]) == (320, 180)

def audio_hash(path):
    return subprocess.check_output([ffmpeg, "-v", "error", "-i", path, "-map", "0:a:0", "-c", "copy", "-f", "hash", "-hash", "sha256", "-"])

assert audio_hash(source) == audio_hash(output), "Full-video audio packets changed"
print("PASS ProPainter 24 frames across overlapping windows; exact frame count, dimensions and unchanged audio packets")

def first_frame(path):
    return np.frombuffer(subprocess.check_output([ffmpeg, "-v", "error", "-i", path, "-frames:v", "1", "-f", "rawvideo", "-pix_fmt", "rgb24", "-"]), np.uint8).reshape(180, 320, 3)

before = first_frame(source)
white = np.all(before[134:166, 64:260] > 180, axis=2).sum()
assert white > 40
for engine in (1, 3, 4):
    path = os.path.join(data, "upgrade", "model-" + str(engine) + ".mkv")
    after = first_frame(path)
    remaining = np.all(after[134:166, 64:260] > 180, axis=2).sum()
    assert remaining < white * .3, (engine, white, remaining)
    outside = np.ones((180, 320), dtype=bool)
    outside[128:172, 58:266] = False
    error = np.abs(after.astype(float) - before.astype(float))[outside].mean()
    assert error < 5, (engine, error)
    assert any(s["codec_type"] == "audio" for s in probe(path)["streams"])
    print(f"PASS engine {engine}: subtitle white pixels {white} -> {remaining}; outside-mask mean error {error:.2f}; audio retained")
