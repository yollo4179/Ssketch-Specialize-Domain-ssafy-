"""작은 CNN 을 학습하고 가중치를 한 파일에 넣은 ONNX 로 내보냅니다."""
import time
import numpy as np, torch, torch.nn as nn
from mapping import CLASSES

torch.manual_seed(0)
torch.set_num_threads(max(1, torch.get_num_threads()))


class SmallNet(nn.Module):
    def __init__(self, n):
        super().__init__()
        def block(i, o):
            return nn.Sequential(nn.Conv2d(i, o, 3, padding=1), nn.BatchNorm2d(o), nn.ReLU(),
                                 nn.Conv2d(o, o, 3, padding=1), nn.BatchNorm2d(o), nn.ReLU(), nn.MaxPool2d(2))
        self.features = nn.Sequential(block(1, 32), block(32, 64), block(64, 128))   # 28→14→7→3
        self.head = nn.Sequential(nn.Flatten(), nn.Dropout(0.3), nn.Linear(128 * 3 * 3, 256), nn.ReLU(),
                                  nn.Dropout(0.3), nn.Linear(256, n))

    def forward(self, x):
        return self.head(self.features(x))


def main():
    d = np.load("data.npz")
    xtr = torch.from_numpy(d["xtr"]).float().div_(255).unsqueeze(1)
    ytr = torch.from_numpy(d["ytr"]).long()
    xte = torch.from_numpy(d["xte"]).float().div_(255).unsqueeze(1)
    yte = torch.from_numpy(d["yte"]).long()
    model = SmallNet(len(CLASSES))
    epochs, bs = 8, 256
    opt = torch.optim.AdamW(model.parameters(), 2e-3, weight_decay=1e-4)
    sched = torch.optim.lr_scheduler.OneCycleLR(opt, 3e-3, total_steps=epochs * ((len(xtr) + bs - 1) // bs))
    lossf = nn.CrossEntropyLoss(label_smoothing=0.05)
    for ep in range(epochs):
        model.train(); t = time.time(); perm = torch.randperm(len(xtr)); tot = 0
        for i in range(0, len(xtr), bs):
            idx = perm[i:i + bs]
            xb = xtr[idx]
            # 작은 이동 증강: 사람이 캔버스 어디에 그렸든 전처리가 가운데로 모으지만, 칸 단위 흔들림은 남습니다
            if torch.rand(1).item() < 0.5:
                xb = torch.roll(xb, shifts=(int(torch.randint(-1, 2, (1,))), int(torch.randint(-1, 2, (1,)))), dims=(2, 3))
            loss = lossf(model(xb), ytr[idx])
            opt.zero_grad(); loss.backward(); opt.step(); sched.step(); tot += loss.item() * len(idx)
        model.eval()
        with torch.no_grad():
            acc = sum((model(xte[j:j + 2048]).argmax(1) == yte[j:j + 2048]).sum().item() for j in range(0, len(xte), 2048)) / len(xte)
        print(f"epoch {ep + 1} loss {tot / len(xtr):.3f} test_top1 {acc:.3f} {time.time() - t:.0f}s", flush=True)
    torch.save(model.state_dict(), "qd101.pt")
    model.eval()
    # 가중치를 .onnx 안에 넣습니다(dynamo=False). 따로 빠지면 유니티/런타임이 빈 그래프를 읽습니다.
    # 배치 크기는 자유롭게 둡니다(측정은 여러 장을 한 번에 넣습니다). 다 되면 ../models/ 로 복사합니다.
    torch.onnx.export(model, torch.zeros(1, 1, 28, 28), "QuickDraw101.onnx", input_names=["input"],
                      output_names=["logits"], opset_version=17, dynamo=False,
                      dynamic_axes={"input": {0: "n"}, "logits": {0: "n"}})
    open("classes.txt", "w", encoding="utf-8").write("\n".join(CLASSES))
    print("params", sum(p.numel() for p in model.parameters()))


if __name__ == "__main__":
    main()
