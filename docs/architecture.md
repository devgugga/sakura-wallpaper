# Architecture and testing

The projects enforce dependency direction at compile time. The desktop process and offline landscape builder are separate executables.

```text
Windows ──► Rendering ──► Application ──► Domain
   │            │                           ▲
   ├────────────┴───────────────────────────┘
   └────────────────────► Application

Landscape (build only) ──► Sakura.bin ──► Rendering
```

| Project | Responsibility |
| --- | --- |
| [Domain](../src/Domain) | A seeded world, canopy springs, petal flight and a damped wave surface. No files, wall clock or Windows calls. |
| [Application](../src/Application/Wallpaper.cs) | Routes the pointer, advances a bounded fixed step and draws through `ISceneRenderer`. |
| [Rendering](../src/Rendering) | Reads the landscape, caches glyph stamps, draws the scene and samples the lake reflection. |
| [Windows](../src/Windows) | Creates the objects, manages Explorer child windows, converts screen coordinates, handles pause and presents pixels. |
| [Landscape](../tools/Landscape) | Generates the sky, island, glyph coverage and tree coordinates using System.Drawing. Runs during the build. |

## Studio and setup

[Studio](../src/Studio) is a separate WPF process compiled by [Build-Studio.ps1](../tools/Build-Studio.ps1). The desktop host has no WPF dependency. Both processes use [Preferences](../src/Application/Preferences.cs) and the same seeded opening simulation. The studio uses an alpha window to animate the fall. An impact at world coordinate (771, 1184) disturbs the live wave field. During the pullback the desktop starts with the same seed and catches up from the timestamp of impact. Studio can then exit independently.

[RevealGate](../src/Application/RevealGate.cs) gives each opening its own local event keyed by the impact timestamp. The desktop temporarily bypasses coverage detection so the full-screen opening cannot pause its first visible frame. A successful submission after window placement and a compositor flush release the gate. The camera finishes its pullback before the crossfade starts, even on a fast machine. A timeout and Escape keep the overlay dismissible if rendering fails.

[Tray](../src/Windows/Tray.cs) runs on the desktop message loop. A hidden tool window receives native notification callbacks and Explorer's taskbar recreation message. The icon comes from the Studio executable. Freezing the animation leaves the current frame visible, while quitting removes the icon and all desktop windows. Studio and the tray share a manual-reset event scoped to the wallpaper process ID. Pausing holds the current frame and leaves the renderer alive. Resuming resets the event. The independent preview has no tray icon.

Preferences live next to the executable. Studio replaces the INI with a completed file, then signals a local session event to reload it. Readers allow renames. If a save fails, the panel restores its last selection and displays an inline error. Studio uses the same panel and opacity for the language and display pickers. A layout or quality change recreates the renderer. The installer embeds the portable ZIP, stages files in a private directory and runs Studio in setup mode. The Start menu shortcut targets the installed Studio. [SignIn](../src/Studio/SignIn.cs) registers an optional interactive logon task for the current user with no elevation, credentials or configured delay. The task starts the desktop with `--login`. The host retries Explorer discovery for up to 30 seconds. Setup retains the Startup shortcut when task registration is unavailable. Tests isolate their startup shortcut from the active user profile. The uninstall entry lives under the current user's Windows Uninstall key. Windows launches Studio with `--uninstall`, which runs the confirmation from a temporary copy to release the installed binaries. Removal checks the install marker and preserves unrelated files.

[Ui](../src/Application/Ui.cs) contains the seven translations shared by the installer, Studio, tray and preview. The selected language tag is stored in `Sakura.ini`. Unsupported Windows locales fall back to English. Windows supplies native dialog buttons in the system language.

[Updates](../src/Studio/Updates.cs) checks the public GitHub latest-release endpoint once per installed Studio session and on request. It sends no wallpaper settings or display data. The wallpaper process and portable edition do not check for updates. Studio accepts a newer stable `vMAJOR.MINOR.PATCH` release, downloads the fixed installer asset after confirmation and checks its length and SHA-256 against the release metadata. The digest relies on GitHub and the repository's publish permissions. Setup stages the new files, keeps a backup during replacement and preserves the existing INI and sign-in choice. After a successful version change, setup starts Studio with `--updated` once. The petal in settings opens the same [release notes](../src/Application/WhatsNew.cs) offline. The build checks the notes version against the Studio executable. Confirmation dialogs and fatal errors use the shared [notice card](../src/Windows/Notice.cs).

The icon builder draws a procedural glyph flower, using a simplified silhouette for very small Windows icons. The build produces `artifacts/Sakura-ASCII.png` and `artifacts/Sakura.ico`. To render deterministic review images, run `.\tools\Build-Studio.ps1 -OutDir (Resolve-Path artifacts/Release).Path -Proof` after a build, then `.\artifacts\Release\Sakura.Proof.exe --proof`. The test-only `--film` mode writes 1600 × 900 BGRA frames at 30 FPS to stdout. The video uses a synthetic desktop background and a fixed moonlit time.

## Display layout

[DisplayLayout](../src/Application/DisplayLayout.cs) maps a horizontal row of landscape displays with a common vertical overlap onto one world. [Outputs](../src/Windows/Outputs.cs) enumerates the physical rectangles, sorts them by X and converts each origin to Explorer client coordinates. Each active monitor gets a child window. A topology change releases the old swap chains and rebuilds the output set. Unsupported arrangements use the selected display or the primary fallback.

Duplicate uses the whole frame for each output. Span weights each slice by the screen’s width divided by its height. Rounding shared edges to even world coordinates keeps the seam identical at both quality scales. At a stretch of 1.65 or above, the renderer selects a separate 5120-column terrain block in `Sakura.bin`. The shader and the CPU renderer use the same horizontal density. The landscape compensates for the wider projection when drawing the tree, island, sun and moon. Replanting the canopy preserves the world clock, petals and waves.

Pointer input uses the same slice bounds. Crossing screens resets the previous sample so a change in scaling cannot create a swipe. Coverage detection considers all active work areas.

## From a swipe to a ripple

1. The host maps the cursor into 2560 × 1440 world coordinates in either quality mode. It discards the previous point when the cursor leaves the scene.
2. A swipe over flowers adds velocity to occupied spring cells whose centers lie within 72 world pixels. The influence decays to zero at the edge. The wood is composited once into the background. It has no pointer response.
3. A fast swipe can release a petal. The wind and user impulses have separate random streams. The simulation runs at 30 steps per second with a pool of 220 petals.
4. An impact displaces the shared wave grid. The integrator pins both arrays during a tick and visits only the interior. A one-cell border supplies each edge neighbor. The tests compare every cell against the indexed reference equation. Two reusable height buffers hold the current and preceding time steps. Surface slopes move the reflected sample from the current frame.
5. Both quality modes and the CPU fallback target the selected 15, 24 or 30 FPS while visible. Previews default to 15 FPS. The host advances the simulation on scheduled deadlines, so a slightly early or late wake does not change the number of physics steps. A one-shot waitable timer sleeps between frames and falls back to a timed message wait if unavailable.

## Rendering

The desktop creates its child windows before selecting a renderer. Both implementations of `SceneRenderer` share sky calculations, seeded scanline parameters, particle geometry and fixed-step simulation. The desktop tries a hardware D3D11 device first. If setup fails or texture mapping or presentation reports a device error, the CPU renderer continues with the same world. Use `--cpu` for a forced GDI run.

[CompileShaders.cs](../tools/CompileShaders.cs) compiles [Scene.hlsl](../src/Rendering/Scene.hlsl) for each combination of raster scale and horizontal density at build time. [D3D11.cs](../src/Rendering/D3D11.cs) owns the x64 COM references and one windowed swap chain per output. Device creation requests fewer driver workers with `D3D11_CREATE_DEVICE_PREVENT_INTERNAL_THREADING_OPTIMIZATIONS`. A failed request retries the original hardware flags before software fallback. [GpuRenderer.cs](../src/Rendering/GpuRenderer.cs) submits the following passes on the window thread.

The GPU renderer reads the terrain once at startup in 32-row bands. Each band includes contributions from wood stamps crossing its edges. A bit mask keeps the island available for pointer hit testing. Keep `Sakura.bin` alongside the program for a possible CPU fallback.

The host samples solar changes every 15 seconds near the horizon and every minute above 30° or below −14°. For incremental changes Direct3D updates one band per frame using the scene texture for staging. Explicit setting changes and time jumps refresh immediately. The CPU fallback uses full arrays.

1. Copy the cached sky texture into the scene target. During a flash, [FlashPS](../src/Rendering/Scene.hlsl) replaces that copy with a light calculation. Draw the stars, the bolt and blossoms as instanced quads. Only rotations used by the canopy enter the atlas. The largest covered radius sets the tile size. Each texel holds one byte, with zero reserved for transparent space. The vertex shader reconstructs blossom motion from the spring offsets and cached anchors. During a flash it applies the same exposure as the CPU renderer, using world coordinates before pixel rounding. Dynamic textures use write-discard mapping.
2. Resolve the strip from the shoreline to the base of the island. Each pixel uses its own terrain coverage, even when several pixels share the same wave slope. The lower reflection can sample this strip without reading from the active render target.
3. Composite the sky, strip and lower lake into the output target. Sample the current wave heights and the rendered canopy to distort reflections.
4. Draw petals and fireflies. Single display renders directly to the swap chain. Multiple outputs copy full frames or contiguous rectangles from a shared GPU texture before presentation. GDI uses the same source bounds with `StretchDIBits`. Only the test suite reads pixels back from the GPU.

## Seasonal rendering

[Seasons](../src/Rendering/Seasons.cs) evaluates the southern calendar at UTC−03:00 by default. A selected region uses the city’s time zone when available and the system time zone otherwise. North of the equator the automatic cycle shifts by six months. Spring, summer, autumn and winter peak in the middle of October, January, April and July respectively. A smooth curve interpolates the lighting. Spatial variation and stable glyph thresholds control when individual clusters change. Per-character colors are cached until the seasonal phase changes. Changing seasons keeps the existing wind, lake and world clock.

SkyPainter builds a light mask from the projected blossom positions for each layout. The build no longer paints the glow into the terrain. Seasonal ridgelines and sky light are cached with the sky. The last two texels of the GPU scanline texture store the petal palette and the current flash strength, strike position and panorama stretch. [SeasonDetails](../src/Rendering/SeasonDetails.cs) reuses the particle batch for reeds, floating blooms, leaves, fireflies and snow.

[Ecosystem](../src/Domain/Ecosystem.cs) belongs to the world. Before stepping, the application passes the season weights, horizontal stretch and interaction settings from the current renderer. The Studio reveal and Explorer host configure the same seeded state before advancing the opening clock. Each tick runs at 30 Hz, independently of the presentation rate.

* Up to 192 floating leaves sample the existing wave grid. Local slopes, wind, pointer impulses and passing koi change their velocity. Another 84 leaves can rest on the island in tree-local coordinates. The oldest slot is reused when a pool wraps.
* Buds and snow share 144 attachment sites on live glyphs. A brush can release up to 64 small clumps at a time. Ice grows back along 96 points on the lake edges.
* [Wildlife](../src/Domain/Wildlife.cs) steers the school, drives insect flight and triggers pollination. Only the active seasons advance their animals. The [drawing pass](../src/Rendering/Wildlife.cs) reuses the glyph atlas and sprite batch on both backends. The canopy pass precedes reflection. Fish and drifting leaves follow it.

The simulation stays in memory for the current process. No pointer history or scene files are written. The proof-only command `Sakura.Proof.exe --ecosystem` streams four six-second scenes with scripted pointer movement at 2560 × 1440 BGRA and 30 FPS.

After building the proof executable, use `Sakura.Proof.exe --year` to stream sixteen seconds of 2560 × 1440 BGRA frames at 30 FPS. The calendar advances under a fixed moon so changes in the landscape are easy to see.

## Extending the scene

For new forces, start with a seeded test in [tests](../tests/Program.cs). Keep external data outside the simulation. [WeatherFeed](../src/Application/WeatherFeed.cs) schedules an HTTPS request on a worker only in Live mode. Each process caches its current report, polls again after 15 minutes and retries failures after three minutes. A change of region drops pending results from the old region. Readings expire one hour after their model timestamp. The [Open-Meteo](https://open-meteo.com/en/docs) precipitation amount is converted to an hourly rate using the returned interval. See [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/).

[Weather](../src/Domain/Weather.cs) receives normalized conditions at the simulation boundary. The wind vector modulates the seeded breeze. Up to 920 drops and 192 short splash marks share the existing wave field. [Rain](../src/Rendering/Rain.cs) submits one instanced stroke per drop. The matching integer rasterizer keeps CPU and GPU coverage in sync. Reduced motion suppresses lightning.

[Landscape](../src/Rendering/Landscape.cs) stores the light response in the unused terrain alpha byte as it loads. The four ridge profiles determine edge exposure and occlude individual forks. The coverage of each wood glyph controls its highlights. Moving blossoms get their own lighting at their current positions. The software renderer and Direct3D share a quantized pulse and falloff. Both light the scene before reflection and add broken glints based on the existing wave gradients. The cached sky remains unchanged. Run `Sakura.Proof.exe --rain` to render 22 seconds of scripted weather in autumn and summer using the same raw format as `--year`.

Only an explicit Studio action starts the Windows location watcher. It disposes the watcher after a single lookup. The original fix is matched locally against the closest populated place within 60 km. Studio persists a point rounded to tenths of a degree with an optional city, region label, Windows zone and source. On opening Weather, Studio can estimate a label from the rounded point saved by v0.7. Tests use synthetic positions.

[CityCatalog](../src/Studio/CityCatalog.cs) decompresses the [embedded data](../data/README.md) on a worker on first use. Only Studio loads it. [CityPicker](../src/Studio/CityPicker.cs) debounces text input and discards stale search completions. Manual selections and Windows fixes flow through the same settings path. Sky calculations use UTC and the rounded coordinates. Calendar dates and forced night use the selected time zone.

The landscape builder stores four ridgelines with the terrain. SkyPainter shades the sky and disks behind those ridges, then caches the result. The water samples this same image. The clock enters through the Windows host. DayTour maps preview time to the two solar crossings and weights twilight more heavily.

Solar elevation uses [USNO approximate solar coordinates](https://aa.usno.navy.mil/faq/sun_approx) and the conventional −0.833° crossing. The lunar phase uses [Meeus's short illumination approximation](https://www.celestialprogramming.com/meeus-illuminated_fraction_of_the_moon.html). December 2026 fixtures check [USNO phases](https://aa.usno.navy.mil/calculated/moon/phases?date=2026-12-01&format=t&nump=12) and [São Paulo sunrise and sunset](https://www.timeanddate.com/sun/brazil/sao-paulo?month=12&year=2026). The silhouette and southern orientation are stylized.

If the layout of `Sakura.bin` changes, update the writer and reader together and bump the format identifier. Rebuild after changing `Tree.cs`. Non-whitespace edits between the Branch and Dot declarations also change which glyphs the tree uses.

## Validation

Run `.\Build.ps1` before submitting a change. The tests compare two worlds with the same seed to check local touch, settling, wind independence, rigid wood, guard cells, ripples and fixed-step scheduling. They render both resolutions using the generated assets.

- `-Stress` simulates ten minutes per mode with 9,000 pointer events.
- `-Benchmark` warms the renderer, measures 240 frames per mode and saves a detailed sample in `artifacts/Release/sample.png`.
- `-GpuTest` requires hardware Direct3D 11. It compares the full shoreline hit mask and eight UTC snapshots in each mode before presentation, then exercises the Windows host in hidden windows. It also compares both duplicate outputs and each panoramic slice pixel for pixel with the original GPU frame. It fails on fallback. The average absolute channel error must stay below 0.1 on a 0–255 scale, with fewer than 0.01% of pixels differing by more than four levels on any channel.
- `-WindowTest` exercises hidden GDI windows, layout transitions, tray and Studio pause state, language changes, blocked writes, setup, upgrade and removal. Test actual Explorer placement manually when changing Windows integration.

[Measure-Wallpaper.ps1](../tools/Measure-Wallpaper.ps1) samples the signed `Sakura.PresentedFrames` window property. Positive counts indicate Direct3D, negative counts indicate GDI. The counter measures frames submitted by the host. CPU time covers the wallpaper process, excluding the desktop compositor and GPU. Working set includes shared pages. The script samples it once per second and reports mean, sampled peak and final size. Driver caches and shared code pages can change these values between launches. Record the screen resolution, quality mode, activity and elapsed time with any result.

For visual changes, include a screenshot from the same seed. For speed changes, compare release builds on the same machine and report whether the measurement includes presentation.
