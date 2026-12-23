"""Desenha src/icone.ico. Precisa do Pillow (pip install pillow)."""
from pathlib import Path
from PIL import Image, ImageDraw

im = Image.new("RGBA", (1024, 1024))
d = ImageDraw.Draw(im)
d.rounded_rectangle((20, 20, 1004, 1004), 210, fill="#1769aa")
d.rounded_rectangle((300, 150, 724, 420), 30, fill="#bfe0f7")
d.rounded_rectangle((160, 350, 864, 680), 70, fill="white")
d.ellipse((740, 420, 800, 480), fill="#2eb67d")
for x in (190, 420, 650):
    d.rounded_rectangle((x, 590, x + 184, 880), 24, fill="#ffd166", outline="#1769aa", width=18)
im.save(Path(__file__).parent.parent / "src" / "icone.ico", sizes=[(n, n) for n in (16, 20, 24, 32, 48, 64, 128, 256)])

# faixa lateral do instalador (164 x 314, formato exigido pelo NSIS)
faixa = Image.new("RGB", (164, 314), "#1769aa")
logo = im.resize((120, 120), Image.LANCZOS)
faixa.paste(logo, (22, 90), logo)
faixa.save(Path(__file__).parent.parent / "instalador" / "faixa.bmp")
