"""Generate the selection rings for the in-game drawing right panel.

The approved RightPanelUI package ships Tools/selection_ring.png with binary alpha and
matte fringe pixels (pure black / pure yellow) left over from background removal, which
alias badly in Unity. This script rebuilds both rings from that sprite's colour profile:

- Tools/selection_ring.png      : same circular ring, anti-aliased, with a soft gold halo.
- Palette/swatch_selection_ring.png : the same profile on a rounded square that matches the
  swatch silhouette (the package has no palette selection sprite). 384x384; place it over a
  320x320 swatch sprite at 1.2x the swatch rect, same centre.

Usage: python make_selection_rings.py <package RightPanelUI dir> <project RightPanel dir>
"""
import sys

import numpy as np
from PIL import Image

HALO_COLOR = np.array([255, 214, 70], np.float32)
HALO_WIDTH = 12.0
HALO_ALPHA = 0.45


def radial_profile(package_dir):
    """Median ring colour per radius (inner edge -> outer edge), ignoring matte fringe pixels."""
    ring = np.array(Image.open(f"{package_dir}/Tools/selection_ring.png").convert("RGBA")).astype(np.float32)
    mask = ring[..., 3] > 0
    rgb = ring[..., :3]
    fringe = (rgb.sum(-1) < 30) | ((rgb[..., 0] > 250) & (rgb[..., 1] > 250) & (rgb[..., 2] < 10))
    ys, xs = np.nonzero(mask)
    cx, cy = xs.mean(), ys.mean()
    yy, xx = np.mgrid[0:ring.shape[0], 0:ring.shape[1]]
    radius = np.hypot(xx - cx, yy - cy)

    angles = 360
    samples = []
    for r in range(150, 256):
        band = (np.abs(radius - r) < 0.5)
        coverage = mask[band].mean() if band.any() else 0
        clean = band & mask & ~fringe
        if coverage > 0.95 and clean.sum() > angles // 4:
            samples.append((r, np.median(rgb[clean], axis=0)))
    inner, outer = samples[0][0], samples[-1][0]
    profile = np.array([color for _, color in samples], np.float32)
    return profile, inner, outer


def sample(profile, t):
    index = np.clip(t, 0, 1) * (len(profile) - 1)
    lo = np.floor(index).astype(int)
    hi = np.minimum(lo + 1, len(profile) - 1)
    frac = (index - lo)[..., None]
    return profile[lo] * (1 - frac) + profile[hi] * frac


def render(profile, distance, band_start, band_width):
    """distance: signed distance from the shape (positive = outward)."""
    t = (distance - band_start) / band_width
    rgb = sample(profile, t)
    edge = np.minimum(distance - band_start, band_start + band_width - distance)
    alpha = np.clip(edge + 0.5, 0, 1)
    outside = distance - band_start - band_width
    halo = np.clip(1 - outside / HALO_WIDTH, 0, 1) * (outside > 0)
    rgb = np.where((halo > 0)[..., None], HALO_COLOR, rgb)
    alpha = np.maximum(alpha, halo * HALO_ALPHA)
    return np.dstack([rgb, alpha * 255]).clip(0, 255).astype(np.uint8)


def tool_ring(profile, inner, outer):
    size = 512
    ys, xs = np.mgrid[0:size, 0:size].astype(np.float32) + 0.5
    # Outer edge sits at the package radius; halo spreads just beyond it.
    shrink = HALO_WIDTH * 0.5
    distance = np.hypot(xs - size / 2, ys - size / 2)
    return render(profile, distance, inner - shrink, outer - inner)


def swatch_ring(profile):
    size, swatch_canvas = 384, 320
    center, half, radius = (160.5, 160.5), (148.0, 132.0), 60.0   # measured from swatch_*.png
    gap, thickness = 7.0, 22.0
    offset = (size - swatch_canvas) / 2.0
    ys, xs = np.mgrid[0:size, 0:size].astype(np.float32) + 0.5 - offset
    qx = np.abs(xs - center[0]) - (half[0] - radius)
    qy = np.abs(ys - center[1]) - (half[1] - radius)
    distance = np.hypot(np.maximum(qx, 0), np.maximum(qy, 0)) + np.minimum(np.maximum(qx, qy), 0) - radius
    return render(profile, distance, gap, thickness)


def main(package_dir, project_dir):
    profile, inner, outer = radial_profile(package_dir)
    Image.fromarray(tool_ring(profile, inner, outer), "RGBA").save(f"{project_dir}/Tools/selection_ring.png")
    Image.fromarray(swatch_ring(profile), "RGBA").save(f"{project_dir}/Palette/swatch_selection_ring.png")


if __name__ == "__main__":
    main(sys.argv[1], sys.argv[2])
