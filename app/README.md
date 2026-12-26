# DeskMate

A small animated character that lives on your Mac desktop. It walks along the Dock, climbs onto windows, falls when you close them, works, eats, sleeps and talks a little. You can pick one of six characters or make one from a photo.

Native macOS app: Swift, SwiftUI, AppKit and SpriteKit. No third-party code.

> **Status.** DeskMate was written without a Mac. The core (behaviour, movement, animation, character generation) is compiled and tested on Linux. The Mac layer was type-checked against stand-ins for Apple's frameworks, and the app builds and runs on one Apple Silicon Mac. Most features have not been checked there one by one. [What was tested](#what-was-tested) has the details.

## Requirements

- macOS 14 or later on an Apple Silicon Mac
- Xcode 16 or later

Building needs nothing else. The tools that made the artwork need Python (see [Character assets](#character-assets)), but the finished artwork is included.

## Build and run

**With Xcode**

1. Open `DeskMate.xcodeproj`.
2. Choose the *DeskMate* scheme and *My Mac*.
3. Press ⌘R. The control panel opens and the character drops onto the desktop.

If Xcode asks about signing, choose your team under *Signing & Capabilities*, or keep *Sign to Run Locally*.

**From Terminal**

```sh
Scripts/build-app.sh --run      # builds dist/DeskMate.app and starts it
```

**Tests**

```sh
cd DeskMateCore && swift test   # or ⌘U in Xcode
```

DeskMate has no Dock icon while the control panel is closed. Use its menu bar icon, or right-click the character. To launch it at startup, first move the app to *Applications*, then turn on *Settings › Launch at startup*.

## Share it with others

1. In Xcode, choose the *Make Download* scheme at the top of the window and *My Mac*.
2. Press ⌘B. Finder shows `Download/DeskMate.dmg`. This is the file to upload.

From Terminal, `Scripts/package.sh` does the same. The app runs on Apple Silicon Macs with macOS 14 or later.

The app is not notarised, because that needs a paid Apple Developer account. Everyone who downloads it has to allow it once in *System Settings › Privacy & Security › Open Anyway*. The disk image contains these steps as a text file. With an account, set `SIGN_IDENTITY` and `NOTARY_PROFILE` as described in `Scripts/package.sh`, and the app opens normally.

Raise `CFBundleShortVersionString` and `CFBundleVersion` in `Config/Info.plist` for each version you share.

## Using DeskMate

| Do this | To |
|---|---|
| Click the character | Get a reaction |
| Drag it | Move it. Let go high up and it falls |
| Right-click it | Open the menu |
| Point at a character in the gallery | See its favourite activity |

The control panel has five sections: *Characters*, *Create Your Own*, *Actions*, *Behaviour* and *Settings*.

Characters: **Kai** (gamer in a hoodie), **Mika** (cheerful), **Ren** (calm reader), **Luna** (tiny idol), **Bolt** (dog), **Nyx** (robot). They are original designs.

## Make a character from a photo

1. **Read.** DeskMate finds skin, hair and clothing colours, hair length and a possible beard. This happens on your Mac with Apple's Vision framework.
2. **Adjust.** You correct anything it got wrong: hairstyle, clothes, colours, glasses, beard. The preview follows.
3. **Generate.** DeskMate dresses its own animated body in that look and builds 20 complete animations.
4. **Review.** Play the animations, then save, change the look or regenerate.

The result is a cartoon with the person's colours, hairstyle and type of clothes. It does not copy the face. One photo cannot show a person walking or sleeping, so DeskMate does not ask an image model to invent those frames.

### Optional AI services

Both are off by default. When one is on, DeskMate asks before it sends your photo to that service.

| Service | What it adds | Set up in *Settings › Character creation* |
|---|---|---|
| Claude | Recognises hairstyle, clothing type and glasses, which the on-device reading can only guess | A Claude API key. Model: `claude-opus-5-6`, which needs 30-day data retention on the account. You can enter another model |
| Image model | A painted portrait next to the character. It is a picture only, not an animation | An OpenAI API key. Address and model can be changed for a compatible service |

Keys are stored in your Keychain, never in files or source code. If a service fails, DeskMate says so. For Claude, it continues with the on-device reading. For the portrait, it makes the character without one.

To add another service, write a type like `PortraitService` on top of the `HTTPTransport` protocol.

## Architecture

```
DeskMate/              Mac layer
  App/                 start, menus, shared state (AppModel)
  Desktop/             transparent window, mouse, screens and window edges, frame loop
  Animation/           SpriteKit scene, speech bubble, sprite sheet cache
  Creation/            photo reading with Vision, creation steps
  Views/               SwiftUI control panel
  Support/             image files, Keychain, login item, sound
DeskMateCore/          Swift package without AppKit, with tests
  Models/              characters, personalities, settings, appearance
  Animation/           state machine and transitions
  Movement/            walking, jumping, falling, screens, window ledges
  Behaviour/           what to do next, energy, speech
  Companion/           joins the above: input in, one frame out
  AI/                  photo analysis, sprite compositor, Claude and image services
  Storage/             saved characters and settings
Resources/             sprite sheets, wardrobe layers, sounds
Tools/                 Blender pipeline, asset packer, simulator, project generator
Scripts/               build and packaging without Xcode
```

Each frame, `DesktopController` passes the time, the cursor and the desktop to `Companion.tick`. It gets back a sprite frame, a position and perhaps a line of speech.

**Transitions.** `AnimationController` keeps a queue of steps. Standing to sleeping becomes *sit down, lie down, sleep*, and waking plays them backwards.

**Performance.** The window is only as large as the character. The scene runs at 60 frames per second while something moves across the screen, 24 while the character stays in place and 10 while it sleeps. It stops when the character is hidden or the display is off. At most five sprite sheets stay in memory. The window list is read every 4 seconds, and 4 times a second while the character uses a window.

**Permissions.** DeskMate needs none. It reads the position of windows, not their titles or contents.

**Security.** The app runs in the App Sandbox with three abilities: its own files, reading a file the person picks, and outgoing connections (`Config/DeskMate.entitlements`). `Scripts/security-check.sh` runs before every disk image is made and fails if that changes. `Scripts/sandbox-test.sh` tries to break out. API requests don't follow redirects, and a key is only sent to the address it was entered for.

**Your files.** Settings and custom characters are in `~/Library/Containers/com.deskmate.app/Data/Library/Application Support/DeskMate`. macOS moves them there from `~/Library/Application Support/DeskMate`, where version 1.0.0 kept them (`Config/container-migration.plist`).

After adding or removing Swift files, add them in Xcode, or run `gem install xcodeproj && ruby Tools/make_xcodeproj.rb`.

## Character assets

A character is a folder in `Resources/Characters` with one sprite sheet per animation (`walk.webp`) and one `clips.json`:

```json
"walk": { "name": "walk", "fps": 20, "loop": true, "width": 150, "height": 240,
          "columns": 8, "frames": 16, "anchorX": 75, "anchorY": 4 }
```

- Transparent background, 2 pixels per point, facing right. DeskMate mirrors it for left.
- All frames of a sheet have the same size and are ordered left to right, top to bottom.
- The anchor is the point between the feet. `anchorX` counts from the left and `anchorY` from the bottom of the frame.
- Required: `idle look turn walk run sit_down sit perch lie_down sleep dance work eat jump wave interact dragged fall land annoyed`
- Optional: `game read sing play float`. A character without one of these never chooses it.

Then describe the character in `BuiltInCast.swift`: name, personality, lines, walking speed.

To change the artwork:

```sh
pip install bpy pillow numpy                            # Blender as a Python module, Python 3.13
cd Tools/CharacterStudio && python3 render.py kai       # or: render.py wardrobe:hair-long
cd ../.. && python3 Tools/pack_assets.py
```

`render.py` skips animations that are already in `Tools/CharacterStudio/Build`. Delete their `.json` files there to render them again.

## What was tested

| Part | Checked | Not checked |
|---|---|---|
| Core package | Automated tests run on Linux and, in GitHub Actions, on macOS | |
| Behaviour | Six simulated hours per character on two screens, with windows opening, closing and moving: no missing frames, never off screen | Feel on a real desktop |
| Artwork | Looked at sheets of all built-in animations. `Tools/DeskSim` plays them on a drawn desktop | In SpriteKit |
| Photo characters | Compositor run with the real wardrobe on Linux. Photo reading tested with drawn test images | Vision, HEIC writing, real photos |
| AI services | Requests, errors and fallbacks tested with recorded-style replies | Real calls, because no keys were available |
| Mac layer | Every file type-checked against hand-written stand-ins for Apple's frameworks | Running, look, memory and CPU use |
| Xcode project and scripts | Version 2 built and ran on one Mac. `package.sh`: logic run on Linux with stand-ins for Apple's tools | `Make Download` on a Mac, notarising |

## Known limitations

- The reference video shows a character sitting on Stage Manager thumbnails. DeskMate sits on ordinary windows. macOS may not list thumbnails as windows, so those may not work.
- With *Always on top* on, the character is above ordinary windows and also appears on every Space.
- On-device photo reading guesses the clothing type and does not detect glasses. Correct them in step 2, or use Claude.
- Photo characters do not have the optional animations.

## Troubleshooting

| Problem | Try |
|---|---|
| "The character files are missing" | In Xcode, *Characters*, *Wardrobe* and *Sounds* must be blue folders in the *Resources* group and listed under *Build Phases › Copy Bundle Resources* |
| Xcode cannot find `DeskMateCore` | *File › Packages › Reset Package Caches*. Keep `DeskMateCore` next to the project |
| No character on screen | Check the menu bar icon for *Show Character* |
| It does not sit on windows | Turn on *Behaviour › Sit on windows*. A window needs an uncovered top edge and about 130 points of space above it |
| Launch at startup does not stick | Move the app to *Applications* and allow it in *System Settings › General › Login Items* |
| "No face was found" | Use a brighter photo that shows the face from the front |
| Claude or portrait errors | Check the key, model name and account balance. The message says what the service answered |
| macOS refuses to open a shared copy | The app is not notarised. Allow it in *Privacy & Security*. See [Share it with others](#share-it-with-others) |
