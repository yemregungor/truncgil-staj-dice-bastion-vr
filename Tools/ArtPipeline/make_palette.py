"""DiceSiege palette generator (17: space station). 16 families x 16 value steps, 8x8 px swatches -> 128x128 RGBA PNG.
Row r = family, column c = value step (0 darkest .. 15 lightest).
UV of swatch (c, r): u = (c + 0.5) / 16, v = 1 - (r + 0.5) / 16  (row 0 at the top of the image).
Alpha = self-lit strength (1 = drawn unlit and bright by PaletteLit / PaletteVAT: neon strips, lamps, visors).
Glow rows keep a colored ramp so darker steps read as dimmer glows."""
import colorsys, json, sys
from PIL import Image

FAMILIES = [
    # name, hue(deg), sat, L range (min, max), glow
    ("Void",        226, 0.45, (0.02, 0.40), False),   # deep navy: space, shadows, gate opening
    ("Gunmetal",    218, 0.16, (0.04, 0.62), False),   # dark blue-grey metal: walls, machines, base
    ("Deck",        212, 0.11, (0.06, 0.82), False),   # mid metal: floors, panels
    ("Hull",        210, 0.07, (0.18, 0.97), False),   # light hull plates, light enemy armor
    ("Steel",       204, 0.36, (0.06, 0.86), False),   # bluish steel
    ("Neutral",       0, 0.00, (0.03, 0.97), False),
    ("Amber",        36, 0.90, (0.08, 0.84), False),   # signature color, painted
    ("AmberGlow",    36, 1.00, (0.18, 0.88), True),    # signature glow: rails, reactor, energy line
    ("Violet",      272, 0.52, (0.06, 0.86), False),   # enemy side, painted
    ("VioletGlow",  272, 0.95, (0.20, 0.90), True),    # enemy glow: gate, visors, warnings
    ("Teal",        186, 0.42, (0.06, 0.84), False),   # secondary structure accent (containers)
    ("Gold",         46, 0.82, (0.10, 0.86), False),   # credits / loot
    ("Iron",         28, 0.06, (0.05, 0.86), False),   # warm grey machinery
    ("Olive",        78, 0.24, (0.06, 0.80), False),   # cargo variety
    ("SignalGlow",  192, 0.55, (0.30, 0.95), True),    # white-cyan lamps, screens
    ("Copper",       20, 0.52, (0.06, 0.78), False),   # pipes, cables
]
STEPS, SW = 16, 8

def shift_hue(h, t):
    target = 250 if t < 0 else 58
    d = ((target - h + 540) % 360) - 180
    return (h + max(-8, min(8, d)) * abs(t)) % 360

def swatch(fam, c):
    name, h, s, (l0, l1), glow = fam
    t = c / (STEPS - 1)
    l = l0 + (l1 - l0) * (t ** 0.9)
    sat = s * (0.75 + 0.35 * (1 - abs(2 * t - 1))) if not glow else s * (1.0 - 0.35 * t)   # glows desaturate toward white at the top
    hh = shift_hue(h, 2 * t - 1) if (s > 0 and not glow) else h
    r, g, b = colorsys.hls_to_rgb(hh / 360, l, min(1, sat))
    return (round(r * 255), round(g * 255), round(b * 255), 255 if glow else 0)

def lum(rgb):
    def lin(c):
        c /= 255
        return c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4
    r, g, b = rgb[:3]
    return 0.2126 * lin(r) + 0.7152 * lin(g) + 0.0722 * lin(b)

def main(out_png, out_json):
    img = Image.new("RGBA", (STEPS * SW, len(FAMILIES) * SW))
    data = {"steps": STEPS, "swatch_px": SW, "families": []}
    for r, fam in enumerate(FAMILIES):
        row = []
        for c in range(STEPS):
            rgba = swatch(fam, c)
            for y in range(SW):
                for x in range(SW):
                    img.putpixel((c * SW + x, r * SW + y), rgba)
            row.append({"rgb": rgba[:3], "lum": round(lum(rgba), 4), "glow": fam[4]})
        data["families"].append({"row": r, "name": fam[0], "glow": fam[4], "swatches": row})
    img.save(out_png)
    json.dump(data, open(out_json, "w"), indent=1)

if __name__ == "__main__":
    main(sys.argv[1], sys.argv[2])
