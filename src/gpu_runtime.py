"""Load bundled GPU libraries before creating CUDA sessions on Windows."""
import ctypes
import glob
import os
import sys

_handles = []
_loaded = False


def prepare():
    global _loaded
    if _loaded:
        return
    root = os.path.join(os.path.dirname(sys.executable), "Lib", "site-packages")
    # PyTorch ships a tested CUDA/cuDNN combination; prefer it over unrelated pip DLLs.
    torch_lib = os.path.join(root, "torch", "lib")
    directories = ([torch_lib] if os.path.isdir(torch_lib) else [])
    directories += glob.glob(os.path.join(root, "nvidia", "*", "bin"))
    for directory in directories:
        _handles.append(os.add_dll_directory(directory))
    os.environ["PATH"] = os.pathsep.join(directories) + os.pathsep + os.environ.get("PATH", "")
    if os.path.isdir(torch_lib):
        import torch
    else:
        # cuDNN loads sub-libraries lazily. Keep directory handles for process lifetime.
        for pattern in ("cudart64*.dll", "cublasLt64*.dll", "cublas64*.dll", "cufft64*.dll", "cudnn*64_9.dll"):
            for directory in directories:
                for dll in glob.glob(os.path.join(directory, pattern)):
                    try:
                        _handles.append(ctypes.WinDLL(dll))
                    except OSError:
                        pass
    _loaded = True


def inspect():
    import json
    result = {"cuda": False, "name": "CPU", "memory_mb": 0, "error": ""}
    try:
        prepare()
        import torch
        if torch.cuda.is_available():
            device = torch.cuda.get_device_properties(0)
            x = torch.randn((1, 3, 32, 32), device="cuda")
            torch.nn.functional.conv2d(x, torch.ones((4, 3, 3, 3), device="cuda"))
            torch.cuda.synchronize()
            result.update(cuda=True, name=device.name, memory_mb=device.total_memory // 1048576)
        else:
            result["error"] = "CUDA device unavailable"
    except Exception as exc:
        result["error"] = str(exc)
    print(json.dumps(result, ensure_ascii=True), flush=True)


if __name__ == "__main__":
    inspect()
