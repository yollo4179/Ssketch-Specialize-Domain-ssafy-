"""게임 조건 렌더로 학습/시험 세트를 만듭니다. 범주당 학습 4000, 시험 500(겹치지 않음)."""
import multiprocessing as mp, os, random
import numpy as np
from mapping import CLASSES
from prep import load_drawings, render_strokes, to_model_input

TRAIN, TEST = 4000, 500


def work(args):
    idx, name = args
    rng = random.Random(1234 + idx)
    drawings = load_drawings(os.path.join("raw", name + ".ndjson"), TRAIN + TEST)
    xs = np.stack([(to_model_input(render_strokes(d, rng=rng)) * 255).astype(np.uint8) for d in drawings])
    return idx, xs[:len(drawings) - TEST], xs[len(drawings) - TEST:]


if __name__ == "__main__":
    with mp.Pool(max(2, os.cpu_count() - 2)) as pool:
        res = pool.map(work, list(enumerate(CLASSES)))
    xtr = np.concatenate([r[1] for r in res]); ytr = np.concatenate([np.full(len(r[1]), r[0]) for r in res])
    xte = np.concatenate([r[2] for r in res]); yte = np.concatenate([np.full(len(r[2]), r[0]) for r in res])
    np.savez_compressed("data.npz", xtr=xtr, ytr=ytr, xte=xte, yte=yte)
    print("train", xtr.shape, "test", xte.shape, "min per class", min(len(r[1]) for r in res))
