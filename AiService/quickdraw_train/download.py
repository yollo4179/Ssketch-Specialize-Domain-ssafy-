"""Quick Draw simplified ndjson 의 앞부분만 받습니다(HTTP Range). 범주당 약 3MB."""
import concurrent.futures as cf, os, urllib.parse, urllib.request
from mapping import CLASSES

BYTES = 3_500_000
os.makedirs("raw", exist_ok=True)

def get(c):
    path = os.path.join("raw", c + ".ndjson")
    if os.path.exists(path) and os.path.getsize(path) > 1_000_000:
        return c, "cached"
    url = "https://storage.googleapis.com/quickdraw_dataset/full/simplified/" + urllib.parse.quote(c) + ".ndjson"
    req = urllib.request.Request(url, headers={"Range": f"bytes=0-{BYTES - 1}"})
    data = urllib.request.urlopen(req, timeout=120).read()
    data = data[: data.rfind(b"\n") + 1]           # 마지막 잘린 줄은 버립니다
    open(path, "wb").write(data)
    return c, f"{data.count(b'\n')} lines"

with cf.ThreadPoolExecutor(12) as ex:
    for c, info in ex.map(get, CLASSES):
        print(c, info)
print("classes", len(CLASSES))
