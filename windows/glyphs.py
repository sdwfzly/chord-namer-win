"""Optional asset refresh. Run from the repo root with fonttools and brotli."""
from pathlib import Path
import base64
import io
import re

from fontTools.ttLib import TTFont
from fontTools.pens.svgPathPen import SVGPathPen

source = Path("native/Resources/vexflow.js").read_text(encoding="utf8")
data = re.search(r'"Bravura","data:font/woff2;[^"]*?base64,([^"]+)', source)[1]
font = TTFont(io.BytesIO(base64.b64decode(data)))
assert font["head"].unitsPerEm == 1000
glyphs = font.getGlyphSet()
with Path("windows/symbols.txt").open("w", encoding="ascii") as out:
    for code in (0xE050, 0xE062, 0xE0A4, 0xE260, 0xE262, 0xE263, 0xE264):
        pen = SVGPathPen(glyphs)
        glyphs[font.getBestCmap()[code]].draw(pen)
        print(pen.getCommands(), file=out)
