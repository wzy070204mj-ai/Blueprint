"""Reinsert embedded wallpaper textures from a clean Blueprint distribution."""
from pathlib import Path
import re, sys, shutil
bp = Path(__file__).resolve().parents[1]
out = Path(sys.argv[1])
for page in bp.glob("*.html"):
    target = out / page.name
    images = re.findall(r"data:image/[^;]+;base64,[a-zA-Z0-9+/=]+", target.read_text("utf-8-sig"))
    template = page.read_text("utf-8")
    if template.count("@@IMAGE@@") != len(images):
        raise ValueError(page.name)
    pieces = iter(images)
    target.write_text(re.sub("@@IMAGE@@", lambda m: next(pieces), template), encoding="utf-8")
for script in ("Seasons.js", "Horizon.js"):
    shutil.copyfile(bp / script, out / script)
