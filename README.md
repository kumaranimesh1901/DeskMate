<img src="website/public/img/og.jpg" alt="DeskMate: little characters, big personality" width="100%">

# DeskMate

**Six small animated characters that live on your desktop.** They walk along the taskbar or the Dock, fall when you drop them, work, eat, dance, sleep and talk a little. A seventh can be made from a photo, on your own computer.

[Website and download](https://deskmate-c9r.pages.dev) · [Documentation](docs/README.md) · [Architecture](docs/ARCHITECTURE.md) · [Release notes](release-notes)

| | |
|---|---|
| **macOS** | Apple Silicon, macOS 14 or later. Swift, SwiftUI, AppKit, SpriteKit, Vision. No third-party code |
| **Windows** (beta) | Windows 11, and Windows 10 from version 1809, x64 and ARM64. C#, .NET 10, Win32, WPF, SkiaSharp |
| **Website** | Static pages, built with plain Node and no dependencies, on Cloudflare Pages |
| **Delivery** | GitHub Actions tests, builds, checks and publishes both apps |

| Characters | Made from a photo | Sitting on a window |
|---|---|---|
| ![Control panel with the characters](docs/images/windows-characters.webp) | ![A character made from a photo, in the review step](docs/images/windows-create.webp) | ![A character sits on a message box](docs/images/windows-sitting.webp) |

## What is interesting inside

**Two native engines that cannot drift apart.** The character's mind and body exist in Swift and in C#. The Swift tests record ten minutes in each character's life, and the C# tests must reproduce them sample by sample. A change to one engine fails the build until the other has followed. [More](docs/ARCHITECTURE.md#how-the-engine-is-shared)

**Characters with a mind.** Each has its own personality, energy and memory of what it just did. A state machine connects every pose, so nobody jumps from sleeping to walking. [More](docs/ANIMATION_ASSET_GUIDE.md)

**A photo becomes 20 animations without an image model.** DeskMate reads colours and hair length on the computer and dresses a pre-rendered, fully animated body in them. Nothing flickers, nothing is uploaded and nothing costs money. Online AI services are optional, use the person's own key, and are asked for before each photo. [More](docs/CHARACTER_CREATION_GUIDE.md)

**Light enough to forget.** In GitHub's test machines the Windows app uses about 1 % of one processor core and less than 60 MB of private memory. The drawing stops when nobody can see it.

**Updates that trust nobody.** The Windows app installs an update only when it carries a valid ECDSA signature, is newer, and has exactly the signed size and SHA-256. [More](docs/API_DOCUMENTATION.md#looking-for-updates-windows)

**Private by design.** No account, no analytics, no server. The Mac app runs in Apple's sandbox. On both systems a check fails the build when the app gains the ability to watch the keyboard, record the screen or accept connections. [Security policy](SECURITY.md)

## How it fits together

```mermaid
flowchart LR
  shared["Shared artwork,<br/>characters, recordings"] --> mac["macOS app<br/>Swift"] & win["Windows app<br/>C#"]
  mac & win --> ci["GitHub Actions<br/>test, build, scan"] --> rel["GitHub Releases<br/>.dmg, .exe, checksums"] --> site["Website"]
```

| Folder | What it is |
|---|---|
| [`app/`](app/README.md) | The macOS app and the scripts that made the artwork with Blender |
| [`windows/`](docs/DEVELOPMENT_GUIDE.md) | The Windows app, its installer and tests |
| [`shared/`](shared/README.md) | Data that both apps use, and the recordings that keep them alike |
| [`website/`](website/README.md) | The public website |
| [`docs/`](docs/README.md) | Guides for users and developers |
| [`.github/workflows/`](.github/workflows) | Tests, security scans and releases |

## How it is tested

| What | Where |
|---|---|
| 64 tests of the Mac engine, and a first start of the built app | macOS on GitHub |
| 89 tests of the Windows engine, drawing, photos and updates | Windows Server 2022 and 2025, Windows 11 ARM |
| 32 tests that click, drag and open everything on a real desktop | The same, and a virtual PC with build 17763, the build of Windows 10 version 1809 |
| Install, use, update and remove | The same four |
| 67 tests of the website | Linux |
| CodeQL, Semgrep, Gitleaks, OSV-Scanner, Trivy | Every pull request and every week |

## Try it

[Download DeskMate](https://deskmate-c9r.pages.dev/download/), or build it: [Mac](app/README.md#build-and-run), [Windows](docs/DEVELOPMENT_GUIDE.md#windows-app).

## Known limits

- Neither app is signed with a paid certificate, so both systems warn the first time. The website explains what to do.
- The Windows version is a beta. It has been tested automatically on real Windows systems, but not yet by a person on their own PC.
- Intel Macs are not supported.

---

DeskMate was developed with [Claude Code](https://claude.com/claude-code). The characters are original designs. Copyright: all rights reserved. The font in `website/public/fonts` has its own [licence](website/public/fonts/OFL.txt).
