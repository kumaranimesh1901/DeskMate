# Development guide

## Mac app

See [`app/README.md`](../app/README.md). In short: open `app/DeskMate.xcodeproj` with Xcode 16 or later, or run `swift test` in `app/DeskMateCore`.

## Windows app

You need the .NET 10 SDK. For the installer also Inno Setup 6.3 or newer.

```powershell
cd windows
dotnet run --project src/DeskMate.App            # start it
dotnet test tests/DeskMate.Core.Tests            # engine, creation, updates, drawing
dotnet test tests/DeskMate.Windows.Tests         # the real app on your desktop: hands off the mouse meanwhile
./build.ps1 -Arch x64                            # out\DeskMate-<version>-x64.exe
```

`installer/test.ps1` installs, uses, updates and removes DeskMate. It is meant for a throw-away computer.

On a Mac or on Linux the engine tests run as well, and the app can be compiled but not started.

| Project | Holds |
|---|---|
| `DeskMate.Core` | Everything that is not about Windows or drawing |
| `DeskMate.Rendering` | Reading images, drawing the character |
| `DeskMate.App` | Windows: `Desktop` (the character), `Panel` (the control panel), `Creation`, `Services` |

Packages are locked in `packages.lock.json`. After changing one, run `dotnet restore` and commit the lock files.

## Website

```sh
cd website && npm run dev      # http://localhost:8788
npm run build && npm test
```

## Rules

- The two engines behave alike. Change both, then record the [shared files](../shared/README.md) again.
- The Windows app has no hooks, no screen capture and no network port. A test fails when that changes.
- No new library without a good reason. Write it down in [ARCHITECTURE.md](ARCHITECTURE.md).

## Automatic checks

| Workflow | When | What |
|---|---|---|
| App | Changes in `app/` | Tests, build and first start on a Mac |
| Windows | Changes in `windows/` or `shared/` | All tests and the installer, on Windows Server 2022, Server 2025 and Windows 11 ARM |
| Windows 1809 | Changes in the Windows app or its installer | The same in a virtual Windows of build 17763 |
| Website | Changes in `website/` | Build and tests |
| Security | Every change, and weekly | CodeQL, secrets, dependencies |
| Release | Started by hand | See [RELEASING.md](RELEASING.md) |
