# Sidekick

Sidekick opens your helper apps alongside the apps that need them, and closes them again when you're done.

Pick a **sidekick** (a VPN, a chat app, a game overlay, anything) and the **trigger apps** that should bring it up. When the first trigger app starts, Sidekick opens the sidekick. When the last one exits, it closes the sidekick. Each sidekick has its own triggers and settings, and runs on its own schedule.

Example: open Tailscale whenever you launch certain games, and close it after you quit the last one.

## Features

- Any number of sidekicks, each with any number of trigger apps
- Live status: see which sidekicks are open and which trigger apps are running
- Close delay, so quickly restarting an app doesn't bounce the sidekick
- Per-sidekick options:
  - turn it on or off
  - only open it, never close it
  - leave it open if you had already started it yourself
- Pick apps from what's running now, or browse for an `.exe`
- Runs from the system tray, with an optional start with Windows
- Pause everything with one toggle
- Dark interface

## Download

Get `Sidekick.exe` from the [latest release](../../releases/latest). It needs the [.NET 8 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/8.0) (Windows x64).

## How closing works

Sidekick first asks the sidekick app to close normally. If it's still running after 4 seconds, Sidekick force-closes it. Avoid using an app with unsaved work (like a text editor) as a sidekick with closing turned on.

## Notes

- Apps are matched by their process name. If you pick a launcher that starts a differently named program, Sidekick can open it but can't close it. Pick the real app's `.exe` instead.
- Some Microsoft Store apps can't be started from their own `.exe`.
- Settings are stored in `%APPDATA%\Sidekick\config.json`.

## Building

Requires the .NET 8 SDK.

```bash
dotnet publish -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -o publish
```
