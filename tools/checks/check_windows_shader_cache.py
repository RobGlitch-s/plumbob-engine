import os
from pathlib import Path
import sys
import tempfile
import unittest
from unittest.mock import patch

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import build_windows_shaders as shaders


class CacheTests(unittest.TestCase):
    def test_shader_pairs(self):
        with tempfile.TemporaryDirectory() as folder, patch.dict(os.environ, SystemRoot=folder):
            root = Path(folder)
            system = root / "System32"
            system.mkdir()
            (system / "d3dcompiler_47.dll").write_bytes(b"fxc")
            dxc = root / "dxc.exe"
            for name in ("dxc.exe", "dxcompiler.dll", "dxil.dll"):
                (root / name).write_bytes(b"compiler")
            source, output, cache = root / "inputs", root / "outputs", root / "cache"
            source.mkdir()
            for name in ("a.vert.hlsl", "b.frag.hlsl"):
                (source / name).write_bytes(b"original")
            compiled = []

            def compile_shader(args, check):
                self.assertTrue(check)
                if args[1] == "--compile-dxbc":
                    for shader in args[2].glob("*.hlsl"):
                        compiled.append(shader.name)
                        (args[3] / (shader.stem + ".dxbc")).write_bytes(b"DXBCSHEX" + shader.read_bytes())
                else:
                    self.assertEqual(args[2], "vs_6_0" if args[-1].stem.endswith(".vert") else "ps_6_0")
                    args[-2].write_bytes(b"DXBCDXIL" + args[-1].read_bytes())

            def run(expected):
                compiled.clear()
                with patch.object(shaders.subprocess, "run", compile_shader):
                    shaders.build(root / "client", dxc, source, output, cache)
                self.assertCountEqual(compiled, expected)

            both = ["a.vert.hlsl", "b.frag.hlsl"]
            run(both)
            (output / "a.vert.dxbc").unlink()
            run([])
            self.assertEqual((output / "a.vert.dxbc").read_bytes(), b"DXBCSHEXoriginal")
            (source / both[1]).write_bytes(b"edited")
            run([both[1]])
            self.assertEqual((output / "b.frag.dxil").read_bytes(), b"DXBCDXILedited")
            next(cache.rglob("a.vert.dxil")).unlink()
            run([both[0]])
            next(cache.rglob("a.vert.dxbc")).write_bytes(b"DXBCSHEXcorrupt")
            run([both[0]])
            (root / "dxcompiler.dll").write_bytes(b"updated")
            run(both)


if __name__ == "__main__":
    unittest.main()
