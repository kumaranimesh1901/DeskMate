# Architecture

DeskMate is two native apps that share artwork and data, and one website.

```mermaid
flowchart TB
  subgraph shared["Shared by both apps"]
    art["app/Resources<br/>sprites, wardrobe, sounds"]
    cast["shared/cast.json<br/>the six characters"]
    parity["shared/parity<br/>10-minute recordings"]
  end
  subgraph mac["macOS app (Swift)"]
    mcore["DeskMateCore<br/>engine, storage, photo pipeline"] --> mapp["DeskMate<br/>AppKit, SpriteKit, SwiftUI, Vision"]
  end
  subgraph win["Windows app (C#, .NET 10)"]
    wcore["DeskMate.Core<br/>engine, storage, photo pipeline, updates"] --> wdraw["DeskMate.Rendering<br/>SkiaSharp"] --> wapp["DeskMate.App<br/>Win32 character, WPF panel"]
  end
  art --> mapp & wdraw
  cast --> wcore
  mcore -- "writes and checks" --> cast & parity
  parity -- "tests compare every step" --> wcore
  subgraph gh["GitHub, free for public repositories"]
    ci["Actions: build and test"] --> rel["Releases: .dmg, .exe, checksums"]
  end
  mapp & wapp --> ci
  rel --> site["website on Cloudflare Pages"]
  mapp & wapp -. "only with the user's own key and consent" .-> ai["AI provider"]
```

There is no server of our own, no account and no database. Characters, settings and photos stay on the computer.

## How the engine is shared

The Mac engine is Swift. Windows needs its own, because Swift would bring a large runtime along and cannot use Windows' user interface comfortably. Two engines can drift apart, so they are tied together:

1. The Swift tests write the cast and, for each character, a recording of ten simulated minutes: position, animation, frame, speech bubble.
2. The C# tests play the same ten minutes and compare every sample.

A change to one engine makes a test fail until the other has followed. See [`shared/README.md`](../shared/README.md).

## Inside the Windows app

```mermaid
flowchart LR
  clock["FrameClock<br/>own thread, 60, 24 or 10 a second"] --> ctl["DesktopController"]
  screens["ScreenManager<br/>screens, scaling, window edges"] --> ctl
  ctl --> companion["Companion<br/>behaviour, movement, animation"] --> scene["CharacterScene<br/>draws with SkiaSharp"] --> window["CharacterWindow<br/>layered Win32 window"]
  window -- "click, drag, menu" --> ctl
  model["AppModel<br/>characters, settings"] <--> ctl
  model <--> panel["Control panel (WPF)<br/>exists only while it is open"]
```

## Decisions

| Decision | Why | What was rejected |
|---|---|---|
| **.NET 10** | Long-term support until November 2028 | .NET Framework: no ARM64 on Windows 10, no new features |
| **Win32 layered window for the character** | The only kind of window that is transparent per pixel *and* lets clicks through on every version since 1809. Without per-frame work it costs nothing. | WPF `AllowsTransparency`: draws the whole window on the processor. WinUI 3: no supported way to let clicks through where the picture is empty. |
| **WPF for the control panel, instead of WinUI 3** | Part of .NET, runs the same on version 1809 and Windows 11, and can be compiled and checked anywhere. WinUI 3 needs the separate Windows App SDK, with more to install and to keep safe, and would not add anything here that people can see. | WinUI 3, WebView2 |
| **SkiaSharp** | Windows 10 cannot read WebP without an extra download. Skia reads it and draws smoothly. It is the app's only third-party library. | Converting the artwork to PNG: a much larger download |
| **.NET is part of the installer** | Nobody has to install anything first | A small installer that asks for a .NET download |
| **Installer for one user (Inno Setup)** | Never asks for administrator rights, and an update cannot change other users' files | MSIX: needs a paid certificate before anybody can install it |
| **Face detection by Windows** | On the computer, in every Windows 10 and 11 except the N editions, where DeskMate says that it had to guess | A bundled model: tens of megabytes |
| **One character at a time** | The same as on the Mac | |

## Coordinates

Windows counts pixels downwards, the engine counts units upwards. A unit is one pixel at 100 % scaling, so a character looks equally large on every screen. When it walks to a screen with another scaling, the engine's coordinates are rescaled in one step.

## What the app may do

It reads where windows are, never their titles or contents. It has no keyboard or mouse hooks, takes no pictures of the screen, runs no commands and listens on no network port. It goes online in three cases only: the daily version check, which can be switched off, a download the user asked for, and the optional AI services with the user's own key, after asking for each photo.
