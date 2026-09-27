# -*- coding: utf-8 -*-
"""Quick Draw 모델 측정. 판정 서버와 같은 경로(PNG → 잉크 → 28x28 → ONNX)로 잽니다."""
import base64, concurrent.futures as cf, glob, io, json, os, random, sys, urllib.request
import numpy as np, onnxruntime as ort
from PIL import Image, ImageDraw
from mapping import CLASSES, NOUN_TO_QD
from prep import PAPER, ink_from_png, load_drawings, render_strokes, to_model_input

HERE = os.path.dirname(os.path.abspath(__file__))
EVAL = os.path.join(os.path.dirname(HERE), "eval")
sess = ort.InferenceSession(os.environ.get("QD_MODEL", os.path.join(os.path.dirname(HERE), "models", "QuickDraw101.onnx")))
IDX = {c: i for i, c in enumerate(CLASSES)}
COVERED = [n for n, v in NOUN_TO_QD.items() if v]
TH = float(os.environ.get("QD_TH", "0.5"))


def probs(x28):
    z = sess.run(None, {"input": x28[None, None].astype(np.float32)})[0][0]
    e = np.exp(z - z.max()); return e / e.sum()


def noun_prob(p, noun):
    return float(sum(p[IDX[c]] for c in NOUN_TO_QD[noun]))


def png_of(mask_img, rng):
    """마스크를 게임 캔버스처럼 종이 바탕 + 색 잉크 512 PNG 로 만듭니다."""
    ink = rng.choice([(30, 30, 30), (200, 40, 40), (40, 90, 200), (30, 140, 60), (120, 60, 160)])
    m = mask_img.resize((512, 512), Image.BILINEAR)
    img = Image.composite(Image.new("RGB", (512, 512), ink), Image.new("RGB", (512, 512), PAPER), m)
    b = io.BytesIO(); img.save(b, "PNG"); return b.getvalue()


def top3(p):
    return ", ".join(f"{CLASSES[i]} {p[i]:.2f}" for i in np.argsort(-p)[:3])


rng = random.Random(7)

# 1) 시험 세트 (학습에 쓰지 않은 그림)
d = np.load("data.npz")
xte, yte = d["xte"].astype(np.float32) / 255, d["yte"]
P = np.concatenate([sess.run(None, {"input": xte[i:i + 4096, None]})[0] for i in range(0, len(xte), 4096)])
print(f"[1] 시험 세트 101범주 top-1 {np.mean(P.argmax(1) == yte):.3f}")

# 2) 사람 낙서(명사) → 게임 PNG 로 → 전처리 → 명사 인식률. nano 비교용으로 일부를 저장
noun_cases = []
for noun in COVERED:
    qd = rng.choice(NOUN_TO_QD[noun])
    dr = load_drawings(os.path.join("raw", qd + ".ndjson"), 5000)[-rng.randint(1, 400)]   # 뒤쪽 = 시험 구간
    noun_cases.append((noun, png_of(render_strokes(dr, rng=rng), rng)))
hits = [noun_prob(probs(to_model_input(ink_from_png(png))), n) for n, png in noun_cases]
print(f"[2] 사람 낙서 {len(hits)}장(명사 {len(COVERED)}개 각 1장, 게임 PNG 경로): 명사 인식 {np.mean(np.array(hits) >= TH):.3f} (기준 {TH})")


# 3) 선 몇 개 낙서 → 아무 명사로도 알아보면 안 됨
def scribble(rng):
    img = Image.new("L", (256, 256), 0); dd = ImageDraw.Draw(img)
    for _ in range(rng.randint(1, 5)):
        pts = [(rng.uniform(20, 236), rng.uniform(20, 236)) for _ in range(rng.randint(2, 4))]
        dd.line(pts, fill=255, width=rng.randint(2, 12), joint="curve")
    return img


scr = []
for _ in range(200):
    noun = rng.choice(COVERED)
    scr.append((noun, png_of(scribble(rng), rng)))
fp = [noun_prob(probs(to_model_input(ink_from_png(png))), n) for n, png in scr]
print(f"[3] 선 몇 개 낙서 200장: 주제 명사로 잘못 인식 {np.mean(np.array(fp) >= TH):.3f}")

# 4) 기존 평가 그림 (합성 12 + 실제 캡처)
sys.path.insert(0, EVAL)
from cases import CASES
ev = []
for i, (name, prompt, *_rest) in enumerate(CASES):
    ev.append((f"합성 {name}", prompt, open(glob.glob(os.path.join(EVAL, "images", f"{i:02d}_*.png"))[0], "rb").read()))
S = os.path.join(EVAL, "samples")
for fn, prompt in [("20260918-130349_잠든_고양이_0점.png", "잠든 고양이"), ("20260918-130444_잠든_고양이_5점.png", "잠든 고양이"),
                   ("20260918-130535_잠든_고양이_8점.png", "잠든 고양이"), ("20260921-150749_새콤한_고양이_1점.png", "새콤한 고양이"),
                   ("20260921-150913_high_leg_cat_2점.png", "다리가 긴 고양이")]:
    ev.append((f"실제 {fn.split('_', 1)[1]}", prompt, open(os.path.join(S, fn), "rb").read()))
print("[4] 기존 평가 그림 — 주제 명사 확률 / 상위 3범주")
for label, prompt, png in ev:
    noun = prompt.split()[-1]
    x = to_model_input(ink_from_png(png))
    p = probs(x)
    npb = noun_prob(p, noun) if noun in NOUN_TO_QD and NOUN_TO_QD[noun] else float("nan")
    print(f"    {label[:26]:<26} 주제 {prompt:<10} P(명사)={npb:.2f}  {top3(p) if x.max() > 0 else '(백지)'}")


# 5) 같은 그림을 지금 판정기(gpt-4.1-nano, 평론가 페르소나)에 보내 matched 비율 비교
def nano_matched(prompt, png):
    body = json.dumps({"promptText": prompt, "persona": "critic",
                       "imagePngBase64": base64.b64encode(png).decode()}).encode()
    try:
        r = urllib.request.urlopen(urllib.request.Request("http://127.0.0.1:8765/evaluate", data=body,
                                                          headers={"Content-Type": "application/json"}), timeout=30)
        return bool(json.loads(r.read())["matched"])
    except Exception:
        return None


if os.environ.get("NANO", "1") == "1":
    sample_n = noun_cases[:40]
    sample_s = scr[:40]
    with cf.ThreadPoolExecutor(8) as ex:
        mn = list(ex.map(lambda c: nano_matched("평범한 " + c[0], c[1]), sample_n))
        ms = list(ex.map(lambda c: nano_matched("평범한 " + c[0], c[1]), sample_s))
    ok_n = [m for m in mn if m is not None]; ok_s = [m for m in ms if m is not None]
    qn = np.mean(np.array(hits[:40]) >= TH); qs = np.mean(np.array(fp[:40]) >= TH)
    print(f"[5] 같은 40장씩 비교        사람 낙서 명사 인식   선 몇 개를 명사로 오인")
    print(f"    Quick Draw (기준 {TH})      {qn:.3f}               {qs:.3f}")
    print(f"    gpt-4.1-nano matched       {np.mean(ok_n):.3f} ({len(ok_n)}장)       {np.mean(ok_s):.3f} ({len(ok_s)}장)")
    json.dump({"nano_noun": mn, "nano_scribble": ms, "qd_noun": hits[:40], "qd_scribble": fp[:40],
               "nouns": [c[0] for c in sample_n]}, open("measure_nano.json", "w", encoding="utf-8"), ensure_ascii=False)
