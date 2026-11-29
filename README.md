# Dynamic Bar

Dynamic Bar is a .NET 10 WPF app for Windows 11 x64. Its compact pill sits beneath the webcam on the selected display.

## Launch the release

Extract the Windows x64 ZIP, open the DynamicBar folder and double-click `DynamicBar.exe`. Keep the extracted files together. The package includes the .NET and Windows Desktop runtimes.

Click the pill to open the tools. Click outside, press **Escape** while the bar has focus, or use the upper-right chevron to collapse it. The teleprompter stays open when focus moves to another window, including a borderless full-screen window. The chevron and Escape dismiss it explicitly.

**Ctrl+Alt+Space** toggles visibility. Right-click the tray icon for show/hide, settings and exit. Settings lets you choose the monitor, enter a new shortcut and optionally enable launch at sign-in. Registration conflicts appear beneath the shortcut field. The primary monitor is the initial display.

## Using the tools

- **Timer** accepts seconds, mm:ss or hh:mm:ss. You can also choose a preset. Start, pause, resume and reset the countdown and stopwatch independently. A completed countdown rings until dismissed. Click the compact alert to reach Dismiss.
- **Music** follows Windows media sessions. The source menu appears for multiple players. Button availability follows the selected player's current capabilities.
- **Calc** accepts typed expressions, parentheses and decimal points. Press Enter or equals to evaluate. Copy result places the value on the clipboard.
- **Weather** searches for cities by name. Choose the matching region and country. The bar shows Celsius, today's high and low, and the last update time. It keeps the latest successful reading through connection failures and refreshes every 15 minutes while running. Weather and geocoding data come from [Open-Meteo](https://open-meteo.com/).
- **Prompt** opens the script editor directly beneath the camera. Paste text, set speed and type size, then start scrolling. Use the wheel, scrollbar or keyboard in the reading area to adjust position. Restart returns to the beginning. Edit script returns to the editor.

Preferences, the script, countdown and weather cache are JSON files in `%LocalAppData%\DynamicBar\`. A running countdown saves its UTC deadline. A paused countdown saves its remaining duration. Launch at sign-in starts disabled.

## Build from source

Install the .NET 10 SDK. In the source directory, run the following commands.

```powershell
dotnet run --project Checks -c Release
dotnet publish DynamicBar/DynamicBar.csproj -c Release -r win-x64 --self-contained true -p:DebugType=None -p:DebugSymbols=false -o publish
```

Launch `publish\DynamicBar.exe` on Windows. The solution opens in an IDE with .NET 10 support. The core checks also run on Linux.

## Source layout

| Directory | Contents |
| --- | --- |
| Core | Countdown, stopwatch, arithmetic, compact status, media selection, weather client, cache and atomic JSON storage |
| DynamicBar | WPF application, overlay and theme |
| DynamicBar/Views | Five tool views and settings |
| DynamicBar/Platform | Display placement, foreground/full-screen detection, outside clicks and shortcut interop |
| DynamicBar/Services | Event-driven Windows media session adapter |
| Checks | Controlled clock, HTTP, storage and media checks |
| verification | Windows package smoke test and desktop acceptance procedure |

The verification notes identify the checks run for this build and the remaining Windows acceptance work. See [Windows acceptance](verification/ACCEPTANCE.md).

## Later integrations

For a Chrome experiment, prototype the Prompt API in an extension page. Check `LanguageModel.availability()` with the intended session options. On a user action, create the session, show download progress if a model download is needed and try `promptStreaming()` with sample text. Verify model availability and latency on the target laptop before deciding whether the desktop bar needs a native messaging connection. [Chrome Prompt API](https://developer.chrome.com/docs/ai/prompt-api)

Scope each future AI or messaging integration to a named provider. First verify its supported interface, authentication, available actions and delivery errors, then design the interaction for that provider.
