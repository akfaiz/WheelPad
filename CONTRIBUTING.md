# Contributing to WheelPad

## Build

You need the .NET 10 SDK and PowerShell 7. The Moza files are in `lib/MozaSDK`.

```powershell
pwsh build.ps1                      # tests and builds into dist
pwsh installer\build-installer.ps1  # builds the setup file into installer\out
dist\WheelPad.exe --sim             # runs with a pretend wheel
dotnet run --project tools\IconMaker -- assets   # draws the icon again
```

## Folders

| Folder | What it has |
|---|---|
| `src/WheelPad.Core` | Mapping, profiles and force limits |
| `src/WheelPad.Moza` | Wheel reading and motor control |
| `src/WheelPad.PadHost` | Fake controller and its watcher. Runs as administrator |
| `src/WheelPad.App` | The window, made with Avalonia |
| `tests` | Automatic tests |
| `spike` | Small test programs |

## Commit messages

Start each message with its type, like `fix: keep the profile after a rename`.

| Type | Use it for |
|---|---|
| `feat:` | Something new for the user |
| `fix:` | A bug fix |
| `docs:` | README and other text |
| `refactor:` | Code changes that should not change what the app does |
| `test:` | Automatic tests |
| `build:` | Building, the setup file and included libraries |
| `chore:` | Anything else |
