# SPDX-License-Identifier: GPL-3.0-or-later
"""Build and test the standalone ZIP without starting MeitouClient."""
import hashlib
import json
import os
from pathlib import Path
import subprocess
import sys
import tempfile
import zipfile

ROOT = Path(__file__).resolve().parent
MOD = "TimeLightDlssPresets"
DIST = ROOT / "dist"
MANIFEST = json.loads((ROOT / "package/meitou.json").read_text())
STEM = f"{MOD}-v{MANIFEST['version']}"
FILES = ["meitou.json", MOD+".mod", MOD+".dll", "README.txt", "LICENSE"]
SOURCE = ["README.md", "README.txt", "LICENSE", "pack.py", MOD+".csproj",
          "package/meitou.json", "package/"+MOD+".mod", "src/Entry.cs",
          "tests/Program.cs", "tests/Checks.csproj", ".gitignore"]


def archive(filename, folder, files):
    with zipfile.ZipFile(filename, "w") as z:
        for name in sorted(files):
            data = (folder / name).read_bytes()
            item = zipfile.ZipInfo(MOD + "/" + name)
            item.create_system = 3
            item.external_attr = 0o100644 << 16
            z.writestr(item, data, compress_type=zipfile.ZIP_DEFLATED)
    with zipfile.ZipFile(filename) as z:
        if z.testzip() or sorted(z.namelist()) != sorted(MOD + "/" + n for n in files):
            raise RuntimeError("Archive verification failed")


def main():
    if len(sys.argv) != 2:
        sys.exit("Usage: python pack.py GAME_DIR")
    game = Path(sys.argv[1]).resolve()
    for project in (MOD+".csproj", "tests/Checks.csproj"):
        subprocess.run(["dotnet", "build", project, "-c", "Release", "-warnaserror",
                        f"-p:GameDir={game}"], cwd=ROOT, check=True)
    DIST.mkdir(exist_ok=True)
    with tempfile.TemporaryDirectory(dir=DIST) as temp:
        work = Path(temp)
        install = work / (STEM+".zip")
        source = work / (STEM+"-source.zip")
        archive(install, ROOT/"out"/MOD, FILES)
        archive(source, ROOT, SOURCE)
        with zipfile.ZipFile(install) as z:
            z.extractall(work)
        for pin in (None, "11"):
            env = os.environ.copy()
            env.pop("MEITOU_DLSS_PRESET", None)
            if pin:
                env["MEITOU_DLSS_PRESET"] = pin
            subprocess.run(["dotnet", ROOT/"tests/bin/Release/net9.0/Checks.dll",
                            game, work/MOD], env=env, check=True)
        hashes = []
        for file in (install, source):
            hashes.append(hashlib.sha256(file.read_bytes()).hexdigest()+"  "+file.name)
            file.replace(DIST/file.name)
        (DIST/"SHA256SUMS").write_text("\n".join(hashes)+"\n", encoding="ascii")
        print("\n".join(hashes))


if __name__ == "__main__":
    main()
