import ctypes
import os
from pathlib import Path
import sys


def publish(stage, destination):
    if stage.is_symlink() or destination.is_symlink() or not (stage / "Contents/MacOS/SimsSDL").is_file():
        raise ValueError("Expected a complete staged Plumbob Engine app and a local destination.")
    if not destination.exists():
        stage.rename(destination)
        return
    if not (destination / "Contents/Info.plist").is_file():
        raise ValueError(f"Unexpected app directory: {destination}")
    if sys.platform != "darwin":
        raise RuntimeError("Swapping signed app bundles requires macOS.")
    swap = ctypes.CDLL(None, use_errno=True).renamex_np
    swap.argtypes = [ctypes.c_char_p, ctypes.c_char_p, ctypes.c_uint]
    swap.restype = ctypes.c_int
    rename_swap = 0x00000002
    if swap(os.fsencode(stage), os.fsencode(destination), rename_swap):
        code = ctypes.get_errno()
        raise OSError(code, os.strerror(code), destination)


if __name__ == "__main__":
    publish(Path(sys.argv[1]), Path(sys.argv[2]))
