# Install DeskMate on Windows

**You need** 64-bit Windows 11, or Windows 10 version 1809 or later. To see your version, press <kbd>Windows</kbd>+<kbd>R</kbd>, type `winver` and press Enter.

1. Download DeskMate from [the website](https://deskmate-c9r.pages.dev/download/). Take `x64` for Intel and AMD processors, which is almost every PC, and `arm64` for ARM processors such as Snapdragon X. *Settings › System › About* says which one you have.
2. Double-click the file. Your browser may ask first whether to keep it.
3. Windows shows **Windows protected your PC**. Click **More info**, then **Run anyway**.
4. Follow the installer. It installs DeskMate only for you, in `%LOCALAPPDATA%\Programs\DeskMate`, and doesn't ask for an administrator password. .NET is included, nothing else is needed.

## Why does Windows warn?

SmartScreen warns about programs from publishers it doesn't know. DeskMate has no code signing certificate, because certificates cost money every year. The warning says nothing about whether the file is good or bad, so check that you got it from the website, and compare the checksum on the download page if you want to be sure:

```powershell
Get-FileHash ~\Downloads\DeskMate-<version>-x64.exe
```

If **Smart App Control** is on in Windows 11, it blocks unsigned apps and offers no exception. DeskMate can't be installed there at the moment. We don't recommend switching that protection off.

## Start with Windows

In DeskMate, *Settings › Launch at startup*. If it says that Windows has this switched off, click *Open Startup Apps* and allow DeskMate there.

## Updates

Once a day DeskMate asks GitHub for the newest version number and tells you when there is one. It is installed only when you click. You can switch the question off under *About and Updates*, or install a newer file from the website over the old version at any time.

## Remove

*Settings › Apps › Installed apps › DeskMate › Uninstall* (on Windows 10: *Apps & features*). You are asked whether your characters and settings should go too. API keys and the startup entry are always removed.
