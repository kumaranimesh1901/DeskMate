# Shared by the Mac and the Windows app

| File | What it is |
|---|---|
| `cast.json` | The six characters: names, personalities, lines, speeds. The Windows app reads it. The Mac app has the same data in `BuiltInCast.swift`, and `ParityTests.swift` fails when the two differ. |
| `parity/*.json` | Ten minutes in each character's life, recorded with the Mac engine. Both engines must reproduce them exactly. |
| `update-key.pem` | The public key that signs updates. Without one, the apps only point to the website. See `docs/RELEASING.md`. |

Artwork and sounds are shared too. They live in `app/Resources`.

After changing a character or the engine on purpose, write the files again, then run the Windows tests:

```sh
cd app/DeskMateCore && DESKMATE_WRITE_SHARED=1 swift test --filter ParityTests
cd ../../windows && dotnet test tests/DeskMate.Core.Tests
```
