"""vanilla icon | new render, side by side. python -I compare.py <plan.json> <icon_dir> <rolled_dir> <a,b,c> <out.jpg>"""
import sys
from PIL import Image, ImageDraw
import os as _o, sys as _s; _s.path.insert(0, _o.path.dirname(_o.path.abspath(__file__)))
from common import load
plan, V, D, names, out = load(sys.argv[1]), sys.argv[2], sys.argv[3], sys.argv[4].split(','), sys.argv[5]
S = 260; cols = 4; rows = -(-len(names)//cols)
sh = Image.new('RGB', (cols*S*2, rows*(S+16)), (16, 18, 24)); d = ImageDraw.Draw(sh)
for i, n in enumerate(names):
    x, y = (i % cols)*S*2, (i//cols)*(S+16)
    sh.paste(Image.open(f'{V}/{plan[n]["icons"][0]}').convert('RGB').resize((S, S), Image.LANCZOS), (x, y))
    r = Image.open(f'{D}/{n}.png').convert('RGBA'); r = r.crop(r.getchannel('A').getbbox()); k = min((S-16)/r.width, (S-16)/r.height)
    r = r.resize((int(r.width*k), int(r.height*k)), Image.LANCZOS)
    t = Image.new('RGBA', (S, S), (34, 37, 46, 255)); t.alpha_composite(r, ((S-r.width)//2, (S-r.height)//2)); sh.paste(t.convert('RGB'), (x+S, y))
    d.text((x+4, y+S+2), n, fill=(220, 220, 220))
sh.save(out, quality=90)
