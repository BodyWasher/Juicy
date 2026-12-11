"""Builds the animators from Animators/template.html.

Usage: python3 Animators/tools/build_animators.py
Each entry in TOOLS becomes Animators/<file>: the template with its own TOOL object and sprites.
"""
import base64
import io
import json
import os

from PIL import Image, ImageChops, ImageDraw, ImageFont

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, '..', '..'))
PRIVATE = os.path.join(ROOT, 'Private')
SPRITES = os.path.join(PRIVATE, 'Sprites')
ANIM = os.path.join(ROOT, 'Animators')
FONT = '/usr/share/fonts/liberation/LiberationSans-Bold.ttf'

PROPS = [
    {"k": "x", "l": "Offset X", "d": 0, "step": 1, "u": "px"},
    {"k": "y", "l": "Offset Y", "d": 0, "step": 1, "u": "px"},
    {"k": "rot", "l": "Rotation", "d": 0, "step": 5, "u": "°"},
    {"k": "sx", "l": "Scale X", "d": 1, "step": 0.05},
    {"k": "sy", "l": "Scale Y", "d": 1, "step": 0.05},
    {"k": "alpha", "l": "Opacity", "d": 1, "step": 0.05, "min": 0, "max": 1},
    {"k": "flash", "l": "Flash", "d": 0, "step": 0.05, "min": 0, "max": 1},
]
FRAME = {"k": "frame", "l": "Frame", "d": 0, "step": 1, "int": True, "min": 0}


def png(name):
    return Image.open(os.path.join(SPRITES, name + '.png')).convert('RGBA')


def uri(im):
    b = io.BytesIO()
    im.save(b, 'PNG')
    return 'data:image/png;base64,' + base64.b64encode(b.getvalue()).decode()


def text_sprite(text, size, color, outline=2):
    font = ImageFont.truetype(FONT, size)
    l, t, r, b = font.getbbox(text)
    w, h = r - l + outline * 2 + 2, b - t + outline * 2 + 2
    im = Image.new('RGBA', (w, h))
    d = ImageDraw.Draw(im)
    d.text((outline + 1 - l, outline + 1 - t), text, font=font, fill=color, stroke_width=outline, stroke_fill=(20, 12, 8, 255))
    return im


def chest(col):
    sheet = png('Tiles_21')
    im = Image.new('RGBA', (32, 96))
    for f in range(3):
        for dx in range(2):
            for dy in range(2):
                im.paste(sheet.crop((col * 36 + dx * 18, f * 38 + dy * 18, col * 36 + dx * 18 + 16, f * 38 + dy * 18 + 16)), (dx * 16, f * 32 + dy * 16))
    return im


def slot(item):
    back = png('Inventory_Back')
    it = png(item)
    back.alpha_composite(it, ((52 - it.width) // 2, (52 - it.height) // 2))
    return back


def K(t, ease='linear', **v):
    k = {"t": t, "x": 0, "y": 0, "rot": 0, "sx": 1, "sy": 1, "alpha": 1, "flash": 0}
    k.update(v)
    k["ease"] = ease
    return k


def A(tool, name, length, sprite, pivot, keys, w, h, count=1, events=()):
    return {"format": "juicy-anim", "version": 1, "tool": tool, "name": name, "length": length, "loop": False, "sprite": sprite,
            "frame": {"w": w, "h": h, "count": count}, "pivot": pivot, "keys": keys, "events": list(events)}


SKIN = dict(skin=(255, 125, 90), eye=(105, 90, 75), hair=(215, 90, 55), shirt=(175, 165, 140), under=(160, 180, 215), pants=(255, 230, 175), shoes=(160, 105, 60), white=(255, 255, 255))


def tinted(im, color):
    return ImageChops.multiply(im, Image.new('RGBA', im.size, color + (255,)))


def cell(name, col, row, color):
    return tinted(png(name).crop((col * 40, row * 56, col * 40 + 40, row * 56 + 56)), SKIN[color])


def stack(parts):
    im = Image.new('RGBA', (40, 56))
    for p in parts:
        im.alpha_composite(p)
    return im


def rig():
    sleeve = lambda col, row: [cell('Player_0_7', col, row, 'skin'), cell('Player_0_8', col, row, 'under'), cell('Player_0_13', col, row, 'shirt')]
    body = stack(sleeve(2, 2) + [cell('Player_0_10', 0, 0, 'skin'), cell('Player_0_11', 0, 0, 'pants'), cell('Player_0_12', 0, 0, 'shoes'),
                                 cell('Player_0_3', 0, 0, 'skin'), cell('Player_0_4', 0, 0, 'under'), cell('Player_0_6', 0, 0, 'shirt'),
                                 cell('Player_0_0', 0, 0, 'skin'), cell('Player_0_1', 0, 0, 'white'), cell('Player_0_2', 0, 0, 'eye'), cell('Player_Hair_1', 0, 0, 'hair')])
    shoulder = stack([cell('Player_0_3', 0, 1, 'skin'), cell('Player_0_4', 0, 1, 'under'), cell('Player_0_6', 0, 1, 'shirt')])
    rows = [0, 1, 2, 3]
    return {"body": uri(body), "shoulder": uri(shoulder), "arms": [uri(stack(sleeve(7, r))) for r in rows]}


BOB = {7, 8, 9, 14, 15, 16}
WALK_ARM = {6: (3, 1), 7: (4, 1), 8: (4, 1), 9: (4, 1), 10: (4, 1), 11: (3, 1), 12: (3, 1), 13: (3, 1), 14: (5, 1), 15: (6, 1), 16: (6, 1), 17: (5, 1), 18: (3, 1), 19: (3, 1)}


def shifted(im, dy):
    out = Image.new('RGBA', im.size)
    out.alpha_composite(im, (0, dy) if dy >= 0 else (0, 0), (0, 0) if dy >= 0 else (0, -dy))
    return out


def sleeve(col, row):
    return stack([cell('Player_0_7', col, row, 'skin'), cell('Player_0_8', col, row, 'under'), cell('Player_0_13', col, row, 'shirt')])


def body_frame(f):
    bob = -2 if f in BOB else 0
    legs = stack([cell('Player_0_10', 0, f, 'skin'), cell('Player_0_11', 0, f, 'pants'), cell('Player_0_12', 0, f, 'shoes')])
    torso = shifted(stack([cell('Player_0_3', 0, 0, 'skin'), cell('Player_0_4', 0, 0, 'under'), cell('Player_0_6', 0, 0, 'shirt')]), bob)
    head = stack([cell('Player_0_0', 0, f, 'skin'), cell('Player_0_1', 0, f, 'white'), cell('Player_0_2', 0, f, 'eye')])
    hair = shifted(cell('Player_Hair_1', 0, 0, 'hair'), bob)
    return stack([legs, torso, head, hair])


def limbs(frames):
    shoulder = stack([cell('Player_0_3', 0, 1, 'skin'), cell('Player_0_4', 0, 1, 'under'), cell('Player_0_6', 0, 1, 'shirt')])
    return {"front": uri(sleeve(7, 0)), "back": uri(sleeve(8, 0)), "shoulder": uri(shoulder), "frontPivot": [15, 28], "frontShift": [1, 1], "backPivot": [26, 30],
            "bob": [-2 if f in BOB else 0 for f in frames]}


ARM_PROP = {"k": "arm", "l": "Arms", "d": 0, "step": 5, "u": "°"}


def strip(frames):
    frames = [body_frame(f) for f in frames]
    im = Image.new('RGBA', (40, 56 * len(frames)))
    for i, fr in enumerate(frames):
        im.paste(fr, (0, i * 56))
    return im


SWING_PROPS = [
    {"k": "rot", "l": "Weapon", "d": 0, "step": 5, "u": "°"},
    {"k": "arm", "l": "Arm", "d": 0, "step": 5, "u": "°"},
    {"k": "stretch", "l": "Arm bend", "d": 0, "step": 1, "int": True, "min": 0, "max": 3},
]


AIM_PROPS = [
    {"k": "x", "l": "Forward / back", "d": 0, "step": 1, "u": "px"},
    {"k": "y", "l": "Down / up", "d": 0, "step": 1, "u": "px"},
    {"k": "rot", "l": "Rotation", "d": 0, "step": 5, "u": "°"},
]


def G(t, ease, x=0, y=0, rot=0):
    return {"t": t, "x": x, "y": y, "rot": rot, "ease": ease}


def AM(tool, name, length, sprite, pivot, keys, events, muzzle=None):
    a = {"format": "juicy-anim", "version": 1, "tool": tool, "name": name, "length": length, "loop": False, "sprite": sprite,
         "frame": {"w": 0, "h": 0, "count": 1}, "pivot": pivot, "keys": keys, "events": events}
    if muzzle:
        a["muzzle"] = muzzle
    return a


def S(t, ease, arm, rot, stretch=0):
    return {"t": t, "arm": arm, "rot": rot, "stretch": stretch, "ease": ease}


def SW(name, length, keys, events, flip=False):
    return {"format": "juicy-anim", "version": 1, "tool": "swing", "name": name, "length": length, "loop": False, "sprite": "Item_4",
            "frame": {"w": 0, "h": 0, "count": 1}, "pivot": [4, 32], "keys": keys, "events": events, "flip": flip}


guide = png('NPC_22').crop((0, 0, 40, 56)).transpose(Image.FLIP_LEFT_RIGHT)

TOOLS = [
    dict(file='chest_animator.html', id='chest', title='Chest', name='chest', length=10, frames=True,
         hint='Two variants: open and close. The Frame property switches the lid frames (0 closed, 2 open).',
         variants=['Open', 'Close'],
         samples=[('Wooden', 'chest_wood', chest(0), 3), ('Golden', 'chest_gold', chest(1), 3)],
         preset=[A('chest', 'chest_open', 10, 'chest_wood', [16, 32], [K(0, 'linear', frame=0, sx=1.06, sy=0.9), K(2, 'linear', frame=1, sx=1, sy=1), K(4, 'outBack', frame=2, sx=0.95, sy=1.08), K(10, frame=2)], 32, 32, 3),
                 A('chest', 'chest_close', 11, 'chest_wood', [16, 32], [K(0, 'linear', frame=2), K(3, 'linear', frame=1), K(5, 'outBack', frame=0, sx=1.1, sy=0.85), K(11, frame=0)], 32, 32, 3)],
         scene={"tile": "solid", "cells": [[-1, 2], [0, 2], [1, 2], [2, 2]]}, repeat=40),
    dict(file='damage_number_animator.html', id='damage_number', title='Damage numbers', name='damage', length=14,
         hint='Two variants: normal damage and crit. The animation plays on top of the usual number rise in game.',
         variants=['Normal', 'Crit'],
         samples=[('Normal damage', 'dmg_normal', text_sprite('42', 16, (255, 160, 60, 255)), 1), ('Crit', 'dmg_crit', text_sprite('137', 20, (255, 90, 40, 255)), 1)],
         preset=[A('damage_number', 'damage_normal', 12, 'dmg_normal', None, [K(0, 'outBack', sx=0.4, sy=0.4), K(6, 'outQuad', sx=1.15, sy=1.15), K(12)], 0, 0),
                 A('damage_number', 'damage_crit', 18, 'dmg_crit', None, [K(0, 'outBack', sx=0.3, sy=0.3, rot=-10, flash=0.6), K(5, 'linear', sx=1.4, sy=1.4, rot=4), K(7, 'linear', sx=1.3, sy=1.3, x=1.5), K(9, 'linear', sx=1.3, sy=1.3, x=-1.5), K(11, 'outCubic', sx=1.3, sy=1.3), K(18, sx=1.2, sy=1.2)], 0, 0)],
         repeat=40),
    dict(file='slot_hover_animator.html', id='slot_hover', title='Slot hover', name='slot', length=8,
         hint='Two variants: the cursor entered the slot and left it. The last key of Enter is the pose the slot holds while the cursor is on it.',
         variants=['Enter', 'Leave'],
         samples=[('Slot with a pickaxe', 'slot_pick', slot('Item_1'), 1), ('Slot with a potion', 'slot_potion', slot('Item_28'), 1)],
         preset=[A('slot_hover', 'slot_enter', 8, 'slot_pick', [26, 26], [K(0, 'outBack'), K(8, sx=1.1, sy=1.1)], 52, 52),
                 A('slot_hover', 'slot_leave', 6, 'slot_pick', [26, 26], [K(0, 'outCubic', sx=1.1, sy=1.1), K(6)], 52, 52)],
         scene={"tile": "sprite", "size": 56, "cells": [[-1, 0], [1, 0]]}, repeat=30),
    dict(file='stack_count_animator.html', id='stack_count', title='Stack count', name='stack', length=8,
         hint='Only the number is animated. Two variants: the stack grew and the stack shrank.',
         variants=['Grew', 'Shrank'],
         samples=[('Number', 'stack_digits', text_sprite('15', 11, (255, 255, 255, 255), 1), 1)],
         preset=[A('stack_count', 'stack_up', 8, 'stack_digits', None, [K(0, 'outBack', sx=1.5, sy=1.5, flash=0.5), K(8)], 0, 0),
                 A('stack_count', 'stack_down', 8, 'stack_digits', None, [K(0, 'outBack', sx=0.75, sy=0.75, y=1), K(8)], 0, 0)],
         backdrop=('slot_potion_bd', slot('Item_28'), -16, -30), repeat=30),
    dict(file='heart_animator.html', id='heart', title='Hearts', name='heart', length=10,
         hint='Three variants: damage, big damage, healing. The game picks the variant by what happened.',
         variants=['Damage', 'Big damage', 'Heal'],
         samples=[('Heart', 'heart', png('Heart'), 1), ('Golden heart', 'heart_gold', png('Heart2'), 1)],
         preset=[A('heart', 'heart_hit', 8, 'heart', [11, 11], [K(0, 'linear', x=2, rot=-6, flash=0.3), K(2, 'linear', x=-2, rot=5), K(4, 'linear', x=1), K(6, 'outCubic'), K(8)], 22, 22),
                 A('heart', 'heart_hit_big', 14, 'heart', [11, 11], [K(0, 'linear', x=3, rot=-12, sx=1.25, sy=1.25, flash=0.6), K(2, 'linear', x=-3, rot=10, sx=1.15, sy=1.15), K(4, 'linear', x=2, rot=-6), K(6, 'linear', x=-1, rot=3), K(9, 'outCubic'), K(14)], 22, 22),
                 A('heart', 'heart_heal', 14, 'heart', [11, 11], [K(0, 'outElastic', sx=1.35, sy=1.35, flash=0.4), K(14)], 22, 22)],
         scene={"tile": "sprite", "size": 26, "cells": [[-2, 0], [-1, 0], [1, 0], [2, 0]]}, repeat=35),
    dict(file='potion_animator.html', id='potion_drink', title='Potion drinking', name='potion', length=24,
         hint='The bottle is animated; the player behind it shows where the hand and mouth are. The pivot is the bottom of the bottle. After the animation the mod drops the bottle and fades it out, so you don’t animate that. While the bubbles event runs, bubbles rise from the neck.', events=['bubbles'],
         variants=None,
         samples=[('Healing Potion', 'Item_28', png('Item_28'), 1)],
         preset=[A('potion_drink', 'potion_drink', 24, 'Item_28', [10, 26], [K(0, 'outBack', x=0, y=0, rot=0), K(6, 'linear', x=-6, y=-16, rot=-110), K(9, 'linear', x=-6, y=-17, rot=-120), K(12, 'linear', x=-6, y=-16, rot=-110), K(15, 'linear', x=-6, y=-17, rot=-120), K(18, 'inOutCubic', x=-6, y=-16, rot=-110), K(24)], 20, 26)],
         backdrop=('guide', guide, -30, -42)),
    dict(file='tree_chop_animator.html', id='tree_chop', title='Tree chop', name='chop', length=6,
         hint='Three variants, the game picks one at random for each axe hit. If the player stands on the right, the animation is mirrored.',
         variants=['Variant 1', 'Variant 2', 'Variant 3'],
         samples=[('Barrel', 'tree_trunk', png('Tiles_5').crop((0, 0, 132, 66)), 1)],
         tile_sheet={"anim": "fixed", "frame": [0, 0], "pitch": 22, "size": 20, "outline": True},
         preset=[A('tree_chop', 'chop_shudder', 6, 'tree_trunk', [10, 10], [K(0, 'outBack', sx=0.88, sy=0.95, rot=3), K(6)], 20, 20),
                 A('tree_chop', 'chop_knock', 8, 'tree_trunk', [10, 10], [K(0, 'outElastic', x=2, rot=5), K(8)], 20, 20),
                 A('tree_chop', 'chop_squeeze', 6, 'tree_trunk', [10, 20], [K(0, 'outBack', sx=0.85, sy=0.92), K(6)], 20, 20)],
         scene={"tile": "sprite", "size": 16, "cells": [[0, -2], [0, -1], [0, 1], [0, 2]]}, repeat=20, mirror=True),
    dict(file='swing_animator.html', id='swing', title='Weapon swing', name='swing', length=18,
         hint='A two-hit combo: the game alternates Downswing and Upswing, and the combo restarts after a pause. Drag with the mouse to turn the arm with the weapon (hold Alt for the arm only). The orange handle rotates the weapon in the hand. Arm bend: 0 is straight, 3 is bent. The pivot is where the hand holds the handle. The trail event is where the trail shows. Mirror blade in the Animation tab flips the sprite along the blade so an upswing leads with the sharp edge (katanas and so on). In game the length stretches to the weapon speed.',
         variants=['Downswing', 'Upswing'],
         samples=[('Iron Broadsword', 'Item_4', png('Item_4'), 1), ('Light’s Bane', 'Item_46', png('Item_46'), 1), ('Terra Blade', 'Item_757', png('Item_757'), 1), ('Wooden Sword', 'Item_24', png('Item_24'), 1)],
         preset=[SW('swing_down', 18, [S(0, 'outQuad', -190, -55), S(4, 'inCubic', -205, -75, 1), S(9, 'outCubic', -40, 95), S(18, 'linear', -30, 105)], [{"name": "trail", "t": 4, "len": 7}, {"name": "hit", "t": 8, "len": 2}]),
                 SW('swing_up', 18, [S(0, 'outQuad', -30, 105), S(4, 'inCubic', -15, 125, 1), S(9, 'outCubic', -190, -55), S(18, 'linear', -200, -65)], [{"name": "trail", "t": 4, "len": 7}, {"name": "hit", "t": 8, "len": 2}], flip=True)],
         props=SWING_PROPS, events=['hit', 'trail'], rig={}, cycle=True, flip_option=True),
    dict(file='ranged_animator.html', id='ranged', title='Ranged recoil', name='recoil', length=12,
         hint='Recoil when shooting. Each category has two variants and the game picks one at random per shot; the category comes from the ammo and fire rate. The weapon faces right as if the player aims forward; in game everything turns to follow the aim. First set the grip, how the weapon sits in the hands when not shooting (the Grip button on the canvas or the Animation tab); it is shared by both variants of the category. While Grip is on, the mouse moves the base and every key moves with it; turn Grip off (or click the timeline) to edit a key. Recoil keys are offsets from the grip: drag the weapon with the mouse (negative X is back, negative Y is up), the orange handle rotates (negative is muzzle up); at rest every key is zero. Aim in the Animation tab previews the pose at any angle. The hand reaches for the handle on its own, like in game. The pivot is the handle. The yellow diamond is the muzzle, you can drag it (each variant has its own). In game there is 1 tick of still grip with the flash before the recoil, then the recoil from the first key; In game mode shows the same. The flash event only turns on the muzzle flash for the variant (rocket launchers have none), shell ejects a casing (without it the casing flies out right on the shot; rocket launchers have no casings; the ejection force is random per shot; automatics and rifles use rifle casings). Shotguns: Shotgun, Tactical Shotgun, Boomstick, Onyx Blaster, Quad-Barrel Shotgun. Rifles: Musket, Sniper Rifle, Red Ryder (and long slow modded guns). Length is in real ticks, but if the weapon shoots faster, the animation is squeezed into the shot interval. In game mode alternates both variants of the current category.',
         variants=['Pistol 1', 'Pistol 2', 'Automatic 1', 'Automatic 2', 'Rocket Launcher 1', 'Rocket Launcher 2', 'Shotgun 1', 'Shotgun 2', 'Rifle 1', 'Rifle 2'],
         samples=[('Flintlock Pistol', 'Item_95', png('Item_95'), 1), ('Megashark', 'Item_533', png('Item_533'), 1), ('Rocket Launcher', 'Item_759', png('Item_759'), 1), ('Musket', 'Item_96', png('Item_96'), 1), ('Shotgun', 'Item_534', png('Item_534'), 1), ('Sniper Rifle', 'Item_1254', png('Item_1254'), 1), ('Pistol', 'Item_164', png('Item_164'), 1)],
         preset=json.load(open(os.path.join(ROOT, 'Assets', 'Animations', 'ranged.json')))['variants'],
         props=AIM_PROPS, events=['flash', 'shell'], rig={"mode": "aim", "grip": [6, -2], "tip": [1, 0.35], "baseRot": 0}, group=2, muzzle=True),
    dict(file='bow_animator.html', id='bow', title='Bow', name='bow', length=14,
         hint='Bow recoil when shooting. Two variants, the game picks one at random. The bow faces right as if the player aims forward; in game everything turns to follow the aim. First set the grip, how the bow sits in the hands (the Grip button on the canvas or the Animation tab). Recoil keys are offsets from the grip: drag the bow with the mouse, the orange handle rotates; at rest every key is zero. Aim in the Animation tab previews the pose at any angle. The hand reaches for the handle on its own. The pivot is where the hand holds the bow. Length is in real ticks, but if the bow shoots faster, the animation is squeezed into the shot interval.',
         variants=['Shot 1', 'Shot 2'],
         samples=[('Wooden Bow', 'Item_39', png('Item_39'), 1)],
         preset=json.load(open(os.path.join(ROOT, 'Assets', 'Animations', 'bow.json')))['variants'],
         props=AIM_PROPS, events=[], rig={"mode": "aim", "grip": [6, -2], "tip": [1, 0.5], "baseRot": 0}, group=2),
    dict(file='run_animator.html', id='run', title='Run', name='run', length=13,
         variants=None,
         hint='Body sway while running. The player runs like in vanilla: legs and arms change frames on their own, and the animation is one step of the cycle (13 leg frames; the last key must match the first so the loop is seamless). You set the offset, tilt and squash of the whole body and the arm swing: Arms is the front arm angle (negative is forward), the back arm always mirrors it. While Arms is 0 on every key, the vanilla running arms stay. The pivot is under the feet: rotation and scale go from it. Positive rotation leans forward (with the run). In game the cycle follows distance travelled, not time, like the legs: it speeds up when running fast, slows down when walking, and the effect fades out at slow speeds. It doesn’t play in the air, on a mount, on a hook or while sitting. In game mode shows running at normal speed (no boots), with the ground moving under the feet.',
         samples=[('Player', 'player_run', strip(range(7, 20)), 13)],
         preset=[json.load(open(os.path.join(ROOT, 'Assets', 'Animations', 'run.json')))],
         props=PROPS[:5] + [ARM_PROP], limbs=limbs(range(7, 20)), store='2', scene={"tile": "solid", "anchor": "pivot", "cells": [[c, 0] for c in range(-6, 7)]}, auto_frame=True, rate=0.49, scroll=6.15, loop_game=True),
    dict(file='idle_animator.html', id='idle', title='Idle breathing', name='idle', length=150,
         variants=None,
         hint='Subtle breathing while the player stands still. The animation loops, so the last key must match the first. Length is in real ticks (60 ticks = 1 second). You set the offset, tilt and squash of the whole body from the point under the feet, and Arms is the front arm angle (negative is forward); the back arm mirrors it. While Arms is 0 on every key, the arms stay vanilla. In game breathing fades in when the player stops and fades out when moving, jumping or using an item; the arms are left alone while holding an item with its own pose (torch and so on).',
         samples=[('Player', 'player_stand', strip([0]), 1)],
         preset=[json.load(open(os.path.join(ROOT, 'Assets', 'Animations', 'idle.json')))],
         props=PROPS[:5] + [ARM_PROP], limbs=limbs([0]), scene={"tile": "solid", "anchor": "pivot", "cells": [[c, 0] for c in range(-6, 7)]}, loop_game=True),
    dict(file='turn_animator.html', id='turn', title='Turn', name='turn', length=10,
         variants=None,
         hint='Squash on turning: plays once when the character turns the other way (including following the cursor with a weapon). The player faces right, this is the pose right after the turn. Offset, tilt and squash go from the point under the feet; the last key must be neutral (scale 1, everything else 0). It works while running too, adding to the run animation. In game mode turns the player back and forth.',
         samples=[('Player', 'player_stand', strip([0]), 1)],
         preset=[json.load(open(os.path.join(ROOT, 'Assets', 'Animations', 'turn.json')))],
         props=PROPS[:5], limbs=limbs([0]), scene={"tile": "solid", "anchor": "pivot", "cells": [[c, 0] for c in range(-6, 7)]}, repeat=40, alternate=True),
    dict(file='hold_animator.html', id='hold', title='Held item', name='hold', length=10,
         variants=['Sword', 'Dagger', 'Tool', 'Block', 'Staff', 'Spear', 'Potion and food', 'Other'],
         hint='How the player holds an item while not using it. Each kind has its own grip. Sword: swords and other swinging melee weapons. Dagger: thrusting shortswords (copper, gold, gladius and so on). Tool: pickaxes, axes, hammers, drills. Block: anything you place: blocks, walls, furniture. Staff: magic and summon staffs. Spear: spears and polearms. Potion and food: things you drink and eat. Other: everything else (materials, crystals, yoyos, whips and so on). Guns and bows use their own grip; torches and items with a vanilla pose are left alone. Arm is the front arm rotation (negative is forward), Arm bend is how bent it is, Weapon is the item rotation; the pivot is where the hand holds the item. In game the arm with the item also sways with running and breathing, and the item turns with it; In game mode shows that sway. A grip is a single pose, so one key at the start is enough.',
         samples=[('Iron Broadsword', 'Item_4', png('Item_4'), 1), ('Copper Shortsword', 'Item_3507', png('Item_3507'), 1), ('Iron Pickaxe', 'Item_1', png('Item_1'), 1), ('Dirt Block', 'Item_2', png('Item_2'), 1), ('Amethyst Staff', 'Item_739', png('Item_739'), 1),
                  ('Spear', 'Item_280', png('Item_280'), 1), ('Healing Potion', 'Item_28', png('Item_28'), 1), ('Life Crystal', 'Item_29', png('Item_29'), 1)],
         preset=json.load(open(os.path.join(ROOT, 'Assets', 'Animations', 'hold.json')))['variants'],
         props=SWING_PROPS, events=[], rig={}, arm_sway=20, stay_variant=True, loop_game=True, store='2'),
    dict(file='jump_animator.html', id='jump', title='Jump', name='jump', length=20,
         variants=['Takeoff', 'Flight', 'Landing'],
         hint='Squash and stretch while jumping, in three parts. Takeoff plays once when the player leaves the ground. Flight: the scale here is vertical speed, not time: the start is flying up fast, the middle is the top of the jump, the end is falling fast; the game picks the pose from the speed. Landing plays once on touching the ground, and its strength depends on the fall height (weaker from low heights). Offset, tilt and squash go from the point under the feet. Arms is the front arm angle, the back arm mirrors it; while Arms is 0 on every key the arms stay vanilla. Doesn’t play on a mount, a hook or a rope.',
         samples=[('Jumping player', 'player_jump', strip([5]), 1), ('Standing player', 'player_stand', strip([0]), 1)],
         preset=json.load(open(os.path.join(ROOT, 'Assets', 'Animations', 'jump.json')))['variants'],
         props=PROPS[:5] + [ARM_PROP], limbs=limbs([5]), scene={"tile": "solid", "anchor": "pivot", "cells": [[c, 0] for c in range(-6, 7)]}, repeat=40, stay_variant=True),
    dict(file='dash_animator.html', id='dash', title='Dash', name='dash', length=20,
         variants=['Start', 'Dash', 'Stop'],
         hint='Dashes: Tabi, Shield of Cthulhu, Solar armor and modded dashes (the mod detects a sudden burst of speed, so modded dashes are caught too). Three parts. Start plays once at the moment of the dash. Dash: the scale here is speed, not time: the start is the dash peak speed, the end is normal running; the game picks the pose from the current speed, so a long fast dash stays near the start longer. Stop plays once when the dash ends and speed drops to running. Strength of all three depends on the dash speed (Tabi is almost full), and Stop also on the distance. Positive rotation leans forward into the dash, positive Offset X is forward. The pivot is under the feet. Arms is the front arm angle, the back arm mirrors it; while it is 0 on every key the arms stay vanilla. trail adds vanilla afterimages (like the Shield of Cthulhu) while the event runs. Doesn’t play on a mount, a hook or a rope.',
         samples=[('Player', 'player_run', strip(range(7, 20)), 13)],
         preset=json.load(open(os.path.join(ROOT, 'Assets', 'Animations', 'dash.json')))['variants'],
         props=PROPS[:5] + [ARM_PROP], limbs=limbs(range(7, 20)), events=['trail'], scene={"tile": "solid", "anchor": "pivot", "cells": [[c, 0] for c in range(-6, 7)]}, auto_frame=True, rate=0.49, scroll=12, repeat=30, stay_variant=True),
    dict(file='pickaxe_animator.html', id='pickaxe', title='Pickaxe swing', name='mine', length=18,
         variants=['Hit 1', 'Hit 2'],
         hint='Swings of pickaxes, hammers and hamaxes (drills and chainsaws are left alone, they have their own animation). While digging the hits alternate: 1, 2, 1, 2… In game mode alternates too. Length stretches to the tool speed. Weapon is the tool rotation, Arm is the arm rotation (negative is forward), Arm bend is how bent it is. The pivot is where the hand holds the handle. trail is the trail, hit is the moment of impact.',
         samples=[('Iron Pickaxe', 'Item_1', png('Item_1'), 1), ('Iron Hammer', 'Item_7', png('Item_7'), 1)],
         preset=json.load(open(os.path.join(ROOT, 'Assets', 'Animations', 'pickaxe.json')))['variants'],
         props=SWING_PROPS, events=['hit', 'trail'], rig={}, cycle=True, flip_option=True),
    dict(file='raise_animator.html', id='raise', title='Raising items', name='raise', length=30,
         variants=['Summon', 'Raise'],
         hint='Items used by raising them overhead. Summon is for boss and event summons (eye, slime crown, worm food and so on). Raise is everything else used the same way: life and mana crystals, magic mirror and so on. Length stretches to the item’s use time. Weapon is the item rotation (0 is as in the sprite), Arm is the arm rotation (−180 is straight up), Arm bend is how bent it is. The pivot is where the hand holds the item. hit is a white flash on the item (brightest at the start, fading by the end of the event).',
         samples=[('Suspicious Looking Eye', 'Item_43', png('Item_43'), 1), ('Life Crystal', 'Item_29', png('Item_29'), 1), ('Magic Mirror', 'Item_50', png('Item_50'), 1)],
         preset=json.load(open(os.path.join(ROOT, 'Assets', 'Animations', 'raise.json')))['variants'],
         props=SWING_PROPS, events=['hit'], rig={}, stay_variant=True),
    dict(file='squash_animator.html', id='squash', title='Hit squash', name='squash', length=12,
         variants=['Hit', 'Strong hit'],
         hint='How an enemy squashes when hit. Hit is a normal hit, Strong hit is a crit or a hit for more than 20% of its health. Plays once per hit; strength depends on the damage (weak hits about half). The enemy faces right and the hit comes from the left: positive Offset X pushes it away, positive rotation tilts it with the hit; hits from the right are mirrored. The pivot is bottom center (the feet), rotation and squash go from it; the last key must be neutral. Worms are skipped, bosses squash half as much.',
         samples=[('Zombie', 'npc_zombie', png('NPC_3').crop((0, 0, png('NPC_3').width, png('NPC_3').height // 3)), 1), ('Slime', 'npc_slime', png('NPC_1').crop((0, 0, png('NPC_1').width, png('NPC_1').height // 2)), 1)],
         preset=json.load(open(os.path.join(ROOT, 'Assets', 'Animations', 'squash.json')))['variants'],
         props=PROPS[:5], scene={"tile": "solid", "anchor": "pivot", "cells": [[c, 0] for c in range(-4, 5)]}, repeat=30, stay_variant=True),
    dict(file='pickup_animator.html', id='pickup', title='Take and put items', name='pickup', length=10,
         variants=['Take', 'Put'],
         hint='Inventory item animation. Take plays on the item you just picked up with the cursor (left click on a slot). Put plays on the slot you dropped the item into. Scale goes from the slot center (in game X and Y are averaged into one scale), offset is in slot pixels. Rotation only works for Take (around the point the item hangs from on the cursor). The last key must be neutral (scale 1, offset 0, rotation 0).',
         samples=[('Slot with a crystal', 'slot_crystal', slot('Item_29'), 1), ('Slot with a sword', 'slot_sword', slot('Item_4'), 1)],
         preset=json.load(open(os.path.join(ROOT, 'Assets', 'Animations', 'pickup.json')))['variants'],
         props=[PROPS[0], PROPS[1], PROPS[2], PROPS[3], PROPS[4]], scene={"tile": "sprite", "size": 56, "cells": [[-1, 0], [1, 0]]}, repeat=30, stay_variant=True),
    dict(file='spear_animator.html', id='spear', title='Spear', name='spear', length=18,
         hint='Spear thrust. The spear faces right as if the player strikes forward; in game everything turns toward the strike. Drag the spear with the mouse forward/back and up/down, the orange handle rotates. The hand reaches for the shaft on its own. The pivot is where the hand holds the shaft. trail is the trail, hit is the flash. Length stretches to the weapon speed. The hitbox stays vanilla, the animation is visual only.',
         variants=None,
         samples=[('Spear', 'Projectile_49', png('Projectile_49'), 1), ('Trident', 'Projectile_47', png('Projectile_47'), 1), ('Dark Lance', 'Projectile_46', png('Projectile_46'), 1)],
         preset=[json.load(open(os.path.join(ROOT, 'Assets', 'Animations', 'spear.json')))],
         props=AIM_PROPS, events=['hit', 'trail'], rig={"mode": "aim", "grip": [6, -2], "tip": [0, 0], "baseRot": 135}),
]


def build():
    tmpl = open(os.path.join(ANIM, 'template.html')).read()
    ts, te = tmpl.index('const TOOL = {'), tmpl.index('const EASES')
    for spec in TOOLS:
        samples = []
        for name, sid, im, frames in spec['samples']:
            samples.append({"name": name, "id": sid, "frames": frames, "w": im.width, "h": im.height // max(1, frames), "src": uri(im)})
        first = spec['samples'][0][2]
        for a in spec['preset']:
            if a['pivot'] is None:
                a['pivot'] = [first.width / 2, first.height / 2]
            if a['frame']['w'] == 0:
                a['frame'] = {"w": first.width, "h": first.height, "count": 1}
        props = spec.get('props') or PROPS + ([FRAME] if spec.get('frames') else [])
        tool = {
            "id": spec['id'], "title": spec['title'], "defaultName": spec['name'], "hint": spec['hint'],
            "defaultLength": spec['length'], "variants": spec['variants'], "preset": spec['preset'],
            "scene": spec.get('scene'), "tileSheet": spec.get('tile_sheet'), "repeat": spec.get('repeat'),
            "mirrorRandom": spec.get('mirror', False), "eventNames": spec.get('events', ["sound", "dust"]), "props": props, "cycle": spec.get('cycle', False), "group": spec.get('group'), "flipOption": spec.get('flip_option', False),
            "trailAlpha": 0.3 if spec.get('flip_option') else 0.5, "noHitFlash": bool(spec.get('flip_option')),
            "autoFrame": spec.get('auto_frame', False), "rate": spec.get('rate', 1), "scroll": spec.get('scroll', 0), "loopGame": spec.get('loop_game', False), "limbs": spec.get('limbs'), "alternate": spec.get('alternate', False), "armSway": spec.get('arm_sway', 0), "store": spec.get('store'), "stayVariant": spec.get('stay_variant', False),
        }
        if spec.get('muzzle'):
            tool["muzzle"] = {"srcs": [uri(Image.open(os.path.join(ROOT, 'Assets', 'Textures', f'MuzzleFlash_{i}.png')).convert('RGBA')) for i in (1, 2, 3)]}
            tool["shell"] = {k: uri(Image.open(os.path.join(ROOT, 'Assets', 'Textures', f + '.png')).convert('RGBA')) for k, f in (('bullet', 'Shell'), ('shotgun', 'ShotgunShell'), ('rifle', 'RifleShell'))}
        if spec.get('rig') is not None:
            tool["rig"] = {**rig(), **spec['rig']}
        if spec.get('backdrop'):
            _, im, x, y = spec['backdrop']
            tool["backdrop"] = {"src": uri(im), "x": x, "y": y}
        block = 'const TOOL = ' + json.dumps(tool, ensure_ascii=False, indent='\t') + ';\nconst SAMPLES = ' + json.dumps(samples, ensure_ascii=False) + ';\n\n'
        out = tmpl[:ts] + block + tmpl[te:]
        out = out.replace('<title>Juicy! Animator</title>', '<title>Juicy! ' + spec['title'] + '</title>')
        path = os.path.join(ANIM, spec['file'])
        os.makedirs(os.path.dirname(path), exist_ok=True)
        open(path, 'w').write(out)
        print('ok', spec['file'], len(out))


def build_specs(tmpl, ts, te):
    folder = os.path.join(HERE, 'specs')
    for name in sorted(os.listdir(folder)):
        spec = json.load(open(os.path.join(folder, name)))
        tool = spec['tool']
        asset = os.path.join(ROOT, 'Assets', 'Animations', tool['id'] + '.json')
        if tool.get('preset') and os.path.exists(asset):
            data = json.load(open(asset))
            tool['preset'] = data.get('variants', [data])
        block = 'const TOOL = ' + json.dumps(tool, ensure_ascii=False, indent='\t') + ';\nconst SAMPLES = ' + json.dumps(spec['samples'], ensure_ascii=False) + ';\n\n'
        out = tmpl[:ts] + block + tmpl[te:]
        out = out.replace('<title>Juicy! Animator</title>', '<title>Juicy! ' + tool['title'] + '</title>')
        open(os.path.join(ANIM, spec['file']), 'w').write(out)
        print('ok', spec['file'], len(out))


if __name__ == '__main__':
    build()
    tmpl = open(os.path.join(ANIM, 'template.html')).read()
    build_specs(tmpl, tmpl.index('const TOOL = {'), tmpl.index('const EASES'))
