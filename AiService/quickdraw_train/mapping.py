# -*- coding: utf-8 -*-
"""명사 대응표와 범주 순서는 판정 서버의 quickdraw.py 한 곳에만 둡니다(학습과 판정이 어긋나지 않게)."""
import os, sys

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
from quickdraw import CLASSES, DISTRACTORS, NOUN_TO_QD  # noqa: E402,F401
