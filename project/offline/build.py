"""Build the 2.0 offline-play installer with a pinned, disc-free Windows tool kit."""
from pathlib import Path
import hashlib
import json
import os
import subprocess
import sys
import tempfile
import zipfile

HERE = Path(__file__).resolve().parent
PROJECT = HERE.parent
FX = Path(os.environ["SystemRoot"]) / "Microsoft.NET/Framework64/v4.0.30319"
ICON = PROJECT / "assets/tabletennis.ico"


def digest(data):
    return hashlib.sha256(data).hexdigest()


def compile_app(dest, files, options):
    args = [FX / "csc.exe", "/nologo", "/target:winexe", "/platform:x64",
            "/optimize+", "/codepage:65001", f"/win32icon:{ICON}", f"/lib:{FX / 'WPF'}",
            "/r:PresentationCore.dll,PresentationFramework.dll,WindowsBase.dll,System.dll,System.Xaml.dll",
            *options, f"/out:{dest}", *files]
    subprocess.run(args, cwd=HERE, check=True)


def build(kit, out):
    expected, filename = (HERE / "kit.sha256").read_text().split()
    if kit.name != filename or digest(kit.read_bytes()) != expected:
        raise ValueError("Check the build kit name and SHA-256.")
    out.mkdir(exist_ok=True, parents=True)
    with tempfile.TemporaryDirectory() as temp:
        t = Path(temp)
        compile_app(t / "Table Tennis.exe", ["Home.cs", "TimingWindow.cs", "Display.cs", "ArtworkPosition.cs"],
                    ["/define:TIMING", "/resource:Home.xaml,Home.xaml", "/resource:Display.xaml,Display.xaml"])
        entries = {"app/Table Tennis.exe": t / "Table Tennis.exe"}
        for n in ("install.py", "microsoft.json", "windows_sdk.py"):
            entries[n] = HERE / n
        for n in ("tabletennis_manifest.toml", "overrides.toml", "localization.json", "tools/disc_image.py",
                  "tools/menu_online.py", "tools/menu_settings.py", "tools/patch_menu.py",
                  "tools/native_edits.json", "tools/patch_native.py"):
            entries["project/"+n] = PROJECT / n
        for h in ("frame_pacer", "intro_skip", "pc_features", "system_link", "timing_lab"):
            entries[f"tools/include/src/{h}.h"] = PROJECT / f"src/{h}.h"
        for h in ("rex/platform/fpscr.h", "rex/ppc/context.h"):
            entries["tools/include/over/"+h] = PROJECT / "sdk-overrides" / h
        package = t / "tools.zip"
        with zipfile.ZipFile(kit) as source, zipfile.ZipFile(package, "w", zipfile.ZIP_DEFLATED, compresslevel=5) as z:
            for n in source.namelist():
                if n in entries or ".." in n or n.startswith("/") or "\\" in n or ":" in n:
                    raise ValueError(n)
                z.writestr(n, source.read(n))
            for n, file in entries.items():
                z.writestr(n, file.read_bytes())
        with zipfile.ZipFile(package) as z:
            files = {n[4:]: digest(z.read(n)) for n in z.namelist() if n.startswith("app/")}
            if z.testzip() or len(set(n.lower() for n in z.namelist())) != len(z.namelist()):
                raise ValueError("Invalid installer package")
        catalog = t / "Catalog.cs"
        catalog.write_text('using System.Collections.Generic;\nstatic class Catalog {\n public const string Id="' +
                           digest(package.read_bytes()) + '";\n public static readonly Dictionary<string,string> Files='
                           'new Dictionary<string,string>{\n' +
                           ',\n'.join('  {'+json.dumps(n)+',"'+h+'"}' for n, h in sorted(files.items())) + '\n };\n}\n',
                           encoding="utf-8")
        compile_app(out / "Install-Table-Tennis.exe",
                    ["Main.cs", "Engine.cs", catalog, "Shortcuts.cs", "Window.cs", "WindowsComponents.cs"],
                    ["/r:System.Windows.Forms.dll,System.IO.Compression.dll,System.IO.Compression.FileSystem.dll,System.Web.Extensions.dll",
                     f"/resource:{package},tools.zip", "/resource:Window.xaml,Window.xaml"])


if __name__ == "__main__":
    build(Path(sys.argv[1]).resolve(), Path(sys.argv[2]).resolve())
