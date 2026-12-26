import json
import os
import sys
import time

root = sys.argv[1]
worker = sys.argv[2]
sys.path.insert(0, worker)
from gpu_runtime import prepare
prepare()
import torch
import torchvision
import onnxruntime as ort
import numpy as np

result = {"torch": torch.__version__, "torchvision": torchvision.__version__, "cuda": torch.cuda.is_available()}
assert result["cuda"], "CUDA unavailable"
result["gpu"] = torch.cuda.get_device_name(0)
x = torch.rand((1, 3, 32, 32), device="cuda")
torch.nn.functional.conv2d(x, torch.rand((4, 3, 3, 3), device="cuda"))
torch.cuda.synchronize()
options = ort.SessionOptions()
options.log_severity_level = 3
options.intra_op_num_threads = 4
session = ort.InferenceSession(os.path.join(root, "models", "lama_fp32.onnx"), sess_options=options, providers=["CUDAExecutionProvider", "CPUExecutionProvider"])
session.disable_fallback()
names = [i.name for i in session.get_inputs()]
feed = {names[0]: np.zeros((1, 3, 512, 512), np.float32), names[1]: np.zeros((1, 1, 512, 512), np.float32)}
session.run(None, feed)
start = time.perf_counter()
session.run(None, feed)
result["lama_second_inference_ms"] = round((time.perf_counter() - start) * 1000)
result["onnx_providers"] = session.get_providers()
assert result["onnx_providers"][0] == "CUDAExecutionProvider"
print(json.dumps(result, indent=2))
