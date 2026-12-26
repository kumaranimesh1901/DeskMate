# Animations and artwork

Both apps and the website use the same files in `app/Resources`.

| Folder | Content |
|---|---|
| `Characters/<id>/` | The six characters: `clips.json` and one `.webp` for each animation |
| `Wardrobe/<part>/` | Body, hair, clothes, glasses and beard for photo characters, in the same format |
| `Sounds/` | Five short `.wav` files |

## Sprite sheets

Each `.webp` holds the frames of one animation, row by row, with transparent background. `clips.json` describes them:

```json
"idle": { "name": "idle", "fps": 12, "loop": true, "frames": 30, "columns": 8, "width": 154, "height": 245, "anchorX": 77, "anchorY": 4 }
```

`width` and `height` are the size of one frame in pixels, two for each unit on the screen. The anchor is the point between the feet, measured from the left and from the bottom of the frame. Because every frame hangs on its anchor, animations of different sizes fit together without a jump.

Characters face right. The apps mirror them.

## The animations

Every character has these: `idle` `look` `walk` `run` `turn` `sit_down` `sit` `lie_down` `sleep` `dance` `wave` `jump` `eat` `work` `interact` `annoyed` `dragged` `fall` `land` `perch`. Some have extras: `game`, `read`, `sing`, `play`, `float`.

Three connect postures: `turn`, `sit_down` and `lie_down`. Played backwards, they are standing up and waking up. The state machine always goes through them, so nobody jumps from sleeping to walking. It is in `AnimationController.swift` and `AnimationController.cs`.

## Wardrobe

A photo character is put together from layers. Parts that take a colour have a second file, `<clip>.mask.webp`: red, green and blue say where the first, second and third colour go. Long hair has a third file, `<clip>.back.webp`, which is drawn behind the body.

## Make or change artwork

The artwork is modelled and rendered by the Python scripts in `app/Tools/CharacterStudio`, with Blender's `bpy` module. `app/Tools/pack_assets.py` packs the frames into sheets. See [`app/README.md`](../app/README.md#character-assets).

To add an animation: render it for every character that should have it, add it to `clips.json`, add the state to `AnimationState` and the activity to `Activity` in **both** engines, and list it in the menus. Then record the shared files again as described in [`shared/README.md`](../shared/README.md). The tests fail until both engines agree.
