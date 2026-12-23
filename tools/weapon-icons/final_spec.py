"""pick.json -> one 512 px Unity spec per lens tag (cam = picked yaw/pitch).
python -I final_spec.py <pick.json> <items.json> <out_dir> [glow names comma list]
tag lens: *ortho -> ortho; *f35/f50/f60/f65 -> perspective at that fov."""
import sys, json, re, os
import os as _o, sys as _s; _s.path.insert(0, _o.path.dirname(_o.path.abspath(__file__)))
from common import load
P, items, out = load(sys.argv[1]), {i['name']: i['prefab'] for i in load(sys.argv[2])}, sys.argv[3]
glow = set(sys.argv[4].split(',')) if len(sys.argv) > 4 else set()
os.makedirs(out, exist_ok=True); by = {}
for n, (_, tag, y, p, r) in P['pick'].items():
    m = re.search(r'f(\d+)$', tag); lens = ('persp', int(m.group(1))) if m else ('ortho', 20)
    by.setdefault(lens, []).append({'name': n, 'prefab': items[n], 'cam': [y, p, 0], 'glow': n in glow})
for (kind, fov), its in by.items():
    f = f'{out}/final_{kind}{fov}.json'
    json.dump({'res': 512, 'persp': kind == 'persp', 'fov': fov, 'yaws': [0], 'pitches': [0], 'items': its}, open(f, 'w'))
    print(f, len(its))
