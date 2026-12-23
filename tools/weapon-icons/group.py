"""variants that share a mesh (alpha IoU > .93 at 3 cams) get ONE pooled cam, so skins of a gun match.
python -I group.py <pick.json> <spec.json> <render_dir>"""
import sys, json, collections, numpy as np
from PIL import Image
import os as _o, sys as _s; _s.path.insert(0, _o.path.dirname(_o.path.abspath(__file__)))
from common import load
P, s, d = load(sys.argv[1]), load(sys.argv[2]), sys.argv[3]
raw = load(sys.argv[1][:-5] + '_raw.json'); names = [it['name'] for it in s['items'] if it['name'] in raw]
n_cams = len(s['yaws']) * len(s['pitches']); probe = (n_cams // 16, n_cams // 2, n_cams * 15 // 16)
S = {n: [np.asarray(Image.open(f'{d}/{n}__{c:03d}.png').getchannel('A')) > 128 for c in probe] for n in names}
def same(a, b): return all((x & y).sum() / max(1, (x | y).sum()) > .93 for x, y in zip(S[a], S[b]))
groups = []
for n in names:
    g = next((g for g in groups if same(g[0], n)), None)
    (g.append(n) if g else groups.append([n]))
for g in groups:
    tot = collections.defaultdict(list)
    for n in g:
        for t in raw[n]: tot[tuple(t[1:])].append(t[0])
    full = {k: np.mean(v) for k, v in tot.items() if len(v) == len(g)}; k = max(full, key=full.get)
    for n in g: P['pick'][n] = [dict((tuple(x[1:]), x[0]) for x in raw[n])[k], *k]
P['groups'] = groups; json.dump(P, open(sys.argv[1], 'w'), indent=0)
print(len(groups), 'groups;', [g for g in groups if len(g) > 1][:8])
