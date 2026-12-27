<h1 align="center"><img src="docs/cover.png" width="100%" alt="Sakura — A living ASCII wallpaper for Windows"></h1>

<p align="center">
  <a href="#install-sakura"><strong>Install Sakura</strong></a> ·
  <a href="#after-the-storm">After the Storm</a> ·
  <a href="#four-seasons">Four seasons</a> ·
  <a href="#weather">Weather</a> ·
  <a href="#displays">Displays</a> ·
  <a href="#a-day-in-30-seconds">Explore the sky</a> ·
  <a href="#build-from-source">Build from source</a> ·
  <a href="docs/architecture.md">Architecture</a> ·
  <a href="LICENSE">MIT</a>
</p>

Brush the pink blossoms with your cursor. A few petals break free, catch the wind and land on the lake. Trace a line through the reflection and watch the ripples cross.

Sakura draws the scene in real time with C# and HLSL. [Look closely at the tree](docs/sakura.png) and you’ll see characters taken from the [C# file that grows it](tools/Landscape/Tree.cs). The trunk stays rooted while nearby blossoms bend under your touch. There’s no video loop. Every gust and every ripple changes what happens next.

## After the Storm

**New in v0.12.0** · [Release notes](https://github.com/devgugga/sakura-wallpaper/releases/tag/v0.12.0) · [What’s new in Studio](docs/whats-new.png)

![A flock glides above the lake as the morning sun shines through the pink ASCII canopy. A rainbow arcs over the right bank.](docs/after-the-storm.webp)

The rain stops. Mist slides across the lake, the clouds drift apart and sunlight filters through gaps in the branches. Watch the flock cross the sun. Each bird follows its neighbors, alternating quick wingbeats with longer glides. Look closely and you can see the rotated dashes that trace each wing.

**Watch it now.** In Studio, select the pink petal **What’s new · After the Storm**, then **Open preview**. In the portable edition, open `Preview.cmd` and press <kbd>A</kbd>. The spring morning runs offline in a separate window and leaves your desktop settings alone.

**Try it in your own valley.** During daylight, choose **Thunderstorm** for ten seconds, then **Clear**. The scene remembers recent rain while it runs. Wind and warmth help the lake mist disperse. A low sun can reveal a rainbow, and cool mornings can bring mist even without rain.

**Stay for the night.** Sakura includes 320 stars from the [Bright Star Catalogue](https://cdsarc.cds.unistra.fr/viz-bin/cat/V/50). It uses your selected location and [approximate sidereal time](https://aa.usno.navy.mil/faq/GAST) to calculate which stars are above the horizon. This works offline. The projection wraps around the valley with south in the middle. The faint dust, shooting stars and framing of the moon are artistic. **Keep the night sky** uses the same local 10 PM sky as the moon.

## Install Sakura

**Windows 11 x64** · .NET Framework 4.8 or later · Offline by default

[**Download Sakura-Setup.exe**](https://github.com/devgugga/sakura-wallpaper/releases/latest/download/Sakura-Setup.exe) · [Portable ZIP](https://github.com/devgugga/sakura-wallpaper/releases/latest/download/Sakura-Windows-x64.zip) · [Release notes and checksums](https://github.com/devgugga/sakura-wallpaper/releases/latest)

1. Open `Sakura-Setup.exe`. Select the globe to change the language. Choose **Watch the opening** for a preview or **Get started** to set up your desktop.
2. Choose a display layout and a quality mode. Leave **Keep the night sky** off to follow the sun. Select **Continue**.
3. Choose whether to start at Windows sign-in, then select **Install Sakura**. Press <kbd>Esc</kbd> during the opening to skip ahead to Studio.

<p align="center">
  <picture>
    <source media="(prefers-reduced-motion: reduce)" srcset="docs/studio.png">
    <img src="docs/arrival.webp" width="100%" alt="A sapling grows in the installer. A single petal falls into the lake. The view pulls back to reveal the wallpaper. Studio previews Duplicate and Span.">
  </picture>
  <br>
  <em>Everything starts with a single petal.</em>
</p>

Sakura starts in your Windows display language when supported, with English as the fallback. Use the globe on the welcome screen or in Studio to switch between **English**, **Brazilian Portuguese**, **Spanish**, **French**, **German**, **Japanese** and **Simplified Chinese**.

Open **Sakura Wallpaper** from the Start menu to change the frame rate, switch monitors, or toggle mouse interaction, petals, fireflies, stars and meteors. [Studio](docs/studio.png) applies each change to the running scene and saves it in `Sakura.ini`. Choose **Pause** to freeze the current frame or **Resume** to bring it back to life. Close the panel and only the wallpaper keeps running.

Select **Full screen** in Studio to watch the active scene without desktop icons. Press **Esc** or right-click to return. The same flock, waves and weather continue across your selected displays. If the desktop was paused, it pauses again when you leave full screen.

**Look for the blossom in the Windows system tray.** Click it to reopen Studio. Right-click to freeze the animation in place, resume it or quit Sakura. Windows may put the blossom under the hidden icons arrow.

## Four seasons

Open **Seasons** under the tree in Studio. Leave it on **Automatic** to follow the year in your selected hemisphere, or choose a season to keep it all year. The sun and lunar phase still follow the date. Each group of characters changes at its own pace.

![Spring blossoms beside the water, summer fireflies, autumn leaves and a winter aurora over the same lake](docs/seasons.png)

| Season | Look closely |
| --- | --- |
| Spring | Watch butterflies land on moving branches. Each bud opens at its own pace, a little faster after a visit. |
| Summer | Move the pointer through the school of koi. Look for their wakes under the leaves and dragonflies darting above the lake. |
| Autumn | Follow a leaf through the eddies. Some collect at the roots. Others drift past a night heron fishing at dusk. |
| Winter | Brush the crown to shake loose a pocket of snow. Run the pointer along the icy edges and watch the frost return. |

![Details from the running simulation showing butterflies, koi, fallen leaves and ice](docs/ecosystem.png)

Turn on **pointer interaction** in Studio to try these gestures. The lake and tree keep their state through pauses, quality changes and display switches. Closing Sakura starts a fresh scene next time. The simulation keeps no activity log.

## Weather

![Lightning above the ridge reflected in the lake](docs/lightning.png)

For a moonlit storm, choose **Spring**, enable **Keep the night sky** and select **Thunderstorm**. Watch the light catch the left edge of the trunk, run along the distant ridges and break into streaks on the lake. Each fork ends behind the terrain. Reduced motion disables the flash and the bolt.

Open [Weather in Studio](docs/weather.png). Try **Thunderstorm** at night in autumn. Watch the [night heron](docs/rain.png) retreat, then switch to **Drizzle**. The ripples outlast the storm and water drips off the island. In summer, koi swim deeper and the insects take shelter. Clear, Drizzle, Rain and Thunderstorm work offline.

**Live** checks the selected region about every 15 minutes. Sakura translates [Open-Meteo](https://open-meteo.com/) model estimates into artistic rain, cloud cover, wind and gusts. The lightning is procedural. Snow and auroras remain seasonal illustrations. If a connection fails, the last reading expires after one hour and the weather fades to clear. Weather data adapted under [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/). The public API is for [non-commercial use](https://open-meteo.com/en/terms).

**Use Windows location** requests a single fix. Studio estimates the nearest populated place within 60 km using an offline [GeoNames](https://www.geonames.org/) catalog. It can pick a neighboring town, especially with a coarse fix or a region saved by v0.7. If Windows cannot get a fix, the previous selection stays in place. Use the button again after traveling.

**Choose city** works offline without location permission. Try `Santos, SP` or `Sao Paulo`. Select a result with the mouse or use the arrow keys and Enter. The change applies immediately and keeps your weather mode. **Reset to São Paulo** clears the saved selection.

![Studio searching for Springfield by city, state and country](docs/cities.png)

Studio saves the place name, area, time zone, source and coordinates rounded to 0.1° in `Sakura.ini`. The original Windows fix and search text stay out of the file and requests. Only Live sends the chosen region to Open-Meteo. Like any web request, this also exposes the connection’s IP address to the service. City data adapted from GeoNames under [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/). [Catalog and time zone credits](data/README.md).

## Displays

Open the monitor selector in Studio. Choose **Duplicate** to see the same petals touch the water on every screen. Choose **Span** to watch one lake stretch from the moon to the tree.

![Studio showing a single moonlit valley across a 1080p display on the left and a 4K display on the right](docs/displays.png)

| Layout | What you see |
| --- | --- |
| Single display | Select a monitor in the preview. The other screens keep their Windows background. |
| Duplicate | Every screen shows the full scene. Brush the blossoms on one and watch them move on all of them. |
| Span | Landscape displays arranged side by side share a single scene, ordered from left to right. |

Span draws a [wider valley](docs/panorama.png) with its own mountain ranges. The tree keeps its proportions, and Studio divides the scene by aspect ratio. A 1080p and a 4K screen with the same proportions each get half the valley. Align the screens in **Windows Settings → System → Display** so they form a horizontal row. If the layout no longer supports Span, Sakura falls back to one monitor.

## Updates

Open Studio from the tray. The version number in the upper left doubles as an update button. Installed copies check the latest public GitHub release when Studio opens. Click **Update to** and confirm the download. Studio verifies the installer against the SHA-256 digest published by GitHub before opening it. Confirm the upgrade to keep your settings and sign-in choice.

After an upgrade, Studio opens **What’s new** once in your chosen language. Click the pink petal marked **What’s new · After the Storm** to read the notes again or launch the weather preview. The notes work offline.

![Studio release notes beside the moonlit tree](docs/whats-new.png)

Coming from v0.2.0? Close Studio and run the [latest installer](https://github.com/devgugga/sakura-wallpaper/releases/latest/download/Sakura-Setup.exe) once to enable future checks. Only Live weather connects the wallpaper process to the network. Portable copies can be updated by extracting a fresh ZIP and copying over `Sakura.ini` after stopping the old session.

<details>
<summary><strong>Portable edition, pause and removal</strong></summary>

Setup installs to `%LOCALAPPDATA%\Programs\Sakura` for your Windows account. Sign-in launch is optional. When enabled, setup uses a Windows logon task for your account, with a Startup shortcut as a fallback. Updating migrates an enabled Sakura shortcut when the task can be registered. Turn **Start with Windows** off in Studio to disable it. Choose **Quit Sakura** from the tray to reveal your original Windows background. To uninstall, close Studio, open **Windows Settings → Apps → Installed apps**, find **Sakura Wallpaper** and choose **Uninstall**. Confirm removal in the dialog. This also removes your preferences and Sakura shortcuts.

For the portable edition, extract the entire `Sakura-Windows-x64.zip` into a writable folder. Keep the libraries and `Sakura.bin` beside the executables.

| Open | Action |
| --- | --- |
| `Sakura.Studio.exe` | Preview the opening, then select **Apply to desktop** to apply. Later launches open settings. |
| `Preview.cmd` | Explore the scene in an independent window. |
| `Sakura.exe` | Start the wallpaper with saved preferences. Detailed is the default. |
| `Eco.cmd` | Start in Eco mode. |
| `Stop.cmd` | Stop the desktop session. |

Use Studio for live changes. When switching modes manually, stop the current session first. Launching a second desktop instance closes the first.

</details>

## A day in 30 seconds

Open `Preview.cmd` from the portable edition and press <kbd>T</kbd>. Watch the first sunlight spill over the ridge, then follow the reflection until the stars come out. The tour runs independently of your desktop and system clock.

![The same ASCII tree in morning light, at noon, at sunset and under the moon](docs/daylight.webp)

Sakura uses the computer’s clock to calculate sunlight for **São Paulo, Brazil** (23.5505° S, 46.6333° W) by default. The selected location sets the sun, lunar orientation and seasonal hemisphere. The calendar uses the city’s time zone when available and falls back to the PC’s time zone for unidentified locations. The illuminated fraction of the Moon and its waxing or waning side follow the date. The Moon stays above the valley at night. Its position and tilt are artistic choices.

<details>
<summary><strong>Preview keyboard controls</strong></summary>

| Key | Action |
| --- | --- |
| <kbd>A</kbd> | Watch a spring thunderstorm clear |
| <kbd>T</kbd> | Tour a day, lingering at dawn and dusk |
| <kbd>1</kbd> · <kbd>2</kbd> · <kbd>3</kbd> · <kbd>4</kbd> | Morning golden hour, noon, evening golden hour or night |
| <kbd>←</kbd> · <kbd>→</kbd> | Step back or forward ten minutes |
| <kbd>↑</kbd> · <kbd>↓</kbd> | Move to the next or previous day |
| <kbd>Home</kbd> | Return to live time |
| <kbd>Space</kbd> | Pause or resume |
| <kbd>Esc</kbd> | Close the preview |

</details>

## Performance

Both modes run the same simulation at 30 steps per second. Studio lets you set a target of **15**, **24** or **30 FPS**. The default is 15.

Internal rendering resolutions depend on the quality mode and display layout.

| Mode | Single display or Duplicate | Span across two 16:9 displays |
| --- | --- | --- |
| Detailed | 2560 × 1440 | 5120 × 1440 |
| Eco | 1280 × 720 | 2560 × 720 |

In **v0.12.0**, the wind and lake reuse precomputed wave phases. The GPU computes light and distortion once per ripple cell and still samples each reflected character at pixel resolution. Narrow glyphs draw smaller rectangles, and the sky skips areas hidden by mountains. [Rendering details](docs/architecture.md#rendering)

At the same frame rate, Eco shades one quarter as many pixels. Both modes simulate the same number of raindrops, waves and petals, so the CPU savings can be much smaller than the GPU savings. Both modes target your selected frame rate while visible, even when the pointer stops or moves to another display. All outputs share one simulation. Sakura pauses when all active displays are covered. If the GPU device fails, the CPU renderer takes over. Actual frame rates depend on hardware and system load.

<details>
<summary><strong>Measure performance or troubleshoot the desktop</strong></summary>

**After the Storm · v0.12.0** — A 20-second sample per mode in Span on a Core i7-9700 and RTX 3070 with a 1080p display and a 4K display. Each sample started after six seconds of warm-up, one second after switching from a storm to clear skies. Both runs used the same seed, scene clock and 30 FPS target.

| Mode | Submitted FPS | Mean CPU | Mean GPU 3D | Private working set |
| --- | ---: | ---: | ---: | ---: |
| Detailed | 29.99 | 0.459% | 7.12% | 19.65 MiB |
| Eco | 29.92 | 0.263% | 5.08% | 18.82 MiB |

These are short process-level samples. GPU clocks vary with load. The older benchmark below uses sustained rain, so the two tables measure different scenes.

**Earlier releases.** We compared **Thunderstorm** in Span across a 1080p display and a 4K display at a 30 FPS target on Windows (Core i7-9700, eight logical processors, RTX 3070). Each row combines two 26-second runs after a six-second warm-up. Test builds used the same seed and starting time, ignored pointer input and kept rendering even when covered. The 0.11.0 measurements cover the performance changes before the shoreline fix.

| Version and mode | Submitted FPS | CPU mean / 1 s peak | CPU ms per frame | 3D engine mean | Private working set mean |
| --- | ---: | ---: | ---: | ---: | ---: |
| 0.10.0 Detailed | 29.80 | 0.740% / 1.389% | 1.986 | 7.96% | 21.33 MiB |
| 0.11.0 Detailed | 29.93 | 0.458% / 0.988% | 1.224 | 9.99% | 18.32 MiB |
| 0.10.0 Eco | 29.58 | 0.646% / 1.365% | 1.747 | 2.90% | 20.21 MiB |
| 0.11.0 Eco | 29.81 | 0.420% / 0.793% | 1.128 | 4.89% | 17.49 MiB |

On this machine, mean CPU use fell by 38% in Detailed and 35% in Eco. The busiest GPU 3D engine rose by about two percentage points in each mode. Submitted FPS counts frames sent for presentation. The process counters exclude the desktop compositor.

With the wallpaper visible, run `.\tools\Measure-Wallpaper.ps1 -Seconds 60 -Gpu` from the repository root. It reports the rendering backend, frames submitted, process CPU as a share of the whole machine, the busiest 3D engine for the process when available, and both private and total resident memory. Compare `CpuMsPerFrame` across runs at the same frame rate. Repeat a run if `StalledSamples` is above zero. Add `-Csv artifacts/run.csv` to keep the one-second samples.

To test CPU rendering directly, run `.\Sakura.exe --preview --cpu` from the application folder. Use `.\Sakura.exe --cpu` for the desktop.

Sakura attaches to an internal Explorer window. Sakura refreshes the layout when Windows reports a display change. If Explorer restarts and the wallpaper disappears, reopen Sakura. If your Windows build lacks a compatible desktop layer, use the windowed preview.

</details>

## Build from source

On Windows x64 with .NET Framework 4.8 and Consolas installed, open PowerShell at the repository root.

```powershell
.\Build.ps1
.\artifacts\Sakura-Setup.exe
```

The [build script](Build.ps1) uses the .NET Framework compiler and MSBuild, compiles the shaders, generates the landscape and tests both resolutions. It also creates `artifacts\Sakura-Windows-x64.zip`. To preview without installing, run `.\artifacts\Release\Sakura.exe --preview`.

<details>
<summary><strong>Development and testing</strong></summary>

Open [Sakura.sln](Sakura.sln) in Rider or Visual Studio. Start with the [architecture guide](docs/architecture.md) to follow a pointer movement from the [canopy](src/Domain/Canopy.cs) to the [water surface](src/Domain/Surface.cs).

```powershell
.\Build.ps1 -Stress -Benchmark -WindowTest
```

The benchmark covers CPU rendering and excludes Windows composition. The window tests exercise hidden previews, layout changes, pause and resume, settings recovery, tray registration, setup, upgrades, per-user registration, shortcuts, startup opt-in, removal and the first-frame signal between Studio and the wallpaper in isolation. Add `-GpuTest` on Direct3D feature level 11.0 or newer to compare hardware rendering with the CPU reference and verify each display against the shared frame.

The [opening animation](src/Studio/Reveal.cs) and [ASCII flower](src/Studio/Artwork.cs) are drawn in code. The demo above uses a simulated desktop and a fixed moonlit sky. During installation, the first ripple carries over into the live wallpaper.

</details>

---

<p align="center">
  Sakura grew out of <a href="https://github.com/devgugga/moonlit-bloom">Moonlit Bloom</a>.<br>
  <a href="https://www.instagram.com/p/DhbtJoAvPy7/">Watch the original Reel</a> · <a href="LICENSE">MIT License</a>
</p>
