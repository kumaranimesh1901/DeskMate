# DeskMate

Small animated characters that live on your Mac desktop. For Apple Silicon Macs with macOS 14 or later. Download it from **[deskmate-c9r.pages.dev](https://deskmate-c9r.pages.dev)**.

| Folder | What it is |
|---|---|
| [`app/`](app/README.md) | The native macOS app: Swift, SwiftUI, AppKit, SpriteKit |
| [`website/`](website/README.md) | The public website: static pages, built with Node and no dependencies |
| [`release-notes/`](release-notes) | One file per version |
| [`docs/RELEASING.md`](docs/RELEASING.md) | How to publish a version |

**AI services** are a third, separate part. The app works without them. People who want them enter their own API key in the app, which talks directly to the provider. There is no shared key and no server in between, so neither this repository nor the website contains or needs one. If DeskMate should ever pay for AI on behalf of its users, that needs a separate backend with accounts and spending limits.

Copyright: all rights reserved. The font in `website/public/fonts` has its own [licence](website/public/fonts/OFL.txt).
