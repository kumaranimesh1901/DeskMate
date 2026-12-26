# Interfaces

DeskMate has no server and no public API of its own. This page describes what the apps exchange with others.

## Reading a photo with Claude (optional)

`POST https://api.anthropic.com/v1/messages` with the user's key. The request holds the photo as JPEG, at most 1024 pixels wide and high and without metadata, and asks for an answer that follows a JSON schema: colours, hairstyle, clothing type, glasses, beard. Anything else in the answer is refused.

Code: `ClaudeAppearanceService` in both apps.

## Painting a portrait (optional)

`POST <address>/images/edits` in the format of OpenAI's image API. The user chooses address and model. Only `https`, or a service on the same computer, is accepted. The returned picture is decoded and encoded again before it is stored.

Code: `PortraitService` in both apps.

For both: redirects are not followed, a key is only used for the server it was entered for, and the user is asked before each photo.

## Looking for updates (Windows)

`GET https://github.com/kumaranimesh1901/DeskMate/releases/latest/download/update.json`, and `update.json.sig` beside it.

```json
{
  "version": "1.1.0",
  "published": "2027-01-15",
  "minimumWindows": "10.0.17763",
  "notes": "Plain text",
  "windows": {
    "x64": { "name": "DeskMate-1.1.0-x64.exe", "size": 82000000, "sha256": "…" },
    "arm64": { "name": "DeskMate-1.1.0-arm64.exe", "size": 80000000, "sha256": "…" }
  }
}
```

The signature is ECDSA P-256 with SHA-256 over the exact bytes of the file, in DER form, as Base64. An installer is opened only when

1. the signature belongs to a key in `shared/update-key.pem`, which is built into the app,
2. the version is newer than the one that runs,
3. size and SHA-256 are exactly those in the signed file.

The address of the installer is put together by the app. A download can't change it.

## Looking for updates (Mac)

`GET https://api.github.com/repos/kumaranimesh1901/DeskMate/releases/latest`. The app compares the version number, shows the release notes as plain text and opens the download page of the website. It never downloads or starts anything: the sandbox doesn't allow it, and the address of the page is fixed in the app.

Code: `NewVersion` in `DeskMateCore`.

## Files on the computer

| | Mac (sandbox) | Windows |
|---|---|---|
| Settings | `Application Support/DeskMate/settings.json` | `%LOCALAPPDATA%\DeskMate\settings.json` |
| Characters | `…/DeskMate/Characters/<id>/` | `…\DeskMate\Characters\<id>\` |
| API keys | Keychain, `com.deskmate.app` | Credential Manager, `DeskMate/<server>` |

A character is a folder with `character.json` and one sprite sheet for each animation, in the format of the [animation guide](ANIMATION_ASSET_GUIDE.md).
