"""Unpack the pinned compiler inputs inside this temporary build only."""
import hashlib
import json
import os
from pathlib import Path
import shutil
import subprocess
import zipfile


def prepare(root):
    packages = json.loads((root / 'microsoft.json').read_text(encoding='utf-8-sig'))
    tools = root / 'tools'
    for name, metadata in packages.items():
        package = root / name
        with package.open('rb') as f:
            if hashlib.file_digest(f, 'sha256').hexdigest() != metadata['sha256']:
                raise ValueError(f'Checksum failed for {name}')
        if package.suffix == '.cab':
            scratch = package.with_suffix('.contents')
            scratch.mkdir()
            subprocess.run([Path(os.environ['SystemRoot'])/'System32/expand.exe',
                            '-F:*', package, scratch], check=True,
                           creationflags=subprocess.CREATE_NO_WINDOW,
                           stdout=subprocess.DEVNULL)
            for k, dest in metadata['files'].items():
                path = tools / dest
                path.parent.mkdir(parents=True, exist_ok=True)
                shutil.copyfile(scratch / k, path)
            shutil.rmtree(scratch)
        else:
            with zipfile.ZipFile(package) as z:
                for k, dest in metadata['files'].items():
                    path = tools / dest
                    path.parent.mkdir(parents=True, exist_ok=True)
                    path.write_bytes(z.read(k))
