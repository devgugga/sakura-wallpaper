# Sakura

Preserve the artist’s signature in the artwork. Keep it a detail for viewers to discover. Avoid drawing attention to its placement in routine changes, reviews and release notes. If the owner explicitly requests a change or an explanation, follow their request.

## Project workflows

- Use `$graphify` to trace changes across layers. Refresh the local index with `.\tools\Graphify.ps1 update` after a feature and before relying on paths through changed code. Confirm findings in source.
- Use `$sakura-displays` for the display picker, Explorer host, frame pacing and rendering parity. The `display-reviewer` agent can independently review an implementation.
- Use `$sakura-release` for a Windows release. The `release-verifier` agent checks package identity and the Studio update contract.
- For each release, write the user-visible changes in all seven languages in `src/Application/WhatsNew.cs`, match `NotesVersion` to the product version, and review the Studio proofs and English README before publishing.
- Follow [commit conventions](docs/process/commit-conventions.md). When delegation is available and authorized, hand local commits to `commit-curator`. Keep remote operations with the coordinating agent.

Studio, Windows and setup compile with the .NET Framework compiler. Keep runtime code compatible with C# 5. Run builds from this repository root. Never use the active installation as the test directory.
