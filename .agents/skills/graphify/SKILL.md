---
name: graphify
description: Map Sakura's C# dependencies and trace changes across Studio, the desktop host, rendering and simulation. Use for cross-module impact analysis, call paths and architecture questions.
---

# Graphify for Sakura

From the repository root, run `.\tools\Graphify.ps1 update` on a fresh checkout, before querying changed code and after finishing a feature. Each checkout has its own ignored `graphify-out/`. The wrapper runs local code parsing without LLM calls or Git hooks.

Choose the narrowest useful lookup.

- `.\tools\Graphify.ps1 affected Preferences` lists consumers of a changed symbol.
- `.\tools\Graphify.ps1 explain Canopy` shows a node, source location and neighbors.
- `.\tools\Graphify.ps1 path Desktop Wallpaper` finds a short connection between symbols.
- `.\tools\Graphify.ps1 query 'Desktop Wallpaper'` explores a wider neighborhood.

Check the matching source and tests. Shortest paths can follow references in either direction. Confirm inferred edges, overloaded methods, Win32 callbacks, shared events and HLSL bindings manually. Report affected behavior with file paths and concrete verification steps.

The wrapper checks for a workspace-local installation, a Graphify CLI on PATH or uvx. On a new machine, install [uv](https://docs.astral.sh/uv/) or use `pipx install graphifyy==0.9.51`. The initial dependency download requires network access. Keep the generated graph local.
