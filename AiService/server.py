# -*- coding: utf-8 -*-
"""SSketch 그림 판정 프록시.

Unity 클라이언트가 그린 캔버스를 보내면, GMS(SSAFY AI 게이트웨이)를 거쳐 비전 모델에
묻고 0~10점과 한 줄 평을 돌려줍니다.

왜 Unity가 GMS를 직접 부르지 않고 이 프록시를 두는가:

  1. GMS 문서가 "클라이언트 코드에 키를 하드코딩하지 말라"고 명시합니다. Unity 빌드에
     들어간 문자열은 추출됩니다.
  2. 4인이 각자 호출하면 같은 그림에 서로 다른 점수가 나옵니다. 판정은 한 곳에서
     한 번만 일어나야 합니다.
  3. 모델·프롬프트·점수 기준을 바꿀 때 클라이언트를 다시 빌드하지 않아도 됩니다.

이 배치는 `Client/Docs/PROJECT_STRUCTURE.md`가 이미 그려 둔 경계와 같습니다:
    Drawing 기능 → Backend 클라이언트 → 우리 서버 → 외부 AI API

의존성이 없습니다(표준 라이브러리만). `python server.py` 로 띄웁니다.
"""

import base64
import hmac
import json
import math
import os
import ssl
import sys
import threading
import time
import urllib.error
import urllib.request
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer

import personas
import quickdraw

HERE = os.path.dirname(os.path.abspath(__file__))

GMS_BASE = "https://gms.ssafy.io/gmsapi"
OPENAI_PATH = "/api.openai.com/v1/chat/completions"

# 기본값. `.env` 로 덮어쓸 수 있습니다.
DEFAULTS = {
    "AI_HOST": "127.0.0.1",
    "AI_PORT": "8765",
    # 2026-09-26 gpt-4o-mini → gpt-4.1-nano. 페르소나 10명 × 3그림으로 비교했을 때 말투는
    # 대부분 유지되지만 기준·길이 규칙을 가끔 어깁니다. gpt-5-nano 는 temperature 를 1 로만
    # 받아(0.2 거부) 같은 그림에 같은 점수가 나오지 않아 쓰지 않습니다.
    "AI_MODEL": "gpt-4.1-nano",
    # 한 번 부를 때의 제한 시간입니다. 게임 쪽 요청 제한이 15초라(ArtworkEvaluationConfig)
    # 재시도까지 합쳐도 그 안에 끝나야 합니다 - AI_BUDGET_SEC 이 전체 상한입니다.
    "AI_TIMEOUT_SEC": "6",
    "AI_BUDGET_SEC": "12",
    "AI_MOCK": "0",
    # --- 외부에 열어 둘 때(배포 서버) 쓰는 방어입니다. 로컬 개발에서는 모두 꺼져 있습니다. ---
    # 비어 있지 않으면 요청 헤더 X-SSketch-Token 이 이 값과 같아야 합니다. 게임 빌드에서
    # 꺼낼 수 있는 값이라 완전한 보호는 아니고, 주소만 알고 두드리는 호출을 막는 정도입니다.
    "AI_CLIENT_TOKEN": "",
    # IP 하나가 1분에 보낼 수 있는 판정 요청 수입니다. 0 이면 제한하지 않습니다.
    # 게임은 호스트 한 명이 라운드마다 그림을 최대 6장 보냅니다. 같은 공인 IP(학원망) 뒤에서
    # 여러 방이 동시에 돌 수 있어 배포에서는 넉넉히 120 을 씁니다.
    "AI_RATE_PER_MIN": "0",
    # 1 이면 persona 가 없는 요청(기본 규칙)을 거부합니다. 측정 도구(eval)는 로컬에서만 씁니다.
    "AI_REQUIRE_PERSONA": "0",
    # 1 이면 Quick Draw 분류기(quickdraw.py)로 주제 명사를 먼저 확인해 모델에 알려 줍니다.
    # 0 이면 끕니다(측정에서 전후를 비교할 때). 모델·의존성이 없으면 켜 있어도 조용히 건너뜁니다.
    "AI_QUICKDRAW": "1",
}

# 최대 점수와 한 줄 평 길이는 클라이언트 쪽 EvaluationProtocol 과 맞춰야 합니다
# (Client/Assets/Game/Infrastructure/Network/Payloads/ReviewMessages.cs).
MAXIMUM_SCORE = 10
MAXIMUM_COMMENT_BYTES = 120

# 캔버스 한 장의 상한. 512px PNG 는 보통 5~60KB 라서 넉넉한 값입니다.
MAXIMUM_IMAGE_BYTES = 4 * 1024 * 1024

# 이 문구는 짐작이 아니라 측정으로 고른 것입니다. `eval/run_eval.py` 가 같은 그림 12장을
# 프롬프트 변형마다 보내 비교했고(2026-09-18, gpt-4o-mini), 결과는 이렇습니다:
#
#   변형              기대 적중   형용사 평균 차이
#   한 덩어리 기준(옛것)   9/12        +1.5
#   축 분리(지금 이것)    11/12       +2.8 ~ +3.0
#   축 분리 + 예시       11/12       +2.2
#
# "형용사 평균 차이" 는 같은 명사를 형용사 단서만 넣고 빼서 그렸을 때 벌어지는 점수 차로,
# 판정기가 형용사를 실제로 보는지를 재는 값입니다. **바꾸기 전에 eval 을 돌리십시오.**
#
# 2026-09-21: 점수 모델이 '합산' 으로 정해졌습니다. 사람은 한 명당 0~5 를 주고
# 인원수만큼 더하고(4인이면 0~20), AI 는 그 자체로 한 축이라 0~10 을 씁니다.
# 그래서 판정 눈금은 0~10 그대로입니다 - 위 측정값이 그대로 유효합니다.
SYSTEM_RULES = (
    "너는 파티 게임 'SSketch'의 그림 심사위원이다.\n"
    "플레이어는 마우스로 60초 안에 그림을 그렸다. 서툰 낙서가 정상이고, "
    "그림 실력 자체보다 '주제를 알아볼 수 있는가'를 우선해서 본다.\n"
    "주제는 '형용사 + 명사' 형태다. 점수를 내기 전에 두 가지를 따로 판단한다.\n"
    "  (1) 명사가 그림에 있는가\n"
    "  (2) 형용사가 그림에서 드러나는가 — 크기 비교 대상, 표정, 자세, 빛, 날씨, "
    "덧붙인 기호(Z, 눈물 등) 같은 단서로 판단한다\n"
    "채점 규칙:\n"
    "  0~1  백지이거나 의미 없는 선뿐\n"
    "  2~4  명사를 알아볼 수 없음\n"
    "  5~7  명사는 맞지만 형용사 단서가 없음\n"
    "  8~10 명사도 맞고 형용사도 드러남\n"
    "명사가 틀렸으면 형용사가 드러나도 4점을 넘기지 않는다.\n"
    "seen 에는 주제를 그대로 옮겨 적지 말고, 그림에서 실제로 보이는 것만 적는다. "
    "아무것도 알아볼 수 없으면 seen 을 빈 문자열로 둔다.\n"
    "comment 는 한국어 한 줄 평이며 40자를 넘기지 않는다. 플레이어에게 그대로 보여 줄 "
    "문장이므로, 못 그렸다고 비난하지 말고 무엇이 보였는지를 짚어 준다.\n"
    "반드시 아래 JSON 하나만 출력한다. 다른 말은 쓰지 않는다.\n"
    '{"score": 0-10 정수, "seen": "그림에서 실제로 보이는 것", '
    '"matched": true/false, "comment": "한국어 한 줄 평"}'
)


def load_env():
    """`.env` 를 읽어 환경 변수에 채웁니다. 이미 설정된 값은 덮어쓰지 않습니다."""
    path = os.path.join(HERE, ".env")
    if os.path.exists(path):
        with open(path, "r", encoding="utf-8-sig") as handle:
            for line in handle:
                line = line.strip()
                if not line or line.startswith("#") or "=" not in line:
                    continue
                name, value = line.split("=", 1)
                os.environ.setdefault(name.strip(), value.strip())

    for name, value in DEFAULTS.items():
        os.environ.setdefault(name, value)


def read_key():
    """GMS Key 를 찾습니다. 값은 절대 로그에 남기지 않습니다.

    찾는 순서:
      1. 환경 변수 `GMS_KEY`
      2. `.env` 의 `GMS_KEY`   (load_env 가 1번으로 올려놓습니다)
      3. `GMS_KEY_FILE` 이 가리키는 파일의 첫 줄
    """
    key = os.environ.get("GMS_KEY", "").strip()
    if key:
        return key

    key_file = os.environ.get("GMS_KEY_FILE", "").strip()
    if key_file and os.path.exists(key_file):
        with open(key_file, "r", encoding="utf-8-sig") as handle:
            return handle.read().strip()

    return ""


class RateLimiter:
    """IP 마다 최근 60초 동안의 요청 수를 셉니다. 여러 스레드가 함께 씁니다."""

    def __init__(self):
        self._lock = threading.Lock()
        self._hits = {}

    def allow(self, address, limit_per_minute, now=None):
        now = time.time() if now is None else now
        with self._lock:
            recent = [t for t in self._hits.get(address, []) if now - t < 60.0]
            if len(recent) >= limit_per_minute:
                self._hits[address] = recent
                return False
            recent.append(now)
            self._hits[address] = recent
            # 오래 조용한 IP 는 지워 메모리가 늘지 않게 합니다.
            if len(self._hits) > 1000:
                self._hits = {a: h for a, h in self._hits.items() if h and now - h[-1] < 60.0}
            return True


RATE_LIMITER = RateLimiter()

SENTENCE_ENDINGS = ".!?~"


def truncate_comment(text):
    """한 줄 평을 와이어 한도(UTF-8 120바이트) 안으로 자릅니다.

    한글은 한 글자가 3바이트라 40자가 상한입니다. 모델이 40자를 넘기면(gpt-4.1-nano 가
    자주 그럽니다) 글자 수로만 자를 때 "몸이 좀 더 자연스럽게 그려졌"처럼 문장이 중간에서
    끊겨 보입니다. 그래서 한도 안의 **마지막 문장 끝(. ! ? ~)** 에서 자릅니다. 문장 끝이
    없으면 글자 단위로 줄이고 "..."을 붙입니다.
    """
    if not isinstance(text, str):
        text = "" if text is None else str(text)
    text = text.strip().replace("\r", " ").replace("\n", " ")
    if len(text.encode("utf-8")) <= MAXIMUM_COMMENT_BYTES:
        return text

    cut = text
    while len(cut.encode("utf-8")) > MAXIMUM_COMMENT_BYTES:
        cut = cut[:-1]

    last_end = max(cut.rfind(mark) for mark in SENTENCE_ENDINGS)
    # 너무 앞에서 끊으면 거의 비므로, 절반 이상 남을 때만 문장 끝에서 자릅니다.
    if last_end >= len(cut) // 2:
        return cut[:last_end + 1].rstrip()

    while len((cut + "...").encode("utf-8")) > MAXIMUM_COMMENT_BYTES:
        cut = cut[:-1]
    return cut.rstrip(" ,") + "..."


# 칠한 비율이 이보다 낮으면 백지로 봅니다(512×512 에서 약 500픽셀 = 점 몇 개).
BLANK_INK_RATIO = 0.002

# 받는 그림의 한 변 상한입니다. 게임은 512 로 줄여 보냅니다(ArtworkPngEncoder).
# 크기 제한만 두면 10KB 짜리 9000×9000 PNG 가 통과해 풀어 놓는 순간 수 GB 를 씁니다
# (압축 폭탄). 같은 EC2 의 게임 서버까지 멈출 수 있어 해상도로도 막습니다.
MAXIMUM_IMAGE_SIDE = 1024

PNG_SIGNATURE = b"\x89PNG\r\n\x1a\n"


def png_dimensions(image_png):
    """PNG 헤더(IHDR)에서 (가로, 세로)를 읽습니다. PNG 가 아니면 None.

    픽셀을 풀지 않고 앞 24바이트만 봅니다 - Pillow 없이도, 풀기 전에 막을 수 있습니다.
    """
    if len(image_png) < 24 or not image_png.startswith(PNG_SIGNATURE) or image_png[12:16] != b"IHDR":
        return None
    width = int.from_bytes(image_png[16:20], "big")
    height = int.from_bytes(image_png[20:24], "big")
    return width, height


def measure_ink(image_png):
    """바탕색과 뚜렷이 다른 픽셀의 비율(0~1)입니다. 계산할 수 없으면 None 입니다.

    바탕은 가장 많은 색으로 봅니다 - 게임 캔버스 바탕은 흰색이 아니라 종이색이라
    "흰색이 아닌 픽셀"로 세면 백지도 100% 칠한 그림이 됩니다. 픽셀을 목록으로 펼치지
    않고 색별 개수(getcolors)로 셉니다 - 메모리가 색 가짓수에만 비례합니다.
    """
    try:
        import io

        from PIL import Image
    except ImportError:
        return None

    try:
        image = Image.open(io.BytesIO(image_png))
        width, height = image.size
        if width <= 0 or height <= 0 or max(width, height) > MAXIMUM_IMAGE_SIDE:
            return None
        colors = image.convert("RGB").getcolors(maxcolors=width * height)
    except Exception:                                           # noqa: BLE001
        return None
    if not colors:
        return None

    total = sum(count for count, _ in colors)
    background = max(colors, key=lambda item: item[0])[1]
    ink = sum(count for count, c in colors
              if max(abs(c[0] - background[0]), abs(c[1] - background[1]),
                     abs(c[2] - background[2])) > 40)
    return ink / total


def is_blank(image_png):
    """백지인지입니다. 계산할 수 없으면(Pillow 없음) None."""
    ratio = measure_ink(image_png)
    return None if ratio is None else ratio < BLANK_INK_RATIO


def describe_canvas(blank):
    """모델에게 줄 캔버스 참고 사항입니다. `blank` 는 is_blank() 의 결과입니다.

    작은 비전 모델은 백지를 받고도 주제대로 이야기를 지어내곤 합니다(2026-09-26, 동화
    작가 페르소나가 백지에 "고양이가 꿈나라로 떠났답니다"). 칠한 면적은 계산으로 확실히
    알 수 있으므로 알려 줍니다.
    """
    if blank:
        return ("이 그림은 백지다. 선이나 색이 하나도 없다. 그림에 없는 것을 있다고 말하지 "
                "않는다.")
    # 그림이 있으면 아무것도 알리지 않습니다. "캔버스의 약 5%가 칠해져 있다"를 붙였더니
    # 모델이 거의 빈 그림으로 읽어 고양이 그림이 4점 → 0.5점이 됐습니다(2026-09-26).
    # 낙서는 원래 면적이 작아서 비율이 판단을 흐립니다.
    return None


def call_gms(key, prompt_text, image_png, model, timeout, system_rules=None, notes=None):
    """GMS 를 거쳐 비전 모델에 묻습니다. (결과, 걸린 초, 오류) 를 돌려줍니다.

    `system_rules` 를 바꿔 넣을 수 있는 이유는 `eval/` 의 측정 도구가 프롬프트 여러 개를
    같은 그림에 돌려 비교하기 때문입니다. 서버 자신은 항상 기본값을 씁니다.
    """
    body = {
        "model": model,
        # 같은 그림에 매번 다른 점수가 나오면 게임 점수로 쓸 수 없습니다.
        # 0.2 에서 같은 그림 3회가 모두 같은 점수였습니다(2026-09-18 확인).
        "temperature": 0.2,
        "response_format": {"type": "json_object"},
        "messages": [
            {"role": "system", "content": system_rules or SYSTEM_RULES},
            {"role": "user", "content": [
                {"type": "text", "text": f"주제: {prompt_text}" +
                                         (f"\n참고: {notes}" if notes else "")},
                {"type": "image_url", "image_url": {
                    "url": "data:image/png;base64," + base64.b64encode(image_png).decode(),
                    # 낙서 판정에는 저해상도로 충분하고, 토큰이 해상도에 붙습니다.
                    "detail": "low",
                }},
            ]},
        ],
    }

    request = urllib.request.Request(
        GMS_BASE + OPENAI_PATH,
        data=json.dumps(body).encode("utf-8"),
        headers={"Content-Type": "application/json", "Authorization": f"Bearer {key}"},
        method="POST",
    )

    started = time.time()
    try:
        with urllib.request.urlopen(request, timeout=timeout, context=ssl.create_default_context()) as response:
            payload = json.loads(response.read().decode("utf-8"))
        text = payload["choices"][0]["message"]["content"]
        return json.loads(text), time.time() - started, None
    except urllib.error.HTTPError as error:
        detail = error.read().decode("utf-8", "replace")[:300]
        return None, time.time() - started, f"GMS HTTP {error.code}: {detail}"
    except json.JSONDecodeError as error:
        return None, time.time() - started, f"모델 응답이 JSON 이 아닙니다: {error}"
    except (KeyError, IndexError):
        return None, time.time() - started, "모델 응답 구조가 예상과 다릅니다"
    except Exception as error:                                  # noqa: BLE001
        return None, time.time() - started, f"{type(error).__name__}: {error}"


def mock_evaluate(image_png):
    """키 없이 화면을 붙여 볼 때 쓰는 모의 판정입니다.

    크레딧을 쓰지 않고, 칠한 넓이로 점수를 만듭니다 — 백지는 0점이 나오므로 화면이
    제대로 반응하는지 확인할 수 있습니다. Pillow 가 없으면 고정 5점입니다.
    """
    try:
        import io

        from PIL import Image
    except ImportError:
        return {"score": 5, "seen": "", "matched": True, "comment": "모의 판정입니다."}

    try:
        # 픽셀 목록 대신 밝기 히스토그램(256칸)으로 셉니다.
        histogram = Image.open(io.BytesIO(image_png)).convert("L").histogram()
    except Exception:                                           # noqa: BLE001
        return {"score": 0, "seen": "", "matched": False, "comment": "모의 판정: 그림을 읽지 못했습니다."}
    painted = sum(histogram[:240])
    ratio = painted / max(1, sum(histogram))
    score = min(MAXIMUM_SCORE, int(ratio / 0.22 * MAXIMUM_SCORE))
    return {
        "score": score,
        "seen": "",
        "matched": score >= 5,
        "comment": f"모의 판정입니다. 칠한 넓이 {ratio * 100:.1f}%",
    }


def text_field(value):
    """모델·요청이 준 값을 문자열로 받습니다. 문자열이 아니면 빈 문자열입니다."""
    return value.strip() if isinstance(value, str) else ""


def raw_score(result):
    """기본 규칙(0~10 정수) 점수를 읽습니다. 숫자가 아니거나 NaN·무한대면 0."""
    value = result.get("score", 0)
    if isinstance(value, bool):
        return 0
    try:
        value = float(value)
    except (TypeError, ValueError):
        return 0
    return int(value) if math.isfinite(value) else 0


class BadRequest(Exception):
    """400 번대로 돌려줄 입력 오류입니다."""

    def __init__(self, status, message):
        super().__init__(message)
        self.status = status


class Handler(BaseHTTPRequestHandler):
    server_version = "SSketchAi/1.0"
    # 느리게 보내거나 연결만 열어 두는 상대가 스레드를 붙잡지 않게 합니다.
    timeout = 30

    # 기본 로그가 요청마다 두 줄씩 찍혀 시끄럽습니다. 필요한 줄만 직접 찍습니다.
    def log_message(self, format, *args):                       # noqa: A002
        pass

    def _send(self, status, payload):
        raw = json.dumps(payload, ensure_ascii=False).encode("utf-8")
        self.send_response(status)
        self.send_header("Content-Type", "application/json; charset=utf-8")
        self.send_header("Content-Length", str(len(raw)))
        self.end_headers()
        self.wfile.write(raw)

    def do_GET(self):                                           # noqa: N802
        if self.path.startswith("/healthz"):
            self._send(200, {
                "ok": True,
                "model": os.environ["AI_MODEL"],
                "mock": os.environ["AI_MOCK"] == "1",
                "hasKey": bool(read_key()),
                "quickdraw": os.environ["AI_QUICKDRAW"] == "1" and quickdraw.is_available(),
            })
            return

        if self.path.startswith("/credit"):
            # 크레딧 정보는 서버 자신(같은 PC)에서만 봅니다. 외부에 열린 배포 서버에서 남은
            # 크레딧을 누구나 조회할 이유가 없습니다.
            if not self._is_loopback():
                self._send(403, {"error": "이 PC 에서만 조회할 수 있습니다"})
                return
            key = read_key()
            if not key:
                self._send(503, {"error": "GMS Key 가 없습니다"})
                return
            request = urllib.request.Request(
                GMS_BASE + "/key-info",
                headers={"authorization": f"Bearer {key}"},
                method="GET",
            )
            try:
                with urllib.request.urlopen(request, timeout=15) as response:
                    self._send(200, json.loads(response.read().decode("utf-8")))
            except Exception as error:                          # noqa: BLE001
                self._send(502, {"error": f"{type(error).__name__}: {error}"})
            return

        self._send(404, {"error": "없는 경로입니다"})

    def _is_loopback(self):
        return self.client_address[0] in ("127.0.0.1", "::1", "localhost")

    def _reject_unauthorized(self):
        """배포 서버 방어를 확인합니다. 거부했으면 True."""
        expected = os.environ["AI_CLIENT_TOKEN"]
        given = self.headers.get("X-SSketch-Token", "")
        if expected and not hmac.compare_digest(given.encode("utf-8"), expected.encode("utf-8")):
            self._send(401, {"error": "토큰이 맞지 않습니다"})
            return True

        limit = int(os.environ["AI_RATE_PER_MIN"] or 0)
        if limit > 0 and not RATE_LIMITER.allow(self.client_address[0], limit):
            self._send(429, {"error": "요청이 너무 많습니다. 잠시 후 다시 시도하십시오"})
            return True
        return False

    def do_POST(self):                                          # noqa: N802
        if not self.path.startswith("/evaluate"):
            self._send(404, {"error": "없는 경로입니다"})
            return

        if self._reject_unauthorized():
            return

        try:
            self._evaluate()
        except BadRequest as error:
            self._send(error.status, {"error": str(error)})
        except Exception as error:                              # noqa: BLE001
            # 예상 못 한 입력·모델 응답이어도 연결을 그냥 끊지 않고 오류 JSON 을 돌려줍니다.
            # 클라이언트는 실패로 보고 그 그림을 사람 평균만으로 둡니다.
            print(f"[X] 처리 중 예외: {type(error).__name__}: {error}")
            try:
                self._send(500, {"error": "판정 서버 내부 오류"})
            except Exception:                                   # noqa: BLE001
                pass

    def _read_body(self):
        try:
            length = int(self.headers.get("Content-Length") or 0)
        except ValueError:
            length = 0
        if length <= 0 or length > MAXIMUM_IMAGE_BYTES * 2:
            raise BadRequest(413, "본문이 비었거나 너무 큽니다")

        try:
            body = json.loads(self.rfile.read(length).decode("utf-8"))
        except (UnicodeDecodeError, json.JSONDecodeError) as error:
            raise BadRequest(400, f"JSON 파싱 실패: {error}")
        if not isinstance(body, dict):
            raise BadRequest(400, "본문은 JSON 객체여야 합니다")
        return body

    def _evaluate(self):
        body = self._read_body()

        prompt_text = text_field(body.get("promptText"))
        image_base64 = body.get("imagePngBase64")
        artwork_id = text_field(body.get("artworkId")) or "-"
        persona_id = body.get("persona")

        # 페르소나가 오면 그 캐릭터의 기준(0~5점)으로 채점합니다. 없거나 모르는 id 면
        # 기존 기본 규칙(0~10)을 씁니다 - eval 도구와 옛 클라이언트가 그대로 동작합니다.
        persona = personas.find(persona_id if isinstance(persona_id, str) else None)
        if persona is None and os.environ["AI_REQUIRE_PERSONA"] == "1":
            raise BadRequest(400, "persona 가 필요합니다")

        if not prompt_text:
            raise BadRequest(400, "promptText 가 비었습니다")
        if not isinstance(image_base64, str) or not image_base64:
            raise BadRequest(400, "imagePngBase64 가 비었습니다")

        try:
            image_png = base64.b64decode(image_base64, validate=True)
        except Exception:                                       # noqa: BLE001
            raise BadRequest(400, "imagePngBase64 를 디코딩할 수 없습니다")

        if not image_png:
            raise BadRequest(400, "이미지가 비었습니다")
        if len(image_png) > MAXIMUM_IMAGE_BYTES:
            raise BadRequest(413, f"이미지가 {MAXIMUM_IMAGE_BYTES} 바이트를 넘습니다")

        # 픽셀을 풀기 전에 헤더로 해상도를 봅니다(압축 폭탄 방지). 모의 판정에도 같습니다.
        size = png_dimensions(image_png)
        if size is None:
            raise BadRequest(400, "PNG 이미지가 아닙니다")
        if min(size) <= 0 or max(size) > MAXIMUM_IMAGE_SIDE:
            raise BadRequest(413, f"이미지 해상도 {size[0]}x{size[1]} 는 받을 수 없습니다 "
                                  f"(한 변 {MAXIMUM_IMAGE_SIDE} 이하)")

        started = time.time()
        mock = os.environ["AI_MOCK"] == "1"

        # 백지인지는 한 번만 계산합니다(모델에 줄 참고 사항과 점수 고정 둘 다에 씁니다).
        blank = bool(persona) and not mock and is_blank(image_png) is True

        # 주제 명사를 그렸는지는 Quick Draw 분류기가 봅니다. gpt-4.1-nano 는 60초 낙서에서
        # 명사를 자주 놓쳐(사람 낙서 40장 중 35%만 알아봄, 분류기는 75%) 윤곽을 그린 그림과
        # 선 몇 개가 같은 점수를 받았습니다. 채점 기준은 그대로 두고, 알아본 사실만 모델에
        # 알리고 matched 를 확정합니다. 판정할 수 없는 명사면 None 이고 예전과 같습니다.
        qd_probability = None
        if persona and not mock and not blank and os.environ["AI_QUICKDRAW"] == "1":
            qd_probability = quickdraw.noun_probability(image_png, prompt_text)
        qd_recognized = qd_probability is not None and qd_probability >= quickdraw.RECOGNIZED_PROBABILITY

        if mock:
            result = mock_evaluate(image_png)
            source, error = "mock", None
        else:
            key = read_key()
            if not key:
                self._send(503, {"error": "GMS Key 가 없습니다. AiService/.env 를 확인하십시오"})
                return

            model = os.environ["AI_MODEL"]
            timeout = float(os.environ["AI_TIMEOUT_SEC"])
            budget = float(os.environ["AI_BUDGET_SEC"])
            rules = personas.system_rules(persona) if persona else None
            # 페르소나 채점에만 캔버스 참고 사항을 붙입니다. 기본 규칙은 측정된 그대로 둡니다.
            notes = describe_canvas(blank) if persona else None
            if qd_recognized:
                noun = quickdraw.noun_of(prompt_text)
                notes = (f"낙서 인식기가 이 그림에서 '{noun}'을(를) 알아봤다. 주제의 명사는 그려져 "
                         f"있는 것으로 보고 matched 는 true 로 한다. 형용사와 나머지는 네 기준대로 본다.")
            result, _, error = call_gms(key, prompt_text, image_png, model, timeout, rules, notes)

            # 남은 시간이 있을 때만 한 번 다시 시도합니다. 게임은 15초 뒤 포기하므로 그 뒤에
            # 돌아오는 답은 크레딧만 쓰고 버려집니다.
            if error is not None:
                remaining = budget - (time.time() - started)
                if remaining >= 2.0:
                    print(f"  재시도: {error}")
                    result, _, error = call_gms(key, prompt_text, image_png, model,
                                                min(timeout, remaining), rules, notes)
            source = "gms"

        elapsed_ms = int((time.time() - started) * 1000)

        if error is None and not isinstance(result, dict):
            error = "모델 응답이 JSON 객체가 아닙니다"

        if error is not None or result is None:
            print(f"[X] artwork={artwork_id} prompt={prompt_text!r} {elapsed_ms}ms {error}")
            # 502 를 주고 점수를 지어내지 않습니다. 클라이언트가 대체 점수를 쓸지
            # 다시 시도할지 판단하게 둡니다.
            self._send(502, {"error": error or "판정 실패", "elapsedMs": elapsed_ms})
            return

        if qd_recognized:
            # 모델이 참고 사항을 무시해도 명사 인식은 분류기 판단으로 확정합니다. 채점 로봇은
            # 이 값으로 점수를 계산하므로(compose_robot) result 에도 적습니다.
            result["matched"] = True
        matched = personas.as_bool(result.get("matched"))
        seen = text_field(result.get("seen"))
        comment = result.get("comment")

        if blank:
            # 백지 점수는 페르소나 기준표대로 고정합니다. 작은 모델은 "백지 1점" 같은 규칙을
            # 자주 어깁니다(gpt-4.1-nano 의 다정한 선생님이 0점). 백지는 계산으로 확실히 알
            # 수 있으니 모델에 맡기지 않습니다. 한 줄 평은 모델의 것을 그대로 씁니다.
            score = personas.to_half_points(persona["blank_score"])
            matched = False
            seen = ""
        elif persona and not mock:
            # 페르소나는 0~5점(0.5 단위)으로 답합니다. 0.5점 단위 정수로 바꿉니다.
            score = personas.to_half_points(result.get("score", 0))
        else:
            score = raw_score(result)

        if persona and not mock and persona.get("composer") == "robot":
            # 채점 로봇은 모델이 준 예/아니오 판정으로 점수와 문장을 서버가 만듭니다.
            score, comment = personas.compose_robot(result, blank)

        payload = {
            "persona": persona["id"] if persona else "",
            "score": max(0, min(MAXIMUM_SCORE, score)),
            "matched": matched,
            "seen": seen,
            "comment": truncate_comment(comment),
            "model": os.environ["AI_MODEL"],
            "source": source,
            "elapsedMs": elapsed_ms,
        }
        print(f"[O] artwork={artwork_id} prompt={prompt_text!r} persona={payload['persona'] or '-'} "
              f"score={payload['score']} matched={matched} "
              f"qd={'-' if qd_probability is None else f'{qd_probability:.2f}'} "
              f"seen={payload['seen']!r} {elapsed_ms}ms")
        self._send(200, payload)



def main():
    load_env()

    host = os.environ["AI_HOST"]
    port = int(os.environ["AI_PORT"])
    mock = os.environ["AI_MOCK"] == "1"
    key = read_key()

    if not mock and not key:
        print("[!] GMS Key 를 찾지 못했습니다.")
        print("    AiService/.env 에 GMS_KEY=... 또는 GMS_KEY_FILE=<키 파일 경로> 를 넣으십시오.")
        print("    키 없이 화면만 붙여 보려면 AI_MOCK=1 로 띄우면 됩니다.")
        sys.exit(2)

    print(f"SSketch AI 판정 프록시  http://{host}:{port}")
    print(f"  모델   {os.environ['AI_MODEL']}" + ("  (모의 판정 모드)" if mock else ""))
    print(f"  키     {'있음 (' + str(len(key)) + '자)' if key else '없음'}")
    print(f"  경로   POST /evaluate · GET /healthz · GET /credit")

    server = ThreadingHTTPServer((host, port), Handler)
    server.daemon_threads = True
    try:
        server.serve_forever()
    except KeyboardInterrupt:
        print("\n종료합니다.")
        server.shutdown()


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    threading.current_thread().name = "main"
    main()
