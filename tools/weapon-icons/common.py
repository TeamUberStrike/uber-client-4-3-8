import json, numpy as np
from PIL import Image
G = 48

def load(p): return json.load(open(p))

def norm(m):
    ys, xs = np.nonzero(m)
    if len(xs) < 5: return None
    m = m[ys.min():ys.max()+1, xs.min():xs.max()+1]; h, w = m.shape; s = max(h, w)
    c = np.zeros((s, s), np.uint8); c[(s-h)//2:(s-h)//2+h, (s-w)//2:(s-w)//2+w] = m
    return np.asarray(Image.fromarray(c*255).resize((G, G), Image.BILINEAR)) > 100

def iou(a, b): return float((a & b).sum() / max(1, (a | b).sum()))

def cams(spec): return [(y, p) for y in spec['yaws'] for p in spec['pitches']]

def roll(im, deg):
    big = Image.new('RGBA', (724, 724)); big.paste(im, ((724 - im.width)//2, (724 - im.height)//2))
    x = big.rotate(deg, resample=Image.BICUBIC); return x.crop(x.getchannel('A').getbbox())
