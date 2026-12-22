"""Generate the SunTheme application icon.

Run with Python 3 + Pillow:
    python tools/make_icon.py assets/SunTheme.ico assets/SunTheme-preview.png
"""
from __future__ import annotations

import math
import sys
from pathlib import Path

from PIL import Image, ImageDraw, ImageFilter


S = 2048  # working canvas (2x the 1024 design grid)


def px(v: float) -> int:
    return int(round(v * S / 1024.0))


def lerp(a, b, t):
    return tuple(int(round(a[i] + (b[i] - a[i]) * t)) for i in range(len(a)))


def vertical_gradient(size, top, bottom):
    w, h = size
    img = Image.new("RGB", (1, h))
    pixels = img.load()
    for y in range(h):
        pixels[0, y] = lerp(top, bottom, y / max(1, h - 1))
    return img.resize((w, h))


def rounded_mask(size, radius):
    mask = Image.new("L", (size, size), 0)
    ImageDraw.Draw(mask).rounded_rectangle((0, 0, size - 1, size - 1), radius=radius, fill=255)
    return mask


def main() -> int:
    if len(sys.argv) != 3:
        print("usage: make_icon.py <output.ico> <preview.png>")
        return 2
    ico_path = Path(sys.argv[1])
    preview_path = Path(sys.argv[2])
    ico_path.parent.mkdir(parents=True, exist_ok=True)
    preview_path.parent.mkdir(parents=True, exist_ok=True)

    # A soft, very subtle radial glow behind the sun.
    bg = vertical_gradient((S, S), (39, 76, 65), (14, 35, 29)).convert("RGBA")
    glow = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    gd = ImageDraw.Draw(glow)
    cx, cy = px(512), px(450)
    for r in range(px(520), px(60), -px(8)):
        t = 1.0 - (r - px(60)) / float(px(520) - px(60))
        gd.ellipse((cx - r, cy - r, cx + r, cy + r), fill=(255, 184, 95, int(38 * (1 - t) ** 1.7)))
    glow = glow.filter(ImageFilter.GaussianBlur(px(48)))
    bg = Image.alpha_composite(bg, glow)

    # Rays: only those above the horizon, drawn with rounded caps.
    rays = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    rd = ImageDraw.Draw(rays)
    center = (px(512), px(515))
    for deg in (-152, -124, -90, -56, -28):
        a = math.radians(deg)
        inner = px(292)
        outer = px(376 if deg in (-90, -124, -56) else 350)
        p1 = (center[0] + inner * math.cos(a), center[1] + inner * math.sin(a))
        p2 = (center[0] + outer * math.cos(a), center[1] + outer * math.sin(a))
        rd.line((p1, p2), fill=(250, 203, 126, 255), width=px(36))
        for p in (p1, p2):
            r = px(18)
            rd.ellipse((p[0] - r, p[1] - r, p[0] + r, p[1] + r), fill=(250, 203, 126, 255))
    bg = Image.alpha_composite(bg, rays)

    # Sun disc with a warm vertical gradient and a clipped circular mask.
    sun_r = px(198)
    sun_box = (center[0] - sun_r, center[1] - sun_r, center[0] + sun_r, center[1] + sun_r)
    grad = vertical_gradient((sun_r * 2, sun_r * 2), (255, 229, 164), (240, 151, 63)).convert("RGBA")
    disc_mask = Image.new("L", (sun_r * 2, sun_r * 2), 0)
    ImageDraw.Draw(disc_mask).ellipse((0, 0, sun_r * 2 - 1, sun_r * 2 - 1), fill=255)
    bg.paste(grad, (sun_box[0], sun_box[1]), disc_mask)
    # A thin bright rim gives the sun more definition at small sizes.
    rim = ImageDraw.Draw(bg)
    rim.ellipse(sun_box, outline=(255, 239, 201, 170), width=px(7))

    # Rolling foreground with a cream-coloured crest.
    hill = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    hd = ImageDraw.Draw(hill)
    # Build a smooth crest from sampled cubic segments.
    def bezier(p0, p1, p2, p3, steps=80):
        out = []
        for i in range(steps + 1):
            t = i / steps
            mt = 1 - t
            x = mt**3 * p0[0] + 3 * mt**2 * t * p1[0] + 3 * mt * t**2 * p2[0] + t**3 * p3[0]
            y = mt**3 * p0[1] + 3 * mt**2 * t * p1[1] + 3 * mt * t**2 * p2[1] + t**3 * p3[1]
            out.append((px(x), px(y)))
        return out

    crest = (
        bezier((-40, 792), (190, 650), (410, 672), (620, 742))
        + bezier((620, 742), (790, 800), (920, 725), (1080, 696))[1:]
    )
    polygon = crest + [(px(1080), px(1100)), (px(-40), px(1100))]
    hd.polygon(polygon, fill=(20, 49, 41, 255))
    hd.line(crest, fill=(255, 242, 211, 255), width=px(26), joint="curve")
    # Round line ends.
    endr = px(13)
    for p in (crest[0], crest[-1]):
        hd.ellipse((p[0] - endr, p[1] - endr, p[0] + endr, p[1] + endr), fill=(255, 242, 211, 255))
    # Clip the hill to the rounded square.
    mask = rounded_mask(S, px(226))
    bg = Image.alpha_composite(bg, hill)
    bg.putalpha(mask)

    # Downsample to the final 1024 icon grid and save assets.
    master = bg.resize((1024, 1024), Image.Resampling.LANCZOS)
    preview = Image.new("RGBA", (1200, 1200), (0, 0, 0, 0))
    preview.alpha_composite(master, (88, 52))
    preview.save(preview_path)

    sizes = [(16, 16), (20, 20), (24, 24), (32, 32), (40, 40), (48, 48), (64, 64), (128, 128), (256, 256)]
    ico_master = master.resize((256, 256), Image.Resampling.LANCZOS)
    ico_master.save(ico_path, format="ICO", sizes=sizes)
    print(f"wrote {ico_path} ({ico_path.stat().st_size} bytes) and {preview_path}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
