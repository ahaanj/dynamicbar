# Windows acceptance

## Results from the build environment

The Release WPF project cross-compiled on Linux using Microsoft .NET SDK 10.0.404. All 36 portable checks passed. These exercise precedence, invalid input, fractional-second pause/resume, deadline expiry, restored running/paused/alert states, corrupt JSON recovery, stopwatch independence, cache freshness, failed and cancelled HTTP requests, ambiguous city names, media selection, capability checks, player closure and compact priority.

A live Open-Meteo request returned separate Cambridge matches in England and Massachusetts. A forecast request returned current conditions and the local day's high and low. The test used explicit sample coordinates and did not configure a default city.

The Windows desktop checks below are pending. The build machine provides a Linux desktop. The package smoke script has been supplied for an interactive Windows run.

## Packaged launch and UI smoke test

Use a Windows 11 x64 desktop, preferably a fresh user profile with no separately installed .NET runtime or SDK. Extract the release ZIP. Keep the desktop out of full-screen mode and close any existing Dynamic Bar instance. In Windows PowerShell, run the script from the source bundle with the path to the extracted executable.

```powershell
.\verification\Test-Package.ps1 -Exe 'C:\Apps\DynamicBar\DynamicBar.exe'
```

The script launches the published executable directly, opens all five views using Windows UI Automation, evaluates an expression, collapses the overlay and closes the app.

## On-device checks

| Area | Procedure and expected observation |
| --- | --- |
| Focus and expansion | Type in another app as the timer or track changes. Typing continues in that app. Click the pill, use Tab, Shift+Tab and Enter, click outside and reopen. Escape collapses. The click outside also reaches the target application. |
| Shortcut | Use Ctrl+Alt+Space to hide and show. Reserve a combination in another application, then apply that combination in Settings. The conflict appears and the previous working combination still toggles the bar. |
| Displays | On each available monitor at 100%, 150% and 200%, open every tool. Confirm centered top placement, crisp text, reachable controls and correct hit targets. Change the primary display, disconnect the selected display and reconnect it. The primary is used as fallback and the saved display is used again when available. |
| Full-screen | Maximize a normal window, then enter F11 in a browser on the selected display. The bar stays visible for ordinary maximization, hides during full-screen and reappears on exit. Repeat using a borderless full-screen application and a second monitor. A full-screen window confined to the other display leaves the bar visible. |
| Prompt | Paste a script longer than the reading area. Start, vary speed and size, pause, scroll manually, restart and resume. Switch focus to a full-screen presentation. The script stays under the webcam. Explicitly collapse and reopen. The script survives relaunch. |
| Timer and alert | Start the stopwatch and a short countdown together. Pause each independently. Sleep across the countdown deadline, then resume. Confirm the alert and audible chime, dismiss it, and confirm silence. Repeat across exit/relaunch before and after expiry, and with a paused timer. |
| Spotify | Run the Spotify Windows app by itself. Play a track and compare title, artist, art and compact status. Exercise each enabled transport command and compare the actual player response. Check unsupported actions are disabled and close Spotify while the Music view is open. Record the player version and observed controls. |
| Apple Music | Repeat the individual test in the Apple Music Windows app, including pause/resume, artwork changes, disabled controls and closing the player. Record the player version and observed controls independently. |
| Two players | Open both players. Select each source, issue a supported command and verify only that source responds. Close the selected player and confirm the remaining source takes over. |
| Weather | Choose between same-name cities, fetch a forecast, disconnect and let the 15-minute interval expire. Confirm the cached condition, original update time and connection message. Reconnect and wait for the next refresh. |
| Idle and tray | With timer, stopwatch and scrolling stopped and media paused, leave the bar compact. Sample CPU in Task Manager for one minute. Check for sustained CPU or animation activity. Exercise tray show/hide, settings, exit and opt-in sign-in startup. |
