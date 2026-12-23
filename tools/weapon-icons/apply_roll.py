"""final renders -> rolled transparent pngs (source of truth for packing).
python -I apply_roll.py <pick.json> <render_dir> <rolled_dir>"""
import sys, os
from PIL import Image
import os as _o, sys as _s; _s.path.insert(0, _o.path.dirname(_o.path.abspath(__file__)))
from common import load, roll
P, d, out = load(sys.argv[1]), sys.argv[2], sys.argv[3]; os.makedirs(out, exist_ok=True)
for n, t in P['pick'].items():
    f = f'{d}/{n}.png'
    if os.path.exists(f): roll(Image.open(f).convert('RGBA'), t[4]).save(f'{out}/{n}.png')
