# -*- coding: utf-8 -*-
"""판정 품질 측정기.

정해 둔 그림들을 프롬프트 변형마다 보내 보고, 사람이 적어 둔 기대 범위와 얼마나 맞는지,
그리고 **형용사를 실제로 보는지**를 잽니다.

    python AiService/eval/run_eval.py                       # 서버가 쓰는 프롬프트만
    python AiService/eval/run_eval.py --variants all         # 후보 전부 비교
    python AiService/eval/run_eval.py --repeat 3             # 같은 그림을 3회씩 (흔들림 측정)
    python AiService/eval/run_eval.py --save-images          # 보낸 그림을 파일로 남김

크레딧은 `호출 수 x 4` 쯤 듭니다(gpt-4o-mini 기준). 12개 그림 x 3개 변형 = 36회 ≈ 150.
"""

import argparse
import json
import os
import statistics
import sys
import time

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.dirname(HERE))

import cases as case_book                                   # noqa: E402
import doodles                                              # noqa: E402
import prompts                                              # noqa: E402
import server                                               # noqa: E402


def evaluate_once(key, prompt_text, png, model, timeout, system_rules):
    result, elapsed, error = server.call_gms(key, prompt_text, png, model, timeout, system_rules)
    if error is not None or result is None:
        return None, elapsed, error or "결과 없음"
    try:
        score = int(result.get("score", -1))
    except (TypeError, ValueError):
        return None, elapsed, f"score 를 읽을 수 없습니다: {result!r}"
    return {
        "score": max(0, min(server.MAXIMUM_SCORE, score)),
        "seen": (result.get("seen") or "").strip(),
        "matched": bool(result.get("matched", False)),
        "comment": (result.get("comment") or "").strip(),
    }, elapsed, None


def run_variant(name, system_rules, key, model, timeout, repeat, images):
    print(f"\n{'=' * 96}")
    print(f"프롬프트 변형: {name}")
    print(f"{'=' * 96}")
    print(f"{'그림':<16}{'주제':<14}{'기대':>7}{'점수':>7}{'판정':>6}  {'본 것':<18}한 줄 평")
    print("-" * 96)

    rows = []
    for index, (label, prompt_text, _maker, low, high, _why) in enumerate(case_book.CASES):
        png = images[index]
        scores = []
        last = None
        failure = None

        for _ in range(max(1, repeat)):
            result, _elapsed, error = evaluate_once(key, prompt_text, png, model, timeout, system_rules)
            if error is not None:
                failure = error
                break
            scores.append(result["score"])
            last = result

        if failure is not None or not scores:
            print(f"{label:<16}{prompt_text:<14}{'':>7}{'실패':>7}  {failure}")
            rows.append({"index": index, "label": label, "prompt": prompt_text,
                         "error": failure, "expected": [low, high]})
            continue

        score = round(statistics.mean(scores))
        inside = low <= score <= high
        spread = max(scores) - min(scores)
        mark = "O" if inside else "X"
        spread_note = f" ±{spread}" if spread else ""

        print(f"{label:<16}{prompt_text:<14}{f'{low}-{high}':>7}{score:>7}{mark:>6}  "
              f"{last['seen'][:16]:<18}{last['comment'][:34]}{spread_note}")

        rows.append({
            "index": index, "label": label, "prompt": prompt_text,
            "expected": [low, high], "score": score, "scores": scores,
            "inside": inside, "spread": spread,
            "seen": last["seen"], "matched": last["matched"], "comment": last["comment"],
        })

    scored = [row for row in rows if "score" in row]
    hit = sum(1 for row in scored if row["inside"])
    print("-" * 96)
    print(f"기대 범위 적중 {hit}/{len(scored)}"
          + (f"   반복 흔들림 최대 ±{max(row['spread'] for row in scored)}" if scored else ""))

    # 형용사를 실제로 보는가 — 이 도구를 만든 이유입니다.
    print("\n형용사 반영 (같은 명사, 형용사 단서만 다름)")
    deltas = []
    for adjective, base_index, cue_index in case_book.ADJECTIVE_PAIRS:
        base = next((row for row in scored if row["index"] == base_index), None)
        cue = next((row for row in scored if row["index"] == cue_index), None)
        if base is None or cue is None:
            print(f"  {adjective:<6} 측정 실패")
            continue
        delta = cue["score"] - base["score"]
        deltas.append(delta)
        verdict = "반영됨" if delta >= 2 else ("미약" if delta > 0 else "반영 안 됨")
        print(f"  {adjective:<6} 기준선 {base['score']} → 표현 {cue['score']}"
              f"   차이 {delta:+d}   {verdict}")

    if deltas:
        print(f"  평균 차이 {statistics.mean(deltas):+.1f}")

    return {
        "variant": name,
        "rows": rows,
        "hit": hit,
        "total": len(scored),
        "adjective_deltas": deltas,
    }


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--variants", default="server",
                        help="쉼표로 구분한 이름, 또는 all. 기본은 서버가 쓰는 것만")
    parser.add_argument("--repeat", type=int, default=1, help="같은 그림을 몇 번 보낼지")
    parser.add_argument("--model", default=None, help="기본은 .env 의 AI_MODEL")
    parser.add_argument("--save-images", action="store_true", help="보낸 그림을 파일로 남김")
    arguments = parser.parse_args()

    server.load_env()
    key = server.read_key()
    if not key:
        print("[!] GMS Key 를 찾지 못했습니다. AiService/.env 를 확인하십시오.")
        sys.exit(2)

    model = arguments.model or os.environ["AI_MODEL"]
    timeout = float(os.environ["AI_TIMEOUT_SEC"])

    names = (list(prompts.VARIANTS) if arguments.variants == "all"
             else [name.strip() for name in arguments.variants.split(",")])
    for name in names:
        if name not in prompts.VARIANTS:
            print(f"[!] 모르는 변형입니다: {name}. 가능한 값: {', '.join(prompts.VARIANTS)}")
            sys.exit(2)

    # 그림은 한 번만 만들어 모든 변형에 같은 것을 씁니다 — 그래야 비교가 됩니다.
    print("그림 만드는 중…")
    images = []
    image_directory = os.path.join(HERE, "images")
    if arguments.save_images:
        os.makedirs(image_directory, exist_ok=True)

    for index, (label, prompt_text, maker, _low, _high, _why) in enumerate(case_book.CASES):
        image = maker()
        images.append(doodles.to_png(image))
        if arguments.save_images:
            image.save(os.path.join(image_directory, f"{index:02d}_{label}.png"))

    calls = len(case_book.CASES) * max(1, arguments.repeat) * len(names)
    print(f"그림 {len(images)}장 · 변형 {len(names)}개 · 반복 {arguments.repeat}회"
          f" → 호출 {calls}회 (약 {calls * 4} 크레딧)")

    started = time.time()
    reports = [run_variant(name, prompts.VARIANTS[name], key, model, timeout,
                           arguments.repeat, images)
               for name in names]

    if len(reports) > 1:
        print(f"\n{'=' * 96}")
        print("변형 비교")
        print(f"{'=' * 96}")
        print(f"{'변형':<18}{'기대 적중':>10}{'형용사 평균 차이':>18}")
        for report in reports:
            average = (statistics.mean(report["adjective_deltas"])
                       if report["adjective_deltas"] else 0.0)
            hit_text = f"{report['hit']}/{report['total']}"
            print(f"{report['variant']:<18}{hit_text:>10}{average:>+18.1f}")

    report_directory = os.path.join(HERE, "reports")
    os.makedirs(report_directory, exist_ok=True)
    stamp = time.strftime("%Y%m%d-%H%M%S")
    path = os.path.join(report_directory, f"{stamp}.json")
    with open(path, "w", encoding="utf-8") as handle:
        json.dump({"model": model, "repeat": arguments.repeat, "reports": reports},
                  handle, ensure_ascii=False, indent=2)

    print(f"\n{time.time() - started:.0f}초 걸렸습니다. 기록: {os.path.relpath(path)}")


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    main()
