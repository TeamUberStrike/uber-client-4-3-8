# Weapon icons: vanilla pose, real models

How we made the new weapon icons (uber-roblox, 12-23). Every icon keeps the pose, twist and lens of the vanilla
4.7.1 shop icon, but is rendered fresh from the real weapon prefab at 512 px and put on the gear-icon backdrop.

The camera is not set by hand. For each weapon, Unity renders the model from a grid of angles. The script then keeps
the angle whose outline overlaps the vanilla icon outline best (IoU). That's how the icons end up matching vanilla.

## What's here
| path | what |
|---|---|
| `unity/IconRender.cs` | editor script: renders prefabs to transparent PNGs from a JSON spec |
| `unity/IconDump.cs` | lists renderers/materials/shaders of prefabs (debug FX parts) |
| `make_masks.py` | vanilla icon PNGs -> outline masks (only for NEW icons; `data/masks.json` has the 4.7.1 set) |
| `score.py` | grid renders vs masks, with 2D roll -> `pick.json` (one cam per weapon) |
| `group.py` | skins sharing one mesh get one pooled cam, so all skins of a gun match |
| `final_spec.py` | `pick.json` -> 512 px final specs, one per lens |
| `apply_roll.py` | final renders + picked roll -> `rolled/` (the source of truth) |
| `manual_fixes.py` | the by-eye fixes we needed (see below) |
| `pack.py` | `rolled/` -> backdrop masters (512), cells, atlas sheets, json map, review sheet |
| `compare.py` | vanilla icon next to the new render, for review |
| `data/plan.json` | weapon folder -> {items, vanilla icon file, tier} |
| `data/uicon_items.json` | weapon folder -> prefab path |
| `data/pick.json` | the cams we shipped: `pick.name = [iou, lens tag, yaw, pitch, roll]`, + `groups` |
| `specs/` | example grid specs (gun f50, melee ortho) and final specs (incl. a glow one) |
| `rolled/` | the 143 finished transparent renders (512 px class); re-pack these for any new backdrop |

Needs Unity 2022.3.62f3 (same as this repo) and Python 3 with numpy + Pillow.

## Fast path: new backdrop / new size only
The renders are done. Re-pack them:
```
python -I pack.py rolled data/plan.json out --cell 128 --sheet 1024
```
`out/master/*.png` = 512 px icons on the backdrop, `out/weapon_icons_N.png` + `weapon_icons.json` = atlas
(item -> [sheet, x, y, w, h]), `out/review.jpg` = all icons on one sheet. Change the look in `tile()` / `compose()`.

## Full path: new weapon or new pose
1. Copy `unity/*.cs` into `Assets/Editor/Art/` of a Unity 2022 project that has the weapon prefabs. Don't commit them
   there. Our prefab paths in `data/uicon_items.json` are from the 4.7.1 migration project
   (`Assets/Resources/items/weapons/<folder>/...`); point them at your project's prefabs.
2. Add the weapon to `data/plan.json` (item names + its vanilla icon file) and build its mask:
   `python -I make_masks.py <vanilla_icon_dir> data/plan.json data/masks_new.json`
3. Grid renders (96 px, fast). Guns: `specs/grid_f50.json` style (yaw 120-170, pitch 0-35, f35/f50/f65).
   Melee: `specs/grid_melee_ortho.json` (full 360 yaw). One output dir per spec:
   ```
   Unity.exe -batchmode -quit -projectPath <project> -executeMethod IconRender.Run -iconSpec specs/grid_f50.json -iconOut grid/f50 -logFile f50.log
   ```
   Files come out as `<name>__<camIndex>.png`.
4. Pick the cams: `python -I score.py data/plan.json data/masks.json pick.json specs/grid_f50.json=grid/f50 [more spec=dir]`
   then `python -I group.py pick.json specs/grid_f50.json grid/f50`.
   The output lists the lowest scores first. Check those by eye: IoU under ~0.8 usually means a wrong pose.
5. Final renders at 512: `python -I final_spec.py pick.json data/uicon_items.json final_specs [glow,names]`, run
   IconRender once per spec into `final/`, then `python -I apply_roll.py pick.json final rolled`.
6. Review against vanilla: `python -I compare.py data/plan.json <vanilla_icon_dir> rolled a,b,c review.jpg`.
7. `pack.py` as above.

Spec format: `{"res":512,"persp":true,"fov":35,"yaws":[..],"pitches":[..],"items":[{"name","prefab","cam":[yaw,pitch,0],"glow":false}]}`.
With `cam` set, only that cam renders, and the file is `<name>.png`.

## Traps we hit
- Never pass `-nographics`: it renders flat grey. Batchmode with a GPU is fine.
- Alpha comes from a black + a white background render. Additive glow vanishes that way, so set `"glow": true`
  (3rd pass with additive renderers on). Without glow, the FX filter also drops anything named "muzzle". Weapons
  whose real model part is called muzzle (Ultima Cannon coils) need glow.
- Some prefabs lie on their side (Beretta): the grid misses them, so search a wider cam range (we used persp 35,
  yaw 90, pitch -80, roll 14).
- Some 2022 prefabs have an empty body mesh (Tec-9). We used a frame from the wiki spin renders instead.
- Thin melee outlines give weak IoU (Sickle): pick by eye (ortho, yaw 240, roll 75).
- Game textures can differ from the vanilla icon colours (Battlesnake grey vs teal, Gun o' War). `manual_fixes.py`
  has the grade we used. Shift colours in YCbCr, not PIL "LAB" (its a/b are signed bytes, so shifts wrap to red).
- Python on Windows writes CRLF; strip `\r` before reading lists in bash.
