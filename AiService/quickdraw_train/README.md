# Quick Draw 명사 분류기 학습

판정 서버(`../quickdraw.py`)가 쓰는 `../models/QuickDraw101.onnx` 를 만드는 스크립트입니다.
**학습 데이터(약 340MB)는 저장소에 넣지 않습니다.** 스크립트만으로 다시 만들 수 있습니다.

## 데이터와 라이선스

[Quick Draw Dataset](https://github.com/googlecreativelab/quickdraw-dataset) (Google,
CC BY 4.0) 의 `simplified` 획 데이터를 씁니다. 범주마다 파일 앞부분 3.5MB 만 받습니다
(약 7,000장, 그중 `recognized` 인 것만).

## 순서

이 폴더에서 실행합니다. 결과물은 이 폴더에 생깁니다.

```
python download.py      # raw/<범주>.ndjson 101개 (범주 목록 = ../quickdraw.py 의 CLASSES)
python build_data.py    # data.npz — 게임 조건 렌더, 범주당 학습 4000 · 시험 500 (약 1분)
python train.py         # 8 epoch, CPU 약 40분 → QuickDraw101.onnx, qd101.pt
cp QuickDraw101.onnx ../models/
python measure.py       # 판정 서버와 같은 경로로 측정 (판정 프록시가 떠 있으면 nano 비교까지)
```

`measure.py` 는 `QD_TH`(명사 인식 기준, 기본 0.5)와 `NANO=0`(nano 비교 끔)을 환경 변수로 받습니다.

## 범주를 바꾸려면

`../quickdraw.py` 의 `NOUN_TO_QD` 를 고칩니다. 모델 출력 순서(`CLASSES`)가 그 대응표에서
만들어지므로 **대응표를 바꾸면 반드시 다시 학습**해야 합니다. 대응표만 바꾸고 모델을 그대로
두면 출력 순서가 어긋나 엉뚱한 명사로 판정합니다.

## 측정 결과 (2026-09-27, 101범주, 파라미터 608,453개, 2.4MB)

| 측정 | 결과 |
|---|---|
| 시험 그림 5만 장, 101범주 top-1 | 0.815 |
| 사람 낙서 85장(명사 85개 × 1장, 게임 PNG 경로) 명사 인식, 기준 0.5 / 0.3 / 0.2 | 0.706 / 0.824 / 0.882 |
| 선 몇 개짜리 낙서 200장을 주제 명사로 잘못 봄, 기준 0.5 / 0.3 | 0.000 / 0.005 |
| 같은 사람 낙서 40장 — gpt-4.1-nano `matched` | 0.350 |
| 같은 선 몇 개 낙서 40장 — gpt-4.1-nano `matched` | 0.050 |

판정 서버는 기준 0.3 을 씁니다(`RECOGNIZED_PROBABILITY`).

**아직 확인하지 않은 것**: 실제 게임에서 사람이 그린 그림으로는 5장만 봤습니다. 위
"사람 낙서"는 Quick Draw 시험 그림을 게임 캔버스처럼 다시 그린 것입니다.
