---
name: sakura-displays
description: Implement or verify Sakura monitor selection, span and duplication, pointer mapping, Explorer hosting, Studio picker transitions and D3D11 or GDI presentation.
---

# Sakura displays

Trace a display selection through PanelView, StudioWindow, Preferences, Windows/Outputs and Desktop. Check Application/DisplayLayout before changing aspect weighting. Studio uses Windows numbering for labels. Rendering uses physical left-to-right order. Avoid inferring screen order from the primary flag.

- Preserve a single World, a single simulation clock and a single rendered scene. Duplicate shares full frames. Span uses contiguous even edges in 2560 × 1440 world coordinates and divides them by the quality scale for presentation.
- Check a 1080p screen at negative X alongside a 4K screen with a vertical offset. Equal aspect ratios receive equal scene widths. Test unreachable layouts and the one-display fallback. Reset pointer history at boundaries.
- In the host, check coverage for every active work area, device loss, DPI and topology changes. Release old swap chains before resizing the output set. Keep GPU readback confined to tests.
- Keep pickers in the same WPF window with stable opacity. Use the proof render instructions in docs/architecture.md to inspect the monitor chooser and translated labels.

Run `.\Build.ps1 -WindowTest -GpuTest` on a Windows machine with D3D11 hardware. The tests use hidden windows. Report actual GPU parity and any missing checks. Treat physical monitor unplugging and live Explorer behavior as separate verification.
