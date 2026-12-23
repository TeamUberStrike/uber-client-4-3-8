"""vanilla icon pngs -> silhouette masks (only needed for NEW icons; data/masks.json = the 4.7.1 set).
python -I make_masks.py <icon_dir> <plan.json> <out masks.json>"""
import sys, json, numpy as np
from PIL import Image
D, plan, out = sys.argv[1], json.load(open(sys.argv[2])), sys.argv[3]

def mask(path, F=2, E=4):
    a = np.asarray(Image.open(path).convert('RGBA').resize((48, 48), Image.BICUBIC), float); rgb, al = a[..., :3], a[..., 3]
    bg = np.median(np.concatenate([rgb[:, F:F+E], rgb[:, -F-E:-F]], 1), 1, keepdims=True)  # per-row backdrop
    m = (np.sqrt(((rgb - bg) ** 2).sum(-1)) > 22) & (al > 128)
    m[:F] = m[-F:] = False; m[:, :F] = m[:, -F:] = False  # icon frame
    return m

icons = sorted({i for r in plan.values() for i in r['icons']})
json.dump({i: mask(f'{D}/{i}').astype(int).tolist() for i in icons}, open(out, 'w'))
print(len(icons), 'masks')
