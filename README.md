# Rockstar Games presents Table Tennis on Windows

## Table Tennis 2.0 for Windows x64

[Download the Windows installer](https://github.com/davidptrssvea/Table-Tennis-Rockstar-PC/releases/download/v2.0.0/Install-Table-Tennis.exe) · [SHA-256 checksums](https://github.com/davidptrssvea/Table-Tennis-Rockstar-PC/releases/download/v2.0.0/SHA256SUMS.txt)

**Choose a match cap of 30, 45, 50, 60, 90 or 120 FPS.** Dynamic timing adjusts the match clock to the actual frame rate. A dip from 120 to 90 FPS no longer slows the entire rally to three-quarter speed. Long stalls can still affect timing. Menus retain their original pacing.

- Retuned shot power, spin and serve timing against 60 FPS play. Faster pause and resume.
- Rendering optimizations, improved fullscreen and high-DPI sizing, and a resolution readout in the launcher.
- Photo Mode handles multiple connected controllers. Use both stick clicks or F9 to enter, and the D-pad to zoom.
- New standalone launcher with custom images, drag-to-position and scroll-to-zoom controls.

### Install from your own disc

Run **Install-Table-Tennis.exe**, select your own supported US or European Xbox 360 ISO (545407DF), and choose an empty writable folder. First setup downloads about 80 MB of verified Microsoft build components. Standard mode keeps your ISO in place and offers Start menu and desktop shortcuts. Portable mode copies it into the game folder. Allow 2 GB of temporary space, plus space for the ISO if using portable mode.

**2.0 is a separate offline-play edition.** Keep your [1.6.0 installation](https://github.com/davidptrssvea/Table-Tennis-Rockstar-PC/releases/tag/v1.6.0) for experimental network play and your existing saves. Use a fresh folder for 2.0. The installer and launcher are in English. In-game text is available in English, French, German, Spanish and Italian.

### Optional Sveakungen Arcade 0.2.4

[Illustrated edition](https://github.com/davidptrssvea/Table-Tennis-Rockstar-PC/releases/download/v2.0.0/Sveakungen-Arcade-Windows-x64.zip) · [No AI artwork edition](https://github.com/davidptrssvea/Table-Tennis-Rockstar-PC/releases/download/v2.0.0/Sveakungen-Arcade-No-AI-Artwork-Windows-x64.zip)

Extract one edition. In **Sport → Locate game**, select **Table Tennis.exe** from the new game folder. **Direct Start** uses your saved settings. **Start** opens the standalone launcher. Exiting direct play returns you to Arcade. Both editions support custom images.

## Using 2.0

- Open **Table Tennis.exe** to adjust the game. Select **Dynamic** in **Match settings** for gameplay above or below 60 FPS. **Fixed** ties match speed to the chosen rate. **Original** uses the original 1/60 s step. The 120 FPS setting is a target, and performance varies by hardware.
- Fullscreen uses the desktop resolution. The separate internal scale controls rendering detail. Drag the launcher picture to reposition it and scroll to zoom.
- Standard installs need access to the selected ISO whenever you play. Portable mode copies the disc to `Disc/TableTennis.iso`. Move the whole folder together, including `user_data`. Choose a drive that supports large files.
- If setup stops, use **View log**. To repair 2.0, select the same folder and installation type. The launcher and setup run on Windows x64 with .NET Framework 4.8. The game uses DirectX 12.
- For older versions, see the [1.x documentation and source](https://github.com/davidptrssvea/Table-Tennis-Rockstar-PC/tree/5bc4172430c6d719cbe8d70b478a8359279240da). The legacy setup scripts, updater and community server are for that line. Install 2.0 in a separate folder. Save migration from 1.x is not automatic.

## Verifying Windows downloads

Microsoft Defender SmartScreen may warn about a new or unsigned build. Download from [this project's Releases](https://github.com/davidptrssvea/Table-Tennis-Rockstar-PC/releases). In PowerShell, run `Get-FileHash .\YOUR-FILE -Algorithm SHA256` with the actual filename and compare it with the matching SHA-256 entry. If it differs, do not run the file.

For files with a GitHub build attestation, use `gh attestation verify .\YOUR-FILE -R davidptrssvea/Table-Tennis-Rockstar-PC` and check the reported workflow and revision. Older releases may have checksums only. Neither check is a Windows publisher signature or a guarantee of safety.

## Building the Windows installer

Download [the developer kit](https://github.com/davidptrssvea/Table-Tennis-Rockstar-PC/releases/download/v2.0.0/Table-Tennis-Build-Kit-v2.0.0.zip) beside a checkout. From the repository root on Windows x64 with Python 3.12 and .NET Framework 4.8, run the following command.

```powershell
python -B project/offline/build.py Table-Tennis-Build-Kit-v2.0.0.zip output
```

The build verifies the kit against `project/offline/kit.sha256`. It compiles the installer and launcher from source. The kit supplies prebuilt compiler tools, the SDK runtime, host objects, third-party notices and headers. The Windows build workflow uses that same kit. It does not rebuild those precompiled dependencies. The source archive is for developers.

The installer fetches fixed versions of Microsoft C++ and Windows SDK components into a temporary directory, verifies each SHA-256, then builds from your local disc. The ISO and generated game code stay on your machine. The rendering changes are documented in [the ReXGlue patch](project/sdk-patches/0002-match-rendering.patch).

[Support development on Ko-fi](https://ko-fi.com/sveakungen) · [Changelog](CHANGELOG.md)

## License and rights

### Desktop icon credit

Desktop icon artwork by **Gary aka POOTERMAN :)** — [visit POOTERMAN on DeviantArt](https://www.deviantart.com/pooterman). Thank you for the artwork! The supplied image was converted into a Windows icon in multiple sizes for the launcher and desktop shortcut. The artwork is credited separately and is not covered by this project's MIT license.

Project-authored integration, installer and tools use the [MIT license](LICENSE). Adapted ReXGlue SDK headers, the ISO application adapter and SDK-derived CMake integration retain their BSD 3-Clause notices; see [ReXGlue license](licenses/ReXGlue/LICENSE.txt). [SDL's notice](licenses/SDL3/LICENSE.txt) is retained. Downloaded components have their own licenses: [Microsoft](https://visualstudio.microsoft.com/license-terms/) and [Python](https://docs.python.org/3/license.html).

Rockstar Games and Take-Two retain rights to their original game and material. This project is independent and unaffiliated. No project license grants rights to the original game. Local generation reduces what this project distributes; it is **not a guarantee of legal compliance**. You must have the necessary rights to use and process your copy.
