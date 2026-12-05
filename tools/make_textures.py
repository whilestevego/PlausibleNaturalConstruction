"""Builds the mod's animations from the game's own art.

The animation and build files are the game's farm tile and wall files,
unchanged. The textures put the large dirt clod from the game's dirt
debris sprite in place of the farm tile art, and on the wall panels.

Usage: python tools/make_textures.py [path to the game's Data directory]
Needs UnityPy, Pillow, NumPy and SciPy.
"""

import sys
from pathlib import Path

import numpy as np
import UnityPy
from PIL import Image, ImageDraw, ImageFilter
from scipy import ndimage

DATA = Path.home() / "Library/Application Support/Steam/steamapps/common/OxygenNotIncluded/OxygenNotIncluded.app/Contents/Resources/Data"
OUT = Path(__file__).resolve().parent.parent / "anim" / "assets"
TILE, WALLS = "farmtilerotating", "walls"


def extract(data):
    """Returns the textures and text assets the mod needs, by name."""
    textures = {f"{TILE}_0", f"{WALLS}_0", "dirt_0"}
    texts = {f"{n}_{s}" for n in (TILE, WALLS) for s in ("anim", "build")}
    found = {}
    for obj in UnityPy.load(str(data / "sharedassets0.assets")).objects:
        if obj.type.name == "Texture2D" and obj.peek_name() in textures:
            d = obj.read()
            found[d.m_Name] = d.image.convert("RGBA")
        elif obj.type.name == "TextAsset" and obj.peek_name() in texts:
            d = obj.read()
            raw = d.m_Script
            found[d.m_Name] = raw.encode("utf-8", "surrogateescape") if isinstance(raw, str) else bytes(raw)
    missing = (textures | texts) - found.keys()
    if missing:
        sys.exit(f"Not found in the game's files: {', '.join(sorted(missing))}")
    return found


def clod_and_shadow(dirt):
    """Returns the large dirt clod, lightened, and its shadow."""
    a = np.asarray(dirt)[:140, :140]
    lab, _ = ndimage.label(a[:, :, 3] > 200)
    body = ndimage.binary_fill_holes(lab == lab[60, 60])
    ys, xs = np.where(body)
    clod = a[ys.min():ys.max() + 1, xs.min():xs.max() + 1].copy()
    clod[:, :, 3] = np.where(body[ys.min():ys.max() + 1, xs.min():xs.max() + 1], clod[:, :, 3], 0)
    rgb = clod[:, :, :3].astype(float)
    ink = rgb.max(axis=2) < 28
    lit = np.clip(rgb * np.array([1.9, 1.65, 1.35]) + 12, 0, 255)
    clod[:, :, :3] = np.where(ink[:, :, None], rgb, lit).astype("uint8")
    return Image.fromarray(clod), Image.fromarray(a).crop((0, ys.max() - 14, 140, 140))


def outline(img):
    """Returns the ink lines of an image in white, for blueprints."""
    a = np.asarray(img).astype(int)
    dark = ndimage.binary_dilation((a[:, :, :3].max(axis=2) < 28) & (a[:, :, 3] > 128))
    o = np.zeros_like(a)
    o[dark] = (255, 255, 255, 255)
    return Image.fromarray(o.astype("uint8"))


def fit(img, w, h):
    s = min(w / img.width, h / img.height)
    return img.resize((round(img.width * s), round(img.height * s)), Image.LANCZOS)


def put(tex, img, box):
    x0, y0, x1, y1 = box
    i = fit(img, x1 - x0, y1 - y0)
    tex.alpha_composite(i, (x0 + (x1 - x0 - i.width) // 2, y0 + (y1 - y0 - i.height) // 2))


def tile_texture(base, clod, shadow):
    tex = base.copy()
    for box in [(0, 0, 124, 124), (124, 0, 256, 120), (0, 124, 124, 252)]:
        ImageDraw.Draw(tex).rectangle(box, fill=(0, 0, 0, 0))
    put(tex, outline(clod), (10, 10, 114, 114))
    put(tex, clod, (140, 4, 238, 96))
    put(tex, clod, (10, 134, 114, 238))
    out = Image.new("RGBA", tex.size)
    out.alpha_composite(fit(shadow, 120, 40).filter(ImageFilter.GaussianBlur(1)), (130, 84))
    out.alpha_composite(tex)
    return out


def walls_texture(base, clod):
    tex = base.copy()
    icon = fit(clod, 62, 62).rotate(5, resample=Image.BICUBIC, expand=True)
    tex.alpha_composite(icon, (47 - icon.width // 2, 50 - icon.height // 2))
    # The clod shows only on the flat part of the page icon, so the curled corner stays on top.
    a = np.asarray(base).astype(int)
    paper = (a[:, :, :3].max(axis=2) >= 110) & (a[:, :, 3] > 200)
    paper[110:] = False
    lab, _ = ndimage.label(paper)
    tex.paste(base, (0, 0), Image.fromarray(((lab != lab[30, 30]) * 255).astype("uint8")))
    put(tex, outline(clod), (14, 128, 96, 210))
    put(tex, clod, (126, 128, 206, 210))
    return tex


def main():
    found = extract(Path(sys.argv[1]) if len(sys.argv) > 1 else DATA)
    clod, shadow = clod_and_shadow(found["dirt_0"])
    textures = {
        TILE: tile_texture(found[f"{TILE}_0"], clod, shadow),
        WALLS: walls_texture(found[f"{WALLS}_0"], clod),
    }
    for folder, name in [("nc_natural_tile", TILE), ("nc_natural_backwall", WALLS)]:
        d = OUT / folder
        d.mkdir(parents=True, exist_ok=True)
        textures[name].save(d / f"{name}_0.png")
        for s in ("anim", "build"):
            (d / f"{name}_{s}.bytes").write_bytes(found[f"{name}_{s}"])
        print(f"Wrote {d}")


if __name__ == "__main__":
    main()
