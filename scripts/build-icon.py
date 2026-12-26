"""Build Cinderella multi-resolution squircle ICO and UI avatar PNGs from HD Ashley (blue assistant) illustration."""
import io
import struct
from pathlib import Path
from PIL import Image, ImageDraw, ImageFilter

ROOT = Path(__file__).resolve().parent.parent
SRC = ROOT / "assets" / "ashley-assistant-hd.webp"
ICO_OUT = ROOT / "src" / "Cinderella.Host" / "Assets" / "cinderella.ico"
PNG_DOCS = ROOT / "docs" / "cinderella-icon.png"
PNG_UI = ROOT / "frontend" / "src" / "assets" / "cinderella-avatar.png"


def make_squircle_icon(size: int = 512) -> Image.Image:
    # Background radial/linear sapphire-obsidian Victorian gradient
    bg = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    px = bg.load()
    cx = cy = (size - 1) / 2.0
    max_r = size * 0.56
    for y in range(size):
        for x in range(size):
            dx = (x - cx) / max_r
            dy = (y - cy) / max_r
            d = (dx * dx + dy * dy) ** 0.5
            t = max(0.0, min(1.0, (x / size) * 0.45 + (y / size) * 0.55))
            r = int(20 + (44 - 20) * t + max(0.0, 1.0 - d) * 26)
            g = int(29 + (66 - 29) * t + max(0.0, 1.0 - d) * 42)
            b = int(47 + (110 - 47) * t + max(0.0, 1.0 - d) * 60)
            px[x, y] = (min(255, r), min(255, g), min(255, b), 255)

    # Crop Ashley's head + beret + upper collar from the 1920x1920 native transparent illustration
    portrait = Image.open(SRC).convert("RGBA")
    pw, ph = portrait.size
    if pw >= 1200 and ph >= 1200:
        sx = pw / 1920.0
        sy = ph / 1920.0
        crop_box = (int(835 * sx), int(132 * sy), int(1255 * sx), int(552 * sy))
        portrait = portrait.crop(crop_box)
    else:
        side = int(min(pw, ph) * 0.90)
        left = max(0, (pw - side) // 2)
        top = max(0, (ph - side) // 2 - int(ph * 0.015))
        portrait = portrait.crop((left, top, left + side, top + side))

    portrait_sz = int(size * 0.95)
    portrait = portrait.resize((portrait_sz, portrait_sz), Image.Resampling.LANCZOS)
    # Subtle sharpening on RGB while preserving clean alpha edge
    rgb = portrait.convert("RGB").filter(ImageFilter.UnsharpMask(radius=0.8, percent=55, threshold=3))
    r_ch, g_ch, b_ch = rgb.split()
    a_ch = portrait.split()[3]
    portrait = Image.merge("RGBA", (r_ch, g_ch, b_ch, a_ch))

    comp = bg.copy()
    offset = (size - portrait.width) // 2
    comp.alpha_composite(portrait, (offset, offset))

    # Large-R-corner square (squircle-like) mask at 2x supersampling
    pad = int(size * 0.03)
    radius = int(size * 0.22)
    ss = size * 2
    mask_ss = Image.new("L", (ss, ss), 0)
    md = ImageDraw.Draw(mask_ss)
    md.rounded_rectangle(
        (pad * 2, pad * 2, ss - pad * 2, ss - pad * 2),
        radius=radius * 2,
        fill=255,
    )
    mask = mask_ss.resize((size, size), Image.Resampling.LANCZOS)

    out = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    out.paste(comp, (0, 0), mask)

    # Crisp subtle silver-blue rounded-rect rim + faint inner warm accent line
    ring_ss = Image.new("RGBA", (ss, ss), (0, 0, 0, 0))
    rd = ImageDraw.Draw(ring_ss)
    stroke = max(4, int(size * 0.016) * 2)
    rp = pad * 2 + stroke // 2
    r_outer = max(4, radius * 2 - stroke // 2)
    rd.rounded_rectangle(
        (rp, rp, ss - rp, ss - rp),
        radius=r_outer,
        outline=(156, 196, 244, 210),
        width=stroke,
    )
    inner_rp = rp + stroke + 4
    r_inner = max(4, r_outer - stroke - 4)
    rd.rounded_rectangle(
        (inner_rp, inner_rp, ss - inner_rp, ss - inner_rp),
        radius=r_inner,
        outline=(232, 213, 163, 90),
        width=max(2, int(size * 0.004) * 2),
    )
    ring = ring_ss.resize((size, size), Image.Resampling.LANCZOS)
    out.alpha_composite(ring)
    return out


def main() -> None:
    if not SRC.is_file():
        raise FileNotFoundError(f"Missing source avatar: {SRC}")

    ICO_OUT.parent.mkdir(parents=True, exist_ok=True)
    PNG_DOCS.parent.mkdir(parents=True, exist_ok=True)
    PNG_UI.parent.mkdir(parents=True, exist_ok=True)

    master = make_squircle_icon(512)
    preview = master.resize((256, 256), Image.Resampling.LANCZOS)
    preview.save(PNG_DOCS, format="PNG")
    preview.save(PNG_UI, format="PNG")

    sizes = [16, 24, 32, 48, 64, 128, 256]
    frames: list[tuple[int, bytes]] = []
    for sz in sizes:
        img = master.resize((sz, sz), Image.Resampling.LANCZOS)
        buf = io.BytesIO()
        img.save(buf, format="PNG")
        frames.append((sz, buf.getvalue()))

    with open(ICO_OUT, "wb") as f:
        f.write(struct.pack("<HHH", 0, 1, len(frames)))
        offset = 6 + 16 * len(frames)
        for sz, data in frames:
            dim = 0 if sz >= 256 else sz
            f.write(struct.pack("<BBBBHHII", dim, dim, 0, 0, 1, 32, len(data), offset))
            offset += len(data)
        for _, data in frames:
            f.write(data)

    print(f"Generated {ICO_OUT} ({ICO_OUT.stat().st_size} bytes)")
    print(f"Generated {PNG_DOCS} ({PNG_DOCS.stat().st_size} bytes)")
    print(f"Generated {PNG_UI} ({PNG_UI.stat().st_size} bytes)")


if __name__ == "__main__":
    main()
