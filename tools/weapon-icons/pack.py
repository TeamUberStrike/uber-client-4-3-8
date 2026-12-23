"""rolled renders -> gear-backdrop masters (512), cells, atlas sheets + json map + review sheet.
python -I pack.py <rolled_dir> <plan.json> <out_dir> [--cell 128] [--sheet 1024] [--skip a,b]"""
import json, os, sys
import numpy as np
from PIL import Image, ImageFilter
a = sys.argv; opt = lambda k, d: a[a.index(k)+1] if k in a else d
SRC, PLAN, OUT = a[1], json.load(open(a[2])), a[3]
CELL, SHEET, FIT = int(opt('--cell', 128)), int(opt('--sheet', 1024)), 0.81
SKIP = set(opt('--skip', '').split(',')) - {''}
PER = (SHEET // CELL) ** 2


def tile():  # dark slate card, soft top-left glow, rounded border
    y, x = np.mgrid[:512, :512] + .5
    glow = np.exp(-((x-243)**2 + (y-194)**2)/56000)
    rgb = [base + glow*gain + (y/512)*8 for base, gain in zip((14,16,21), (47,52,58))]
    dist = np.hypot(np.maximum(abs(x-256)-204, 0), np.maximum(abs(y-256)-204, 0))
    border = np.clip(dist-40, 0, 1); al = np.clip(44.5-dist, 0, 1)
    return Image.fromarray(np.dstack([*(c + border*(43-y*.062) for c in rgb), al*255]).astype('uint8'))


def compose(fg, bg):  # drop shadow under the weapon
    shade = Image.new('L', bg.size); shade.paste(fg.getchannel('A'), (0, 13))
    sh = Image.new('RGBA', bg.size, (3,5,9,0)); sh.putalpha(shade.filter(ImageFilter.GaussianBlur(12)).point(lambda v: v*.68))
    t = Image.alpha_composite(bg, sh); t.putalpha(bg.getchannel('A'))
    r = Image.alpha_composite(t, fg); r.paste((21,24,29,0), mask=r.getchannel('A').point(lambda v: 255 if not v else 0))
    return r


def fit(r):
    r = r.crop(r.getchannel('A').point(lambda v: 255 if v > 8 else 0).getbbox())
    k = FIT * 512 / max(r.size); r = r.resize((max(1, round(r.width*k)), max(1, round(r.height*k))), Image.Resampling.LANCZOS)
    fg = Image.new('RGBA', (512, 512)); fg.alpha_composite(r, ((512-r.width)//2, (512-r.height)//2 - 4))
    return fg


def cell(im):
    c = im.resize((CELL, CELL), Image.Resampling.LANCZOS)
    rgb = c.convert('RGB').filter(ImageFilter.UnsharpMask(radius=0.7, percent=45, threshold=1))
    c = Image.merge('RGBA', (*rgb.split(), c.getchannel('A')))
    c.paste((21,24,29,0), mask=c.getchannel('A').point(lambda v: 255 if not v else 0)); return c


os.makedirs(OUT + '/master', exist_ok=True); bg = tile()
names = [f for f in sorted(PLAN) if f not in SKIP and os.path.exists(f'{SRC}/{f}.png')]
sheets = [Image.new('RGBA', (SHEET, SHEET)) for _ in range(-(-len(names)//PER))]; amap, cells = {}, []
for j, f in enumerate(names):
    im = compose(fit(Image.open(f'{SRC}/{f}.png').convert('RGBA')), bg); im.save(f'{OUT}/master/{f}.png')
    c = cell(im); cells.append(c); s, k = divmod(j, PER); x, y = k % (SHEET//CELL) * CELL, k // (SHEET//CELL) * CELL
    sheets[s].paste(c, (x, y))
    for it in PLAN[f]['items']: amap[it] = [s, x, y, CELL, CELL]
for i, sh in enumerate(sheets): sh.save(f'{OUT}/weapon_icons_{i}.png')
json.dump(amap, open(f'{OUT}/weapon_icons.json', 'w'), indent=1)
N = 12; rv = Image.new('RGB', (N*(CELL+8)+8, -(-len(cells)//N)*(CELL+8)+8), (16,18,23))
for k, c in enumerate(cells): rv.paste(c, (8+k % N*(CELL+8), 8+k//N*(CELL+8)), c)
rv.save(f'{OUT}/review.jpg', quality=93)
print(len(cells), 'icons', len(sheets), 'sheets ->', OUT)
