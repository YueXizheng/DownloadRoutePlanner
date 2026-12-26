"""Create the Windows 11-style app icon: a white branching route on a blue tile."""
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parents[1]
ASSETS = ROOT / "assets"
ASSETS.mkdir(exist_ok=True)

OUT = 512
SCALE = 2
SIZE = OUT * SCALE
S = SIZE / 512.0

# Cool-to-vivid blue gradient inspired by the Windows 11 accent palette.
y, x = np.mgrid[0:SIZE, 0:SIZE].astype(np.float32) / (SIZE - 1)
t = np.clip(x * 0.42 + y * 0.58, 0.0, 1.0)
start = np.array([62, 158, 247], dtype=np.float32)
end = np.array([0, 95, 184], dtype=np.float32)
rgb = (start[None, None, :] * (1.0 - t[..., None]) + end[None, None, :] * t[..., None]).astype(np.uint8)
alpha = np.full((SIZE, SIZE), 255, dtype=np.uint8)
image = Image.fromarray(np.dstack([rgb, alpha]), "RGBA")

mask = Image.new("L", (SIZE, SIZE), 0)
ImageDraw.Draw(mask).rounded_rectangle((0, 0, SIZE - 1, SIZE - 1), radius=round(112 * S), fill=255)
image.putalpha(mask)
draw = ImageDraw.Draw(image)

WHITE = (249, 252, 255, 255)
LINE = round(33 * S)
ROOT_R = round(37 * S)
LEAF_R = round(31 * S)


def bezier(p0, p1, p2, p3, steps=120):
    pts = []
    for i in range(steps + 1):
        t = i / steps
        u = 1 - t
        px = u**3 * p0[0] + 3 * u * u * t * p1[0] + 3 * u * t * t * p2[0] + t**3 * p3[0]
        py = u**3 * p0[1] + 3 * u * u * t * p1[1] + 3 * u * t * t * p2[1] + t**3 * p3[1]
        pts.append((px * S, py * S))
    return pts


def thick_curve(points, color, width):
    r = width / 2.0
    draw.line(points, fill=color, width=width, joint="curve")
    for px, py in points[::4] + [points[-1]]:
        draw.ellipse((px - r, py - r, px + r, py + r), fill=color)


root = (146, 256)
top = (366, 158)
bottom = (366, 354)
thick_curve(bezier(root, (248, 256), (258, top[1]), top), WHITE, LINE)
thick_curve(bezier(root, (248, 256), (258, bottom[1]), bottom), WHITE, LINE)

# Round root and leaf nodes, with a blue hollow leaf centre for a Fluent touch.
draw.ellipse((root[0] * S - ROOT_R, root[1] * S - ROOT_R, root[0] * S + ROOT_R, root[1] * S + ROOT_R), fill=WHITE)
for cx, cy in (top, bottom):
    draw.ellipse((cx * S - LEAF_R, cy * S - LEAF_R, cx * S + LEAF_R, cy * S + LEAF_R), fill=WHITE)
    hole = round(10 * S)
    draw.ellipse((cx * S - hole, cy * S - hole, cx * S + hole, cy * S + hole), fill=(15, 112, 200, 255))

image = image.resize((OUT, OUT), Image.LANCZOS)
image.save(ASSETS / "app.png")
image.save(
    ASSETS / "app.ico",
    format="ICO",
    sizes=[(16, 16), (24, 24), (32, 32), (48, 48), (64, 64), (128, 128), (256, 256)],
)
print(ASSETS / "app.ico")
