"""IoU of every grid render vs the vanilla mask, with 2D roll. Picks one cam per weapon.
python -I score.py <plan.json> <masks.json> <out pick.json> <spec.json>=<render_dir> [...]
guns get a small pull toward the most common gun cam (one family look); *-melee are free."""
import sys, json, collections, numpy as np
from PIL import Image
import os as _o, sys as _s; _s.path.insert(0, _o.path.dirname(_o.path.abspath(__file__)))
from common import load, norm, iou, cams
plan, masks, out = load(sys.argv[1]), load(sys.argv[2]), sys.argv[3]
raw = {}
for arg in sys.argv[4:]:
    sp, d = arg.split('='); s = load(sp); tag = sp.replace('\\', '/').split('/')[-1][:-5]
    for it in s['items']:
        n = it['name']; V = norm(np.array(masks[plan[n]['icons'][0]], bool))
        rolls = range(-30, 31, 5) if n.endswith('-melee') else range(-12, 13, 3)
        for ci, (y, p) in enumerate(cams(s)):
            try: im = Image.open(f'{d}/{n}__{ci:03d}.png').getchannel('A')
            except FileNotFoundError: continue
            for r in rolls:
                m = norm(np.asarray(im.rotate(r, resample=Image.BILINEAR)) > 128)
                if m is not None: raw.setdefault(n, []).append((iou(m, V), tag, y, p, r))
json.dump(raw, open(out[:-5] + '_raw.json', 'w'))
best = {n: max(v) for n, v in raw.items()}
gl = collections.Counter(b[1:4] for n, b in best.items() if not n.endswith('-melee')).most_common(1)[0][0]
def sc(t): return t[0] - .003*abs(t[2]-gl[1]) - .003*abs(t[3]-gl[2]) - .004*abs(t[4]) - (.01 if t[1] != gl[0] else 0)
pick = {n: list(max(v) if n.endswith('-melee') else max(v, key=sc)) for n, v in raw.items()}
json.dump({'global': gl, 'pick': pick}, open(out, 'w'), indent=0)
for n, t in sorted(pick.items(), key=lambda kv: kv[1][0])[:20]: print(f'{n:30s} {t[0]:.3f} {t[1]} y{t[2]} p{t[3]} r{t[4]}')
