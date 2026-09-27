"""학습용 렌더. 전처리(ink_from_png, to_model_input)는 판정 서버의 quickdraw.py 를 씁니다.

Quick Draw 가 정규화해 둔 28x28 비트맵이 아니라 원본 획을 **게임 캔버스와 같은 조건**
(그림 크기·선 굵기를 무작위)으로 그려 학습합니다. 비트맵으로 학습하면 게임 입력에서
무너집니다(Client/Docs/Project/Dev/ON_DEVICE_ARTWORK_EVALUATION.md §2).
"""
import json, os, random, sys
from PIL import Image, ImageDraw

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
from quickdraw import ink_from_png, to_model_input  # noqa: E402,F401  판정 서버와 같은 전처리

PAPER = (250, 245, 230)


def render_strokes(strokes, canvas=256, rng=random):
    """Quick Draw 획(0~255 좌표)을 게임 캔버스처럼 그립니다. 흰 잉크 = 1 인 마스크(L)."""
    xs = [x for s in strokes for x in s[0]]
    ys = [y for s in strokes for y in s[1]]
    if not xs:
        return Image.new("L", (canvas, canvas), 0)
    w0, h0 = max(xs) - min(xs) or 1, max(ys) - min(ys) or 1
    span = rng.uniform(0.30, 0.95) * canvas                  # 그림 크기 (게임 배율 범위)
    k = span / max(w0, h0)
    ox = rng.uniform(0, canvas - w0 * k) - min(xs) * k
    oy = rng.uniform(0, canvas - h0 * k) - min(ys) * k
    width = rng.uniform(0.008, 0.12) * canvas                 # 선 굵기 UV 0.008~0.120
    width = max(1.0, min(width, span * 0.30))
    img = Image.new("L", (canvas, canvas), 0)
    d = ImageDraw.Draw(img)
    r = width / 2
    for sx, sy in strokes:
        pts = [(ox + x * k, oy + y * k) for x, y in zip(sx, sy)]
        if len(pts) > 1:
            d.line(pts, fill=255, width=int(round(width)), joint="curve")
        for px, py in (pts[0], pts[-1]):
            d.ellipse((px - r, py - r, px + r, py + r), fill=255)
    return img


def load_drawings(path, limit):
    out = []
    with open(path, encoding="utf-8") as f:
        for line in f:
            d = json.loads(line)
            if d.get("recognized"):
                out.append(d["drawing"])
                if len(out) >= limit:
                    break
    return out
