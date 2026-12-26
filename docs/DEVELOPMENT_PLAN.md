# Development plan: DeskMate for Windows

Goal: a native Windows app beside the Mac app, with the same characters, one website for both, and no change to what Mac users have.

| Phase | Result |
|---|---|
| 1. Inspect | What exists: Mac app, engine, artwork, website, release workflow |
| 2. Architecture | [ARCHITECTURE.md](ARCHITECTURE.md): two native apps, shared data, engines tied together by recordings |
| 3. Shared foundation | `shared/`, the engine in C#, tests against the Mac recordings |
| 4. Prototype | One animated character in a transparent window |
| 5. Compatibility | Real Windows machines, and a virtual one with version 1809 |
| 6. Characters and animations | All six, every animation |
| 7. Control panel | Gallery, creation, actions, behaviour, settings, about |
| 8. Photo characters | On the computer, optional services, consent |
| 9. Installer and updates | x64 and ARM64, signed update file |
| 10. Website | Both systems, terms, security, release notes |
| 11. Security | Audit, automatic checks, fixes |
| 12. Performance and tests | Processor, memory, long runs |
| 13. Launch readiness | Honest assessment, then the owner decides |

Nothing is merged or released without the owner's approval.
