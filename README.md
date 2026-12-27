# Sakura

A living ASCII wallpaper for Windows, written in C# and HLSL. Brush the blossoms to send petals across the lake. Watch their ripples meet, or draw your own with the mouse.

[**Download for Windows x64**](https://github.com/devgugga/sakura-wallpaper/releases/latest) · [Build from source](#build-from-source) · [Architecture](docs/architecture.md) · [MIT](LICENSE)

![A pink ASCII tree rooted on a small island under the moon, reflected in a mountain lake](docs/sakura.png)

Sakura grew out of [Moonlit Bloom](https://github.com/devgugga/moonlit-bloom). It uses its own tree source as a palette of characters. A new seed drives each session. Wind, falling petals and waves evolve together with no video loop.

## Try it

Build with `.\Build.ps1` for the setup and Studio in this branch. The published release may predate these features.

**Installer.** Run `Sakura-Setup.exe` and choose **Ver a transição** for a preview or **Começar** for setup. **Instalar Sakura** installs for the current account in `%LOCALAPPDATA%\Programs\Sakura`, adds a Start menu shortcut and starts the wallpaper. Windows sign-in launch is opt-in. Run the installer again to open settings or remove the installation and its preferences.

**Portable.** Extract the entire ZIP into a writable folder. Keep the executable, libraries and `Sakura.bin` together. The app runs locally on Windows 11 x64 with .NET Framework 4.8 or later.

| Open | What happens |
| --- | --- |
| `Sakura.Studio.exe` | Explore onboarding, preview the reveal, then use **Usar no desktop** to apply. Subsequent launches open settings. |
| `Preview.cmd` | Try it in a window. Space pauses, Esc closes. |
| `Sakura.exe` | Start Detailed at 2560 × 1440 internal resolution. |
| `Eco.cmd` | Start Eco at 1280 × 720 with the same simulation. |
| `Stop.cmd` | End the desktop session and reveal the original background. |

Detailed and Eco use Direct3D 11 hardware acceleration when available. The app switches to the CPU renderer if the device cannot start or is lost. Run `Sakura.exe --cpu` or `Sakura.exe --preview --cpu` to select it manually.

Use Studio to change monitor, quality, frame rate, lighting, pointer response, petals, fireflies and starlight. These controls are saved locally in `Sakura.ini`. Close Studio to leave only the wallpaper running. For a manual mode switch outside Studio, stop the current session first. Launching a second wallpaper instance closes the first. The preview runs independently.

The scene fills one selected monitor (primary by default) and is composed for 16:9. It pauses when a covering window is detected on that screen, including when focus moves to a second monitor. The app uses the current pointer position over the scene, makes no network requests and leaves the static Windows wallpaper intact.

**Explorer compatibility.** The desktop host uses Explorer's internal window layout. If Explorer restarts or the monitor layout changes, reopen Sakura. If a Windows build does not expose a compatible desktop layer, try the preview.

## Sky and preview controls

The wallpaper follows UTC from the computer clock. Solar elevation is calculated for São Paulo, Brazil (23.5505° S, 46.6333° W). The Moon's illuminated fraction and waxing or waning side follow the date. The Moon stays above the valley at night. Its height, tilt and the Sun's path through the composition are artistic choices. This is not a moonrise or viewing forecast.

Open the preview to explore other times without changing Windows or the live wallpaper.

| Key | In the preview |
| --- | --- |
| T | Play a 30-second tour with more time around dawn and dusk |
| 1 / 2 / 3 / 4 | Morning golden hour / noon / evening golden hour / night |
| Left / Right | Step ten minutes backward / forward |
| Up / Down | Step one day forward / backward |
| Home | Return to live time |

Detailed on Direct3D targets 15 frames per second whenever the desktop is visible, including when another monitor has focus. Eco and the CPU fallback target 8 frames per second at rest and 15 during interaction. All modes simulate 30 steps per second. The sky is cached for 15 seconds during live playback.

## Build from source

From the repository root, run in PowerShell on Windows x64 with .NET Framework 4.8 and Consolas installed.

```powershell
.\Build.ps1
.\artifacts\Release\Sakura.exe --preview
```

The script uses the MSBuild and C# compiler bundled with .NET Framework. It compiles the shaders with the Windows shader compiler, embeds them in the rendering library, generates the landscape, tests both resolutions and packages `artifacts\Sakura-Windows-x64.zip`. No NuGet restore or separate checkout is required. Open `Sakura.sln` in Rider or Visual Studio to work on the code.

For a longer run, use `.\Build.ps1 -Stress -Benchmark -WindowTest`. The window test exercises hidden preview windows and checks installation, shortcuts, startup opt-in, removal and the WPF reveal in temporary directories. Benchmark times cover the CPU renderer and exclude Windows composition. On a PC with Direct3D feature level 11.0 or newer, add `-GpuTest` to verify hardware rendering against the CPU reference.

To measure a running wallpaper, leave the desktop visible and run `.\tools\Measure-Wallpaper.ps1`. It reports the backend, frame count, process CPU usage as a percentage of the whole machine, and resident memory sampled once per second for a minute. A covered desktop can pause rendering.

## Roadmap

- Make the solar reference city configurable.
- Drive seasonal colors and blossom density from the calendar.
- Let rain disturb the same surface as the petals.
- Add optional city weather with offline defaults and no automatic location lookup.

Ideas and contributions are welcome. See [the architecture and testing guide](docs/architecture.md).
