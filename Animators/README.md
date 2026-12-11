# Animators

Most animations in Juicy! are made by hand in these small browser tools instead of being written as code. Each page edits one effect and saves it as JSON. The mod loads those files from `Assets/Animations`.

You don't need anything installed. Just open a page in your browser.

## Quick start

1. Open an animator, for example `swing_animator.html`. It starts with the mod's current animation.
2. Press **Play** (or Space) to watch it. Turn on **In game** to see it at real size with the game's timing.
3. Change something: drag the sprite to move it, drag the corners to scale it, drag the orange dot to rotate it. Any change adds a key on the current tick.
4. Go to the **File** tab and press **Download .json** (or **Copy JSON**).
5. Put the file into `Assets/Animations/` under the same name (for example `swing.json`), replacing the old one.
6. Rebuild the mod in tModLoader (Workshop → Develop Mods → Build + Reload).

Your work is saved in the browser automatically, so you can close the page and come back later. **Reset to mod defaults** in the File tab brings back the mod's version.

## The basics

- **Timeline.** One tick is 1/60 of a second. Keys are the yellow marks; values are blended between them using each key's **Easing**.
- **Variants.** Some effects have several versions (for example two swing directions or three block hits). Switch between them with the dropdown at the top. The game picks between them on its own.
- **Events.** Named marks with a length, like `hit`, `trail` or `shell`. They tell the game when to flash, draw a trail or drop a casing.
- **Pivot.** The point everything rotates and scales around. Use **Pivot** mode to move it.
- **Hint.** Each animator explains what its effect does and its special rules at the top of the **File** tab. Read it before you start.

## Which file is which

| Animator | JSON |
|---|---|
| `swing_animator.html` | `swing.json` |
| `spear_animator.html` | `spear.json` |
| `pickaxe_animator.html` | `pickaxe.json` |
| `bow_animator.html` | `bow.json` |
| `ranged_animator.html` | `ranged.json` |
| `raise_animator.html` | `raise.json` |
| `hold_animator.html` | `hold.json` |
| `potion_animator.html` | `potion_drink.json` |
| `run_animator.html` | `run.json` |
| `idle_animator.html` | `idle.json` |
| `jump_animator.html` | `jump.json` |
| `turn_animator.html` | `turn.json` |
| `dash_animator.html` | `dash.json` |
| `squash_animator.html` | `squash.json` |
| `damage_number_animator.html` | `damage_number.json` |
| `heart_animator.html` | `heart.json` |
| `pickup_animator.html` | `pickup.json` |
| `slot_hover_animator.html` | `slot_hover.json` |
| `stack_count_animator.html` | `stack_count.json` |
| `chest_animator.html` | `chest.json` |
| `door_animator.html` | `door_open.json`, `door_close.json` |
| `block_hit_animator.html` | `block_hit.json` |
| `block_place_animator.html` | `block_place.json` (also used for furniture) |
| `cursor_item_animator.html` | `cursor_item.json` (spring settings, not keys) |

`tree_chop_animator.html` is a preview of the tree shake and has no file of its own.

## Rebuilding the pages

The pages are generated from `template.html` by the scripts in `tools/` (Python 3 with Pillow). They read the current JSON from `Assets/Animations`, so after changing the mod's animations you can regenerate them:

```
python3 Animators/tools/build_animators.py
python3 Animators/tools/build_cursor_animator.py
```

The scripts need vanilla sprites in `Private/Sprites`, which are not included in the repository. The generated pages already contain everything they need.
