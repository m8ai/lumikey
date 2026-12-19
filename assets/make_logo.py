"""Erzeugt das Lumikey-Logo (PNG + Windows-ICO) ohne externe Grafikdateien.

Motiv: eine dunkle Tastenkappe mit leuchtendem "L" auf einem Farbverlauf
von Cyan über Violett zu Magenta – Licht (Lumi) + Taste (Key).

Aufruf:  python assets/make_logo.py
Ergebnis: assets/lumikey.png (1024 px), assets/lumikey-256.png und src/Lumikey.App/lumikey.ico
"""
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

ROOT = Path(__file__).resolve().parent.parent
SIZE = 1024
SS = 2  # Überabtastung für glatte Kanten
S = SIZE * SS

CYAN = np.array([0, 200, 255], dtype=float)
VIOLET = np.array([123, 92, 255], dtype=float)
MAGENTA = np.array([255, 79, 216], dtype=float)


def gradient(size: int) -> Image.Image:
    """Diagonaler Verlauf Cyan → Violett → Magenta (links oben → rechts unten)."""
    y, x = np.mgrid[0:size, 0:size] / (size - 1)
    t = np.clip((x + y) / 2, 0, 1)[..., None]
    first = CYAN + (VIOLET - CYAN) * np.clip(t * 2, 0, 1)
    second = VIOLET + (MAGENTA - VIOLET) * np.clip(t * 2 - 1, 0, 1)
    rgb = np.where(t < 0.5, first, second)
    return Image.fromarray(rgb.astype(np.uint8), "RGB").convert("RGBA")


def rounded_mask(size: int, box, radius: float) -> Image.Image:
    mask = Image.new("L", (size, size), 0)
    ImageDraw.Draw(mask).rounded_rectangle(box, radius=radius, fill=255)
    return mask


def draw_logo() -> Image.Image:
    u = S / 100  # 1 Einheit = 1 % der Kantenlänge
    canvas = Image.new("RGBA", (S, S), (0, 0, 0, 0))

    # Hintergrund: abgerundetes Quadrat mit Farbverlauf
    tile = (2 * u, 2 * u, 98 * u, 98 * u)
    canvas.paste(gradient(S), (0, 0), rounded_mask(S, tile, 22 * u))

    # Weicher Schatten unter der Tastenkappe
    shadow = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    ImageDraw.Draw(shadow).rounded_rectangle((21 * u, 25 * u, 79 * u, 85 * u), radius=13 * u, fill=(20, 10, 60, 150))
    canvas.alpha_composite(shadow.filter(ImageFilter.GaussianBlur(4 * u)))

    # Tastenkappe: Sockel (dunkel) und Oberseite (etwas heller)
    d = ImageDraw.Draw(canvas)
    d.rounded_rectangle((20 * u, 20 * u, 80 * u, 80 * u), radius=13 * u, fill=(17, 19, 26, 255))
    d.rounded_rectangle((26 * u, 23 * u, 74 * u, 69 * u), radius=10 * u, fill=(35, 38, 50, 255))

    # Leuchtendes "L": Glühen + heller Kern
    def letter(draw: ImageDraw.ImageDraw, color, grow: float = 0.0):
        draw.rounded_rectangle((37 * u - grow, 31 * u - grow, 45 * u + grow, 60 * u + grow), radius=4 * u + grow, fill=color)
        draw.rounded_rectangle((37 * u - grow, 52 * u - grow, 63 * u + grow, 60 * u + grow), radius=4 * u + grow, fill=color)

    glow = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    letter(ImageDraw.Draw(glow), (120, 230, 255, 255), grow=1.5 * u)
    canvas.alpha_composite(glow.filter(ImageFilter.GaussianBlur(3.5 * u)))
    letter(d, (240, 252, 255, 255))

    return canvas.resize((SIZE, SIZE), Image.LANCZOS)


def main() -> None:
    logo = draw_logo()
    assets = ROOT / "assets"
    logo.save(assets / "lumikey.png")
    logo.resize((256, 256), Image.LANCZOS).save(assets / "lumikey-256.png")

    sizes = [16, 20, 24, 32, 40, 48, 64, 128, 256]
    logo.resize((256, 256), Image.LANCZOS).save(
        ROOT / "src" / "Lumikey.App" / "lumikey.ico", sizes=[(s, s) for s in sizes])
    print("Logo erzeugt:", assets / "lumikey.png")


if __name__ == "__main__":
    main()
