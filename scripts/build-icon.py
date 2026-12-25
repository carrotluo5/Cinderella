"""Build Cinderella multi-resolution ICO and UI avatar PNGs from Ashley (blue assistant) source."""
from pathlib import Path
from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parent.parent
SRC = ROOT / "assets" / "ashley-assistant-source.webp"
ICO_OUT = ROOT / "src" / "Cinderella.Host" / "Assets" / "cinderella.ico"
PNG_DOCS = ROOT / "docs" / "cinderella-icon.png"
PNG_UI = ROOT / "frontend" / "src" / "assets" / "cinderella-avatar.png"


def make_medallion(size: int = 512) -> Image.Image:
    # Background radial/linear sapphire-obsidian gradient
    bg = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    px = bg.load()
    cx = cy = (size - 1) / 2.0
    max_r = size * 0.46
    for y in range(size):
        for x in range(size):
            dx = (x - cx) / max_r
            dy = (y - cy) / max_r
            d = (dx * dx + dy * dy) ** 0.5
            # Diagonal blend from deep slate-navy (#141D2E) to royal sapphire (#2A4570)
            t = max(0.0, min(1.0, (x / size) * 0.45 + (y / size) * 0.55))
            r = int(22 + (46 - 22) * t + max(0.0, 1.0 - d) * 28)
            g = int(31 + (68 - 31) * t + max(0.0, 1.0 - d) * 44)
            b = int(49 + (112 - 49) * t + max(0.0, 1.0 - d) * 62)
            px[x, y] = (min(255, r), min(255, g), min(255, b), 255)

    # Load and gently zoom/frame Ashley portrait inside the medallion
    portrait = Image.open(SRC).convert("RGBA")
    pw, ph = portrait.size
    side = int(min(pw, ph) * 0.94)
    left = max(0, (pw - side) // 2)
    top = max(0, (ph - side) // 2 - int(ph * 0.01))
    portrait = portrait.crop((left, top, left + side, top + side)).resize(
        (int(size * 0.90), int(size * 0.90)), Image.Resampling.LANCZOS
    )

    # Composite portrait centered onto the gradient backing
    comp = bg.copy()
    offset = (size - portrait.width) // 2
    comp.alpha_composite(portrait, (offset, offset + int(size * 0.015)))

    # Circular alpha mask with 4x supersampling for crisp edges
    mask_ss = Image.new("L", (size * 2, size * 2), 0)
    md = ImageDraw.Draw(mask_ss)
    pad = int(size * 0.04) * 2
    md.ellipse((pad, pad, size * 2 - pad, size * 2 - pad), fill=255)
    mask = mask_ss.resize((size, size), Image.Resampling.LANCZOS)

    out = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    out.paste(comp, (0, 0), mask)

    # Crisp subtle silver-blue rim ring (#9CC4F4) via supersampling
    ring_ss = Image.new("RGBA", (size * 2, size * 2), (0, 0, 0, 0))
    rd = ImageDraw.Draw(ring_ss)
    stroke = max(4, int(size * 0.022) * 2)
    rp = pad + stroke // 2
    rd.ellipse(
        (rp, rp, size * 2 - rp, size * 2 - rp),
        outline=(156, 196, 244, 235),
        width=stroke,
    )
    inner_rp = rp + stroke + 4
    rd.ellipse(
        (inner_rp, inner_rp, size * 2 - inner_rp, size * 2 - inner_rp),
        outline=(232, 213, 163, 110),
        width=max(2, int(size * 0.005) * 2),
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

    master = make_medallion(512)
    preview = master.resize((256, 256), Image.Resampling.LANCZOS)
    preview.save(PNG_DOCS, format="PNG")
    preview.save(PNG_UI, format="PNG")

    sizes = [16, 24, 32, 48, 64, 128, 256]
    # Write PNG-in-ICO directly to guarantee all 7 frames exist at exact sizes.
    import io
    import struct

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
