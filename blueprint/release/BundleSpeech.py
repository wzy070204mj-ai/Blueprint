"""Bundle a private x64 CPython interpreter, offline worker and model."""
import shutil
import sys
import zipfile
from pathlib import Path

installed, stage = map(Path, sys.argv[1:])
assert sys.version_info[:2] == (3, 11) and sys.maxsize > 2**32
source = installed / "Speech"
dest = stage / "Speech"
runtime = dest / "runtime311"
runtime.mkdir(parents=True)

def copy(path, target):
    target.parent.mkdir(parents=True, exist_ok=True)
    shutil.copyfile(path, target)

for name in ("asr_worker.py", "sense-voice/model.int8.onnx", "sense-voice/tokens.txt"):
    copy(source / name, dest / name)
module = source / "lib/sherpa_onnx"
for pattern in ("*.py", "lib/*.dll", "lib/*.pyd"):
    for path in module.glob(pattern):
        copy(path, dest / path.relative_to(source))
copy(next((source/"lib").glob("sherpa_onnx-*.dist-info/LICENSE")), dest/"sherpa-LICENSE.txt")
python = Path(sys.base_prefix)
for name in ("python.exe", "python311.dll", "python3.dll", "LICENSE.txt", "vcruntime140.dll", "vcruntime140_1.dll"):
    copy(python/name, runtime/name)
for name in ("msvcp140.dll", "msvcp140_1.dll", "msvcp140_2.dll"):
    copy(stage/"BluePulse/_internal"/name, runtime/name)
for name in ("_bz2.pyd", "_lzma.pyd", "unicodedata.pyd"):
    copy(python/"DLLs"/name, runtime/name)
(runtime/"python311._pth").write_text("python311.zip\n.\n../lib\n", encoding="ascii")
lib = python / "Lib"
packages = ("collections", "encodings", "importlib", "json", "logging", "re", "urllib")
with zipfile.ZipFile(runtime/"python311.zip", "w", zipfile.ZIP_DEFLATED) as z:
    for path in sorted(lib.glob("*.py")):
        z.write(path, path.name)
    for package in packages:
        for path in sorted((lib/package).rglob("*.py")):
            z.write(path, path.relative_to(lib))
