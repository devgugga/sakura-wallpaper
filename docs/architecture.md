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
| [Windows](../src/Windows) | Creates the objects, manages the Explorer child window, converts screen coordinates, handles pause and presents pixels. |
| [Landscape](../tools/Landscape) | Generates the sky, island, glyph coverage and tree coordinates using System.Drawing. Runs during the build. |

## From a swipe to a ripple

1. The host maps the cursor into 2560 × 1440 world coordinates in either quality mode. It discards the previous point when the cursor leaves the scene.
2. A swipe over flowers adds velocity to occupied spring cells whose centers lie within 72 world pixels. The influence decays to zero at the edge. The wood is composited once into the background. It has no pointer response.
3. A fast swipe can release a petal. The wind and user impulses have separate random streams. The simulation runs at 30 steps per second with a pool of 220 petals.
4. An impact displaces the shared wave grid. Two reusable height buffers hold the current and preceding time steps. Surface slopes move the reflected sample from the current frame.
5. The renderer targets 15 frames per second. Eco changes raster density while retaining the same world coordinates and physics.

## Extending the scene

For new forces, start with a seeded test in [tests](../tests/Program.cs). Keep external data outside the simulation. A future weather adapter can feed a time-stamped sample into the application, which can then apply wind and rain at a tick boundary. Keep requests and location preferences out of the render loop.

Sky lighting and the moon currently live in the generated backdrop. Split that layer before adding a day cycle. If the layout of `Sakura.bin` changes, update the writer and reader together and bump the format identifier. Rebuild after changing `Tree.cs`. Non-whitespace edits between the Branch and Dot declarations also change which glyphs the tree uses.

## Validation

Run `.\Build.ps1` before submitting a change. The tests compare two worlds with the same seed to check local touch, settling, wind independence, rigid wood, guard cells, ripples and fixed-step scheduling. They render both resolutions using the generated assets.

- `-Stress` simulates ten minutes per mode with 9,000 pointer events.
- `-Benchmark` warms the renderer, measures 240 frames per mode and saves a detailed sample in `artifacts/Release/sample.png`.
- `-WindowTest` exercises GDI presentation in a hidden window. Test actual Explorer placement manually when changing Windows integration.

For visual changes, include a screenshot from the same seed. For speed changes, compare release builds on the same machine and report whether the measurement includes presentation.
