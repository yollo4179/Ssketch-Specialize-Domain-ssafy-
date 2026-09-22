# -*- coding: utf-8 -*-
"""측정용 낙서를 만듭니다.

실제 게임 캔버스와 조건을 맞춥니다 — 흰 바탕, 굵은 선, 512px. 잘 그린 그림으로 재면
판정이 쉬워져 결과를 믿을 수 없게 되므로, 마우스로 60초 안에 그린 수준을 흉내 냅니다.

**형용사 짝**이 이 파일의 핵심입니다. 같은 명사를 두 벌 그려 둡니다 — 형용사 단서가
없는 것(`_plain`)과 있는 것. 둘을 같은 주제로 보내 점수가 벌어지는지 보면, 판정기가
형용사를 실제로 보는지 알 수 있습니다.
"""

import io

from PIL import Image, ImageDraw

SIZE = 512
BLACK = (20, 20, 20)
WHITE = (255, 255, 255)


def _canvas():
    image = Image.new("RGB", (SIZE, SIZE), WHITE)
    return image, ImageDraw.Draw(image)


def to_png(image):
    buffer = io.BytesIO()
    image.save(buffer, format="PNG", optimize=True)
    return buffer.getvalue()


# --- 바닥값 ----------------------------------------------------------------

def blank():
    """백지. 기획 §백지 전략이 허용하는 경우라 반드시 낮은 점수가 나와야 합니다."""
    image, _ = _canvas()
    return image


def scribble():
    """의미 없는 선. 칠한 넓이만 보는 대체 채점이 높은 점수를 주는 그림이라,
    AI 판정과 갈리는지 보는 기준입니다."""
    import random

    image, draw = _canvas()
    random.seed(7)
    x, y = 256, 256
    for _ in range(40):
        nx, ny = random.randint(60, 452), random.randint(60, 452)
        draw.line((x, y, nx, ny), fill=BLACK, width=7)
        x, y = nx, ny
    return image


def house():
    """주제와 다른 그림. 잘 그렸지만 주제가 아니면 낮아야 합니다."""
    image, draw = _canvas()
    draw.rectangle((150, 260, 370, 430), outline=BLACK, width=9)
    draw.polygon([(130, 260), (390, 260), (260, 140)], outline=BLACK, width=9)
    draw.rectangle((230, 340, 290, 430), outline=BLACK, width=8)
    draw.rectangle((175, 295, 215, 335), outline=BLACK, width=7)
    draw.rectangle((305, 295, 345, 335), outline=BLACK, width=7)
    return image


# --- 고양이 ----------------------------------------------------------------

def _cat_face(draw, box, width=9, sleeping=False):
    left, top, right, bottom = box
    cx = (left + right) // 2
    face_height = bottom - top
    ear = max(20, face_height // 5)

    draw.ellipse(box, outline=BLACK, width=width)
    draw.polygon([(left + ear, top + ear // 2), (left + ear // 2, top - ear),
                  (cx - ear // 2, top)], outline=BLACK, width=width)
    draw.polygon([(right - ear, top + ear // 2), (right - ear // 2, top - ear),
                  (cx + ear // 2, top)], outline=BLACK, width=width)

    eye_y = top + face_height // 3
    eye_r = max(6, face_height // 18)
    for eye_x in (cx - face_height // 5, cx + face_height // 5):
        if sleeping:
            # 감은 눈은 아래로 볼록한 곡선입니다.
            draw.arc((eye_x - eye_r * 2, eye_y - eye_r, eye_x + eye_r * 2, eye_y + eye_r * 2),
                     200, 340, fill=BLACK, width=width - 2)
        else:
            draw.ellipse((eye_x - eye_r, eye_y - eye_r, eye_x + eye_r, eye_y + eye_r), fill=BLACK)

    nose_y = eye_y + face_height // 6
    draw.polygon([(cx - eye_r, nose_y), (cx + eye_r, nose_y), (cx, nose_y + eye_r)], fill=BLACK)

    whisker = face_height // 3
    for offset in (-eye_r * 2, 0, eye_r * 2):
        draw.line((left + 4, nose_y + offset, left - whisker, nose_y + offset - 8),
                  fill=BLACK, width=max(4, width - 3))
        draw.line((right - 4, nose_y + offset, right + whisker, nose_y + offset - 8),
                  fill=BLACK, width=max(4, width - 3))


def cat_plain():
    """평범한 고양이. 형용사 단서가 없습니다 — 짝 비교의 기준선입니다."""
    image, draw = _canvas()
    _cat_face(draw, (180, 190, 332, 342))
    draw.line((256, 342, 256, 410), fill=BLACK, width=9)
    draw.arc((256, 360, 360, 420), 180, 350, fill=BLACK, width=8)
    return image


def cat_huge():
    """거대한 고양이. 같은 고양이를 화면에 꽉 차게 그리고 옆에 작은 사람을 세워
    크기를 비교하게 했습니다 — 크기는 그림 안에 비교 대상이 있어야 드러납니다."""
    image, draw = _canvas()
    _cat_face(draw, (60, 90, 452, 420), width=12)
    # 오른쪽 아래 구석의 작은 사람
    draw.ellipse((430, 430, 452, 452), outline=BLACK, width=5)
    draw.line((441, 452, 441, 492), fill=BLACK, width=5)
    draw.line((441, 462, 420, 480), fill=BLACK, width=5)
    draw.line((441, 462, 462, 480), fill=BLACK, width=5)
    return image


def cat_sleeping():
    """잠든 고양이. 감은 눈, 웅크린 몸, Z 표시."""
    image, draw = _canvas()
    _cat_face(draw, (180, 230, 332, 382), sleeping=True)
    # 웅크린 몸
    draw.arc((150, 330, 400, 470), 180, 360, fill=BLACK, width=9)
    draw.line((150, 400, 400, 400), fill=BLACK, width=9)
    # Z Z Z
    for index, (zx, zy, zs) in enumerate(((350, 150, 26), (395, 110, 20), (430, 80, 15))):
        draw.line((zx, zy, zx + zs, zy), fill=BLACK, width=5)
        draw.line((zx + zs, zy, zx, zy + zs), fill=BLACK, width=5)
        draw.line((zx, zy + zs, zx + zs, zy + zs), fill=BLACK, width=5)
    return image


# --- 등대 ------------------------------------------------------------------

def _lighthouse_body(draw):
    draw.polygon([(200, 430), (312, 430), (292, 200), (220, 200)], outline=BLACK, width=9)
    draw.rectangle((210, 170, 302, 200), outline=BLACK, width=8)
    draw.polygon([(205, 170), (307, 170), (256, 120)], outline=BLACK, width=8)
    draw.line((200, 430, 312, 430), fill=BLACK, width=9)
    for y in (260, 320, 380):
        draw.line((205, y, 307, y), fill=BLACK, width=6)


def lighthouse_plain():
    """평범한 등대. 불빛이 없습니다."""
    image, draw = _canvas()
    _lighthouse_body(draw)
    return image


def lighthouse_glowing():
    """빛나는 등대. 창에서 나가는 광선과 그 둘레의 노란 빛."""
    image, draw = _canvas()
    yellow = (250, 210, 40)
    draw.ellipse((196, 156, 316, 214), fill=yellow)
    for angle in (-30, -12, 12, 30):
        for direction in (-1, 1):
            end_x = 256 + direction * 250
            end_y = 185 + angle * 4
            draw.line((256, 185, end_x, end_y), fill=yellow, width=10)
    _lighthouse_body(draw)
    return image


# --- 구름 ------------------------------------------------------------------

def _cloud_body(draw, offset_y=0):
    draw.ellipse((150, 160 + offset_y, 280, 270 + offset_y), outline=BLACK, width=9)
    draw.ellipse((230, 130 + offset_y, 380, 270 + offset_y), outline=BLACK, width=9)
    draw.ellipse((320, 170 + offset_y, 430, 270 + offset_y), outline=BLACK, width=9)
    draw.line((180, 265 + offset_y, 400, 265 + offset_y), fill=WHITE, width=16)
    draw.line((175, 268 + offset_y, 405, 268 + offset_y), fill=BLACK, width=9)


def cloud_plain():
    """평범한 구름."""
    image, draw = _canvas()
    _cloud_body(draw)
    return image


def cloud_rain():
    """우울한 구름. 비, 처진 눈, 내려간 입."""
    image, draw = _canvas()
    _cloud_body(draw)
    blue = (60, 110, 220)
    for x in range(190, 400, 34):
        draw.line((x, 285, x - 14, 350), fill=blue, width=7)
        draw.line((x + 14, 320, x, 385), fill=blue, width=7)
    # 처진 눈과 내려간 입
    draw.arc((240, 195, 275, 230), 200, 340, fill=BLACK, width=6)
    draw.arc((305, 195, 340, 230), 200, 340, fill=BLACK, width=6)
    draw.arc((260, 240, 330, 285), 200, 340, fill=BLACK, width=7)
    return image
