# Manual fixes applied after the camera search (owner-reviewed 12-23). Run after uicon_final renders + roll.
# python -I manual_fixes.py <rolled_dir> <unity_render_dir> <spin_dir>
import sys, numpy as np
from PIL import Image
R, U, S = sys.argv[1], sys.argv[2], sys.argv[3]

def roll(src, deg, dst):
    im = Image.open(src).convert('RGBA'); big = Image.new('RGBA', (724, 724)); big.paste(im, (106, 106))
    x = big.rotate(deg, resample=Image.BICUBIC); x.crop(x.getchannel('A').getbbox()).save(dst)

# Sickle: picked by eye, ortho y240 p0, roll 75 (silhouette IoU too weak)
roll(f'{U}/sickle-melee.png', 75, f'{R}/sickle-melee.png')
# Beretta + Silver: prefab lies on its side -> persp35 y90 p-80, roll 14 (IoU 0.82)
for n in ('beretta-hg', 'beretta-silver-hg'): roll(f'{U}/{n}.png', 14, f'{R}/{n}.png')
# Ultima Cannon: glow=true render (additive pass + muzzle coils kept), f65 y135 p15, roll 3
roll(f'{U}/ultimacannon-cn.png', 3, f'{R}/ultimacannon-cn.png')
# Tec-9 + Silver: 2022 prefab body has no mesh -> wiki spin frame r1_090 (vanilla side pose)
for n in ('tec9-mg', 'tec9-silver-mg'):
    im = Image.open(f'{S}/{n}/r1_090.png').convert('RGBA'); im.crop(im.getchannel('A').getbbox()).save(f'{R}/{n}.png')

def ycc_shift(n, k, lk, sat, vicon, vmask):
    v = np.asarray(Image.open(vicon).convert('RGB').resize(vmask.shape[::-1]).convert('YCbCr')).astype(float)[vmask]
    v = v[v[:, 0] > 40]
    r = Image.open(f'{R}/{n}.png').convert('RGBA'); a = np.asarray(r)[..., 3]
    rl = np.asarray(r.convert('RGB').convert('YCbCr')).astype(float); m = a > 128; out = rl.copy()
    for c in (1, 2):
        out[..., c] = 128 + (rl[..., c] - 128) * sat + k * (v[:, c].mean() - 128 - (rl[m][:, c].mean() - 128) * sat)
    out[..., 0] = rl[..., 0] + lk * (v[:, 0].mean() - rl[m][:, 0].mean())
    o = Image.fromarray(np.clip(out, 0, 255).astype(np.uint8), 'YCbCr').convert('RGBA'); o.putalpha(Image.fromarray(a)); o.save(f'{R}/{n}.png')

if len(sys.argv) > 5:  # optional: <vanilla_icons_dir> <masks.json>
    import json
    masks = json.load(open(sys.argv[5])); V = sys.argv[4]
    # Gun o' War (SplatterGun_ManOWar): cyan grade toward vanilla icon_0114
    ycc_shift('splattergun_manowar', 0.9, 0.4, 1.3, f'{V}/icon_0114.png', np.array(masks['icon_0114.png'], bool))
    # Battlesnake: game texture grey/camo, vanilla teal -> teal-highlight duotone
    r = Image.open(f'{R}/battlesnake-mg.png').convert('RGBA'); x = np.asarray(r).astype(float)
    rgb = x[..., :3] / 255; L = rgb @ [0.299, 0.587, 0.114]; t = np.clip(L / 0.55, 0, 1)[..., None] ** 0.8
    lo = np.array([0.06, 0.09, 0.12]); hi = np.array([0.45, 0.95, 1.0])
    out = np.clip(0.45 * rgb + 0.55 * (lo + (hi - lo) * t) * (0.6 + 0.8 * L[..., None]), 0, 1)
    Image.fromarray(np.dstack([out * 255, x[..., 3]]).astype(np.uint8), 'RGBA').save(f'{R}/battlesnake-mg.png')
