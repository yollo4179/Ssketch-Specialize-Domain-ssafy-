# -*- coding: utf-8 -*-
"""Quick Draw 낙서 분류기로 "주제 명사를 그렸는가"만 판정합니다.

왜 있는가: gpt-4.1-nano 는 60초 낙서에서 명사를 자주 못 알아봅니다. 사람이 빠르게 그린
낙서 40장으로 쟀을 때 nano 가 명사를 알아본 것은 35%, 이 분류기는 75%였습니다(기준 0.5,
2026-09-27). 그래서 명사 인식은 이 분류기에 맡기고, 형용사·점수·한 줄 평은 모델이 합니다.

무엇을 못 하는가:
  - 형용사를 보지 못합니다. "잠든 고양이"에서 고양이인지만 압니다.
  - Quick Draw 345범주에 없는 명사(우주선·로봇·김밥 등 15개)는 판정하지 않습니다(None).

모델·범주·전처리는 `quickdraw_train/` 에서 학습한 것과 **같아야** 합니다. 전처리가 한 글자라도
다르면 모델은 학습 때 못 보던 그림을 받습니다. 의존성(numpy, onnxruntime, Pillow)이 없거나
모델 파일이 없으면 None 을 돌려주고, 판정 서버는 이 분류기 없이 예전처럼 동작합니다.
"""

import io
import os
import threading

HERE = os.path.dirname(os.path.abspath(__file__))
MODEL_PATH = os.path.join(HERE, "models", "QuickDraw101.onnx")

# 이 확률 이상이면 "주제 명사를 그렸다"로 봅니다. 선 몇 개짜리 낙서 200장 중 명사로 잘못 본
# 것이 0.3 에서 0.5%, 사람 낙서 명사 인식이 82%였습니다(0.5 에서는 0% / 71%).
RECOGNIZED_PROBABILITY = 0.3

# 주제어 명사(Client PromptConfig._suffixes) → Quick Draw 범주. 여러 범주를 합쳐 한 명사로 봅니다.
NOUN_TO_QD = {
    "고양이": ["cat"], "우주선": ["flying saucer"], "찻잔": ["cup", "coffee cup", "mug", "teapot"],
    "탐정": [], "해파리": [], "등대": ["lighthouse"], "로봇": [], "사과": ["apple"], "기사": [],
    "구름": ["cloud"], "강아지": ["dog"], "토끼": ["rabbit"], "곰": ["bear", "teddy-bear"],
    "돼지": ["pig"], "코끼리": ["elephant"], "기린": ["giraffe"], "사자": ["lion"],
    "펭귄": ["penguin"], "부엉이": ["owl"], "오리": ["duck"], "거북이": ["sea turtle"],
    "달팽이": ["snail"], "문어": ["octopus"], "고래": ["whale"], "상어": ["shark"],
    "꽃게": ["crab"], "개구리": ["frog"], "뱀": ["snake"], "원숭이": ["monkey"], "판다": ["panda"],
    "고슴도치": ["hedgehog"], "나비": ["butterfly"], "꿀벌": ["bee"], "바나나": ["banana"],
    "수박": ["watermelon"], "딸기": ["strawberry"], "파인애플": ["pineapple"], "당근": ["carrot"],
    "버섯": ["mushroom"], "피자": ["pizza"], "햄버거": ["hamburger"], "도넛": ["donut"],
    "아이스크림": ["ice cream"], "케이크": ["cake", "birthday cake"], "식빵": ["bread"],
    "김밥": [], "막대사탕": ["lollipop"], "우산": ["umbrella"],
    "시계": ["clock", "alarm clock", "wristwatch"], "안경": ["eyeglasses"], "모자": ["hat"],
    "열쇠": ["key"], "전구": ["light bulb"], "양초": ["candle"], "의자": ["chair"], "침대": ["bed"],
    "주전자": ["teapot"], "가방": ["backpack", "purse", "suitcase"], "책": ["book"],
    "연필": ["pencil"], "가위": ["scissors"], "풍선": [], "선물상자": [], "왕관": ["crown"],
    "트럼펫": ["trumpet"], "피아노": ["piano"], "카메라": ["camera"], "빗자루": ["broom"],
    "자동차": ["car"], "버스": ["bus", "school bus"], "기차": ["train"], "자전거": ["bicycle"],
    "비행기": ["airplane"], "헬리콥터": ["helicopter"], "돛단배": ["sailboat"],
    "잠수함": ["submarine"], "열기구": ["hot air balloon"], "집": ["house"], "성": ["castle"],
    "텐트": ["tent"], "풍차": ["windmill"], "우체통": ["mailbox"], "피라미드": [], "미끄럼틀": [],
    "태양": ["sun"], "달": ["moon"], "별": ["star"], "무지개": ["rainbow"],
    "나무": ["tree", "palm tree"], "꽃": ["flower"], "선인장": ["cactus"], "화산": [],
    "눈사람": ["snowman"], "요리사": [], "마법사": [], "해적": [], "외계인": [], "유령": [],
    "용": ["dragon"], "인어": ["mermaid"],
}

# 아무 명사도 아닌 선을 받아 주는 범주입니다. 이것이 없으면 낙서도 억지로 어떤 명사가 됩니다.
DISTRACTORS = ["squiggle", "zigzag", "line", "circle", "triangle", "square"]

# 모델 출력 순서입니다. 학습(quickdraw_train/train.py)과 같은 규칙으로 만들어 순서가 같습니다.
CLASSES = sorted({c for v in NOUN_TO_QD.values() for c in v} | set(DISTRACTORS))


def ink_from_png(png_bytes):
    """게임이 보낸 PNG 에서 잉크 마스크(0~1 float)를 뽑습니다. 바탕 = 가장 많은 색."""
    import numpy as np
    from PIL import Image

    im = Image.open(io.BytesIO(png_bytes)).convert("RGB")
    a = np.asarray(im, dtype=np.int16)
    # 색을 정수 하나로 묶어 셉니다(행 단위 np.unique 보다 수십 배 빠르고 결과는 같습니다).
    packed = (a[..., 0].astype(np.int32) << 16) | (a[..., 1].astype(np.int32) << 8) | a[..., 2]
    values, counts = np.unique(packed.ravel(), return_counts=True)
    top = int(values[counts.argmax()])
    bg = np.array([(top >> 16) & 255, (top >> 8) & 255, top & 255], dtype=np.int16)
    diff = np.abs(a - bg).max(axis=2).astype(np.float32)
    return np.clip((diff - 20.0) / 100.0, 0.0, 1.0)


def to_model_input(ink):
    """잉크 마스크(HxW, 0~1) → (28,28) float32. 잉크 상자만 잘라 20 안에 넣고 가운데 정렬."""
    import numpy as np
    from PIL import Image

    ink = np.asarray(ink, dtype=np.float32)
    if ink.max() > 1.0:
        ink = ink / 255.0
    ys, xs = np.nonzero(ink > 0.15)
    out = np.zeros((28, 28), np.float32)
    if len(xs) == 0:
        return out
    crop = ink[ys.min():ys.max() + 1, xs.min():xs.max() + 1]
    h, w = crop.shape
    s = 20.0 / max(h, w)
    nw, nh = max(1, round(w * s)), max(1, round(h * s))
    small = np.asarray(Image.fromarray(crop, mode="F").resize((nw, nh), Image.BOX), np.float32)
    x0, y0 = (28 - nw) // 2, (28 - nh) // 2
    out[y0:y0 + nh, x0:x0 + nw] = small
    m = out.max()
    return out / m if m > 0 else out


_lock = threading.Lock()
_session = None
_load_error = None


def _get_session():
    """모델을 처음 쓸 때 한 번 읽습니다. 못 읽으면 None(이유는 load_error())."""
    global _session, _load_error
    with _lock:
        if _session is None and _load_error is None:
            try:
                import onnxruntime as ort

                options = ort.SessionOptions()
                # 판정 서버는 게임 서버와 같은 EC2 에서 돕니다. 코어를 다 쓰지 않게 합니다.
                options.intra_op_num_threads = 1
                options.inter_op_num_threads = 1
                _session = ort.InferenceSession(MODEL_PATH, options, providers=["CPUExecutionProvider"])
            except Exception as error:                              # noqa: BLE001
                _load_error = f"{type(error).__name__}: {error}"
        return _session


def load_error():
    return _load_error


def is_available():
    return _get_session() is not None


def noun_of(prompt_text):
    """주제("형용사 + 명사")에서 명사를 꺼냅니다. 판정할 수 없는 명사면 None."""
    words = (prompt_text or "").split()
    if not words:
        return None
    noun = words[-1]
    return noun if NOUN_TO_QD.get(noun) else None


def noun_probability(png_bytes, prompt_text):
    """주제 명사를 그렸을 확률(0~1). 판정할 수 없으면 None.

    None 인 경우: 명사가 Quick Draw 에 없음, 백지, 모델·의존성 없음, 그림을 읽지 못함.
    """
    noun = noun_of(prompt_text)
    if noun is None:
        return None
    session = _get_session()
    if session is None:
        return None
    try:
        import numpy as np

        x = to_model_input(ink_from_png(png_bytes))
        if x.max() <= 0:
            return None
        logits = session.run(None, {"input": x[None, None].astype(np.float32)})[0][0]
        e = np.exp(logits - logits.max())
        p = e / e.sum()
        index = {c: i for i, c in enumerate(CLASSES)}
        return float(sum(p[index[c]] for c in NOUN_TO_QD[noun]))
    except Exception:                                           # noqa: BLE001
        return None
