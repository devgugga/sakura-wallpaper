---
name: sakura-release
description: Prepare or audit a Sakura Windows installer, portable archive, checksums and GitHub release, including compatibility with the installed Studio update client.
---

# Sakura releases

Check the candidate version in src/Studio/Install.cs against the intended stable tag. The installed client accepts a strictly newer vMAJOR.MINOR.PATCH and expects the exact asset name Sakura-Setup.exe. Review src/Studio/Updates.cs if the hosting or naming changes.

1. Use a clean export of the candidate and run `.\Build.ps1 -Stress -WindowTest -GpuTest` on a Windows x64 machine with D3D11 hardware. Keep user preferences and the running wallpaper separate. Name any unavailable checks.
2. Compare the embedded Sakura.zip stream in Sakura-Setup.exe with Sakura-Windows-x64.zip by SHA-256. Generate SHA256SUMS.txt from these tested binaries. Exclude local settings, tests, generated code graphs and temporary renders from the package.
3. For an authorized publication only, confirm the exact remote commit, CI status and tag availability. Stage a draft targeting that commit, verify all three uploaded digests, then publish as the stable release. Report conflicts instead of replacing an existing tag or asset.
4. Verify the public latest-release metadata and download hashes without launching the installer. Report the commit, release URL, local package path and validation limits.
