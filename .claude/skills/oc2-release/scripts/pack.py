#!/usr/bin/env python3
"""Packs an Overcooked2 release on the Mac the way Overcooked2/Release.ps1 does on Windows (its steps 3 and 5), from the committed state.
Usage: pack.py <version> <folder of the newly built DLLs> <zip of the previous release> <output folder>
DLLs that are not in the folder come from the previous zip: only right for mods whose sources haven't changed since (checked here)."""
import io, os, shutil, subprocess, sys, tarfile, zipfile

ver, dlls, old, out = sys.argv[1], *map(os.path.abspath, sys.argv[2:])
repo = subprocess.check_output(["git", "-C", os.path.dirname(os.path.abspath(__file__)), "rev-parse", "--show-toplevel"], text=True).strip()
tag, before = "Overcooked2-v" + ver, os.path.basename(old)[:-4]
git = lambda *a: subprocess.run(["git", "-C", repo, *a], check=True, capture_output=True).stdout
assert not git("status", "--porcelain", "--", "Overcooked2"), "uncommitted changes in Overcooked2"
git("fetch", "--quiet", "origin")
assert git("rev-parse", "HEAD") == git("rev-parse", "origin/main"), "HEAD is not what is on GitHub"

src, stage = os.path.join(out, "src"), os.path.join(out, "stage")
for d in (src, stage): shutil.rmtree(d, ignore_errors=True)
tarfile.open(fileobj=io.BytesIO(git("archive", "HEAD", "Overcooked2"))).extractall(src)   # .cmd and .ps1 with Windows line ends
src += "/Overcooked2"
files = stage + "/files"; os.makedirs(files)
was = zipfile.ZipFile(old); was = {n.replace("\\", "/"): was.read(n) for n in was.namelist()}

mods = sorted(m for m in os.listdir(src) if os.path.exists(f"{src}/{m}/build.cmd"))
for m in mods:
    for dll in [m] + (["ModUpdater.Preloader"] if m == "ModUpdater" else []):
        new = f"{dlls}/{dll}.dll"
        if os.path.exists(new): shutil.copyfile(new, f"{files}/{dll}.dll"); continue
        part = f"Overcooked2/{m}" + ("/Preloader" if "." in dll else "")
        changed = git("diff", "--name-only", before, "HEAD", "--", part, ":(exclude)*.md", ":(exclude)*/probe/*")
        assert not changed, f"{dll} has changed since {before} and was not built: {changed.decode()}"
        open(f"{files}/{dll}.dll", "wb").write(was[f"files/{dll}.dll"])
    if os.path.exists(f"{src}/{m}/README.md"): shutil.copyfile(f"{src}/{m}/README.md", f"{files}/README-{m}.md")
shutil.copyfile(src + "/ModUpdater/ModUpdater.ps1", files + "/ModUpdater.ps1")
for s in sorted(os.listdir(src + "/CustomLevels")):
    d = f"{src}/CustomLevels/{s}"
    if os.path.isdir(d) and any(f.startswith("info_") for f in os.listdir(d)): shutil.copytree(d, f"{files}/levels/{s}")
shutil.copytree(src + "/LastFrontier/levels/lastfrontier", files + "/LastFrontier/levels/lastfrontier")
for f in os.listdir(src + "/installer"):
    if f != "plugins": shutil.copyfile(f"{src}/installer/{f}", (stage if f == "Install.cmd" else files) + "/" + f)
shutil.copyfile(src + "/README.md", files + "/README.md")
open(files + "/version.txt", "wb").write(ver.encode() + b"\r\n")

def pack(name, pick=None):
    path = os.path.join(out, name)
    with zipfile.ZipFile(path, "w", zipfile.ZIP_DEFLATED, compresslevel=9) as z:
        for folder, _, names in sorted(os.walk(stage)):
            for n in sorted(names):
                rel = os.path.relpath(os.path.join(folder, n), stage)
                if pick is None or rel in pick: z.write(os.path.join(folder, n), rel)
    print(path, os.path.getsize(path) // 1024, "KB"); return zipfile.ZipFile(path)
new = pack(tag + ".zip")
pack(f"Overcooked2-Installer-v{ver}.zip", ("Install.cmd", "files/Install.ps1", "files/version.txt", "files/README.md"))

now = {n: new.read(n) for n in new.namelist()}
flat = lambda b: b.replace(b"\r\n", b"\n")
for n in sorted(set(now) | set(was)):
    print("  %-8s %s" % ("REMOVED" if n not in now else "NEW" if n not in was else "same" if flat(now[n]) == flat(was[n]) else "changed", n))
