"""Build Cinderella multi-resolution squircle ICO and UI avatar PNGs from super-resolved Ashley close-up."""
import io
import struct
from pathlib import Path
from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parent.parent
SRC = ROOT / "assets" / "ashley-assistant-sr.png"
ICO_OUT = ROOT / "src" / "Cinderella.Host" / "Assets" / "cinderella.ico"
PNG_DOCS = ROOT / "docs" / "cinderella-icon.png"
PNG_UI = ROOT / "frontend" / "src" / "assets" / "cinderella-avatar.png"


def make_sapphire_bg(size: int) -> Image.Image:
    """Sapphire-obsidian radial/linear Victorian gradient fallback for transparent portraits."""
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
    return bg


def make_squircle_icon(size: int = 1024, pad_ratio: float = 0.03) -> Image.Image:
    portrait = Image.open(SRC).convert("RGBA").resize((size, size), Image.Resampling.LANCZOS)
    min_alpha, _ = portrait.getchannel("A").getextrema()
    if min_alpha < 255:
        comp = make_sapphire_bg(size)
        comp.alpha_composite(portrait, (0, 0))
    else:
        comp = portrait

    # Large-R-corner square (squircle-like) mask at 2x supersampling
    pad = int(round(size * pad_ratio))
    radius = int(round(size * 0.22))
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

    # Crisp silver-blue outer rounded-rect rim + faint inner warm-gold accent line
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

    # Flush squircle (no outer transparent padding) for crisp HiDPI UI & docs preview
    ui_master = make_squircle_icon(1024, pad_ratio=0.0)
    preview = ui_master.resize((512, 512), Image.Resampling.LANCZOS)
    preview.save(PNG_DOCS, format="PNG")
    preview.save(PNG_UI, format="PNG")

    # Slightly padded squircle for Windows taskbar/explorer ICO
    ico_master = make_squircle_icon(1024, pad_ratio=0.03)
    sizes = [16, 24, 32, 48, 64, 128, 256]
    frames: list[tuple[int, bytes]] = []
    for sz in sizes:
        img = ico_master.resize((sz, sz), Image.Resampling.LANCZOS)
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
