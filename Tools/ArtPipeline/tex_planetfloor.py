"""Planet floor texture (18): one unique top-down image covering the whole play field (10 x 23.56 m), made in
Nano Banana Pro (21:9, 2K) and brought to the game's value range here.
Steps: rotate so the image's right edge is the gate side (texture top, v = 1); linear luminance scaled so the
on-screen median is TARGET_MEDIAN; highlights above the 90th percentile (crater rims) compressed so the brightest
pixel stays under the enemy-readability limit (floor <= 0.10, enemies >= 2.2 : 1); neutral tint; divided by the
measured light factor K (screen luminance / albedo luminance of an up-facing PaletteLit surface) to get albedo.
Output RGBA with alpha 0 (PaletteLit treats alpha as self-lit strength).
Run (cloud, PIL + numpy): python3 tex_planetfloor.py <source.png> <out.png> [K]"""
import sys
import numpy as np
from PIL import Image

TARGET_MEDIAN = 0.05     # on-screen linear luminance
RIM_KNEE = 90            # percentile where highlight compression starts
RIM_SLOPE = 0.35         # slope above the knee
TINT = (97, 97, 97)      # Neutral (developer: "Nötr gri")
OUT_SIZE = (1024, 2424)  # width (10 m) x length (23.56 m)
W = np.array([0.2126, 0.7152, 0.0722], np.float32)


def to_lin(x): return np.where(x <= 0.04045, x / 12.92, ((x + 0.055) / 1.055) ** 2.4)
def to_srgb(x): return np.where(x <= 0.0031308, x * 12.92, 1.055 * np.power(np.clip(x, 0, None), 1 / 2.4) - 0.055)


def process(src_path, out_path, k):
    im = Image.open(src_path).convert("RGB").rotate(90, expand=True).resize(OUT_SIZE, Image.LANCZOS)
    L = to_lin(np.asarray(im).astype(np.float32) / 255) @ W
    s = TARGET_MEDIAN * L / np.median(L)
    knee = np.percentile(s, RIM_KNEE)
    s = np.where(s > knee, knee + (s - knee) * RIM_SLOPE, s)            # screen target
    t = to_lin(np.array(TINT, np.float32) / 255); t = t / (t @ W)
    albedo = np.clip(s[..., None] / k * t[None, None, :], 0, 1)
    rgb = (np.clip(to_srgb(albedo), 0, 1) * 255 + 0.5).astype(np.uint8)
    rgba = np.dstack([rgb, np.zeros(rgb.shape[:2], np.uint8)])
    Image.fromarray(rgba, "RGBA").save(out_path)
    return {"screen_median": float(np.median(s)), "screen_p95": float(np.percentile(s, 95)), "screen_max": float(s.max()),
            "albedo_median": float(np.median(s) / k), "k": k}


if __name__ == "__main__":
    k = float(sys.argv[3]) if len(sys.argv) > 3 else 0.61
    print(process(sys.argv[1], sys.argv[2], k))
