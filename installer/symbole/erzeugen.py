"""Erzeugt die Programmsymbole für Windows und Mac, gleich wie wwwroot/bilder/symbol.svg. Braucht Pillow."""
from pathlib import Path
from PIL import Image, ImageDraw

HIER = Path(__file__).parent
S = 64  # Bildpunkte je Einheit des SVG (32 x 32), danach verkleinert
GRUEN = "#92D93F"

bild = Image.new("RGBA", (32 * S, 32 * S))
z = ImageDraw.Draw(bild)
z.rounded_rectangle((0, 0, 32 * S - 1, 32 * S - 1), 6 * S, fill="#000")
z.line((9 * S, 9 * S, 23 * S, 23 * S), GRUEN, 3 * S)
z.line((23 * S, 9 * S, 9 * S, 23 * S), GRUEN, 3 * S)
for x, y in ((5, 5), (20, 5), (5, 20), (20, 20)):
    z.rectangle((x * S, y * S, (x + 7) * S - 1, (y + 7) * S - 1), GRUEN)

bild.resize((256, 256), Image.LANCZOS).save(HIER / "AssessmentAssistent.ico", sizes=[(n, n) for n in (16, 24, 32, 48, 64, 128, 256)])

# Mac-Symbole haben rundum etwas Rand
mac = Image.new("RGBA", (1024, 1024))
mac.alpha_composite(bild.resize((824, 824), Image.LANCZOS), (100, 100))
mac.save(HIER / "AssessmentAssistent.icns")
