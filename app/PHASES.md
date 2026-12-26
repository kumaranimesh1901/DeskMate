# Build report by phase

"Compiled" means on Linux with Swift 6.2. "Type-checked" means against stand-ins for Apple's frameworks. Version 2 builds and runs on one Apple Silicon Mac.

| Phase | Features | Main files | Status and tests | Known limits |
|---|---|---|---|---|
| 1. Window and character | Transparent borderless window, drag, sprite animation, clicks pass through beside the body | `DeskMate/App`, `DeskMate/Desktop`, `DeskMate/Animation` | Type-checked | Look and clicks need checking on a Mac |
| 2. Movement and behaviour | State machine, walking, jumping, sitting on windows, falling, several screens, personalities, speech | `DeskMateCore/Sources/DeskMateCore/{Animation,Movement,Behaviour,Companion}` | Compiled. Covered by the 45 automated tests, plus six simulated hours per character | Tuned in simulation, not on a real desktop |
| 3. Control panel and menus | Five sections, right-click menu, menu bar icon, settings | `DeskMate/Views`, `DeskMate/App/CharacterMenu.swift` | Type-checked | Layout never seen on screen |
| 4. Characters | Six original characters, 128 animation sheets | `Resources/Characters`, `Tools/CharacterStudio`, `BuiltInCast.swift` | Looked at sheets of all of them and played a selection in `Tools/DeskSim` | |
| 5. Photo characters | Photo reading, editing, wardrobe, preview, regenerate, save, rename, delete, optional AI services | `DeskMateCore/…/AI`, `DeskMate/Creation`, `Resources/Wardrobe` | Compositor run with 9 looks. Services tested with stand-in replies | No real photo and no real API call tried. Beards look heavy. The face itself is not copied |
| 6. Finish | Launch at startup, sounds, app icon, Xcode project, packaging | `DeskMate/Support`, `DeskMate.xcodeproj`, `Scripts` | Project file and scripts checked for syntax only | Without a paid Apple Developer account, people must allow the app once |

## Next steps

1. Open `DeskMate.xcodeproj` and press ⌘R. If the build stops, the error list says what to fix.
2. Check in this order: the character appears, dragging, right-click menu, sitting on a window and closing it, a second screen, creating a character from a photo.
3. Look at memory and CPU use in Activity Monitor while the character walks and while it sleeps.
4. For sharing: build the *Make Download* scheme.
