# Sakura

A living ASCII wallpaper for Windows, written in C#. Brush the blossoms to send petals across the lake. Watch their ripples meet, or draw your own with the mouse.

[**Download for Windows x64**](https://github.com/devgugga/sakura-wallpaper/releases/latest) · [Build from source](#build-from-source) · [Architecture](docs/architecture.md) · [MIT](LICENSE)

![A pink ASCII tree rooted on a small island under the moon, reflected in a mountain lake](docs/sakura.png)

Sakura grew out of [Moonlit Bloom](https://github.com/devgugga/moonlit-bloom). It uses its own tree source as a palette of characters. A new seed drives each session. Wind, falling petals and waves evolve together with no video loop.

## Try it

Extract the entire ZIP into a writable folder. Keep the executable, libraries and `Sakura.bin` together. The app runs locally on Windows 11 x64 with .NET Framework 4.8 or later.

| Open | What happens |
| --- | --- |
| `Preview.cmd` | Try it in a window. Space pauses, Esc closes. |
| `Sakura.exe` | Start Detailed at 2560 × 1440 internal resolution. |
| `Eco.cmd` | Start Eco at 1280 × 720 with the same simulation. |
| `Stop.cmd` | End the desktop session and reveal the original background. |

Stop the current session before switching modes. Launching a second wallpaper instance closes the first. The preview runs independently.

The scene fills the primary monitor and is composed for 16:9. It pauses when the foreground window covers the primary work area. The app uses the current pointer position over the scene, makes no network requests and leaves Windows startup and wallpaper settings alone.

**Explorer compatibility.** The desktop host uses Explorer's internal window layout. If Explorer restarts or the monitor layout changes, reopen Sakura. If a Windows build does not expose a compatible desktop layer, try the preview.

## Build from source

From the repository root, run in PowerShell on Windows x64 with .NET Framework 4.8 and Consolas installed.

```powershell
.\Build.ps1
.\artifacts\Release\Sakura.exe --preview
```

The script uses the MSBuild and C# compiler bundled with .NET Framework. It builds the solution, generates the landscape, tests both resolutions and packages `artifacts\Sakura-Windows-x64.zip`. No NuGet restore or separate checkout is required. Open `Sakura.sln` in Rider or Visual Studio to work on the code.

For a longer run, use `.\Build.ps1 -Stress -Benchmark -WindowTest`. The window test opens a hidden window without attaching to the desktop. Benchmark times exclude Windows composition.

## Roadmap

- Separate the night sky from the terrain to support sunrise, dusk and lunar phases.
- Drive seasonal colors and blossom density from the calendar.
- Let rain disturb the same surface as the petals.
- Add optional city weather with offline defaults and no automatic location lookup.

Ideas and contributions are welcome. See [the architecture and testing guide](docs/architecture.md).
