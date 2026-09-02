"""BlackCat 실루엣 검증 (명세 §6).

형태 왜곡 여부를 눈대중으로 판단하지 않기 위한 도구입니다. 레퍼런스와 렌더에서 같은
방식으로 실루엣 프로파일을 뽑아 수치로 비교합니다.

    blender --background --python blackcat_verify.py -- <렌더폴더>

<b>판정은 후면 뷰로만 합니다.</b> 정면은 흰자가 크고 밝아서 "행마다 가장 긴 어두운 구간"
방식이 머리 대신 눈 옆 조각을 집습니다(머리폭이 0.35로 나오는 이유). 명세 §11에 적은
한계이고, 정면은 사람이 눈으로 확인합니다.
"""

import bpy
import numpy as np
import os
import sys

REFERENCE_DIR = r"C:\Users\SSAFY\specialized_project\ProjectDocs\Design"
TOLERANCE = 3.0


def load_luminance(path):
    image = bpy.data.images.load(path)
    width, height = image.size
    pixels = np.array(image.pixels[:], dtype=np.float32).reshape(height, width, 4)[::-1]
    bpy.data.images.remove(image)
    return pixels[..., 0] * 0.299 + pixels[..., 1] * 0.587 + pixels[..., 2] * 0.114


def longest_run(row):
    """행에서 가장 긴 연속 구간입니다. 휘스커처럼 떨어져 나온 얇은 요소를 제외합니다."""
    xs = np.where(row)[0]
    if len(xs) == 0:
        return None
    breaks = np.where(np.diff(xs) > 6)[0]
    starts = np.concatenate(([0], breaks + 1))
    ends = np.concatenate((breaks, [len(xs) - 1]))
    best = int(np.argmax(ends - starts))
    return xs[starts[best]], xs[ends[best]]


def metrics(luminance, threshold):
    dark = luminance < threshold
    rows = np.where(dark.any(axis=1))[0]
    if len(rows) == 0:
        return None
    top, bottom = rows.min(), rows.max()
    height = bottom - top + 1

    profile = np.array([
        (lambda run: (run[1] - run[0] + 1) if run else 0)(longest_run(dark[y]))
        for y in range(top, bottom + 1)
    ])

    head_lo, head_hi = int(height * 0.10), int(height * 0.62)
    neck_lo, neck_hi = int(height * 0.60), int(height * 0.75)
    head_max = profile[head_lo:head_hi].max()
    return {
        "머리폭/전체높이": head_max / height,
        "목 위치(%)": (neck_lo + int(np.argmin(profile[neck_lo:neck_hi]))) / height * 100,
        "귀 구간(%)": int(np.argmax(profile > head_max * 0.45)) / height * 100,
    }


def main():
    argv = sys.argv
    argv = argv[argv.index("--") + 1:] if "--" in argv else []
    render_dir = argv[0] if argv else "."

    reference = metrics(load_luminance(
        os.path.join(REFERENCE_DIR, "blackcat_back.webp")), 0.20)
    model = metrics(load_luminance(
        os.path.join(render_dir, "render_back.png")), 0.12)

    print(f"{'항목':<18}{'레퍼런스':>10}{'모델':>10}{'차이':>10}   판정(±{TOLERANCE}%)")
    print("── 후면 (판정 기준) ──")
    passed = True
    for key in reference:
        difference = model[key] - reference[key]
        deviation = (abs(difference) if "%" in key
                     else abs(difference) / max(abs(reference[key]), 1e-6) * 100)
        ok = deviation <= TOLERANCE
        passed &= ok
        print(f"  {key:<16}{reference[key]:>10.3f}{model[key]:>10.3f}"
              f"{difference:>+10.3f}   {'통과' if ok else '초과'}")

    print("\n판정:", "통과" if passed else "초과 — 명세 §5의 해당 단계로 되돌아갈 것")

    # 정면은 참고로만 찍습니다(위 docstring 참조).
    front = metrics(load_luminance(os.path.join(render_dir, "render_front.png")), 0.12)
    print(f"\n[참고] 정면 목 위치 {front['목 위치(%)']:.1f}% "
          f"— 흰자가 실루엣을 끊으므로 판정에 쓰지 않음")


if __name__ == "__main__":
    main()
