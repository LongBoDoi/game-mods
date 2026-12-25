#!/usr/bin/env python3
"""Checks publish.py prune against a made-up GitHub (no network, no login): python test_publish.py"""
import contextlib, hashlib, io, json, os, runpy, subprocess, sys, tempfile, types, urllib.request

def prune(version, tags, newest_zips=2):
    """Runs prune; returns the tags deleted, the files saved and the error, if any."""
    content = lambda name: ("data of " + name).encode()
    def release(i, tag):
        ver = tag.split("-v")[-1]
        names = [tag + ".zip", f"Overcooked2-Installer-v{ver}.zip"][:newest_zips if ver == version else 2]
        return dict(id=i, tag_name=tag, draft=False, assets=[dict(name=n, state="uploaded", size=len(content(n)), browser_download_url="https://dl/" + n,
                    digest="sha256:" + hashlib.sha256(content(n)).hexdigest()) for n in names])
    left, gone = {i: release(i, t) for i, t in enumerate(tags)}, []
    def urlopen(request, timeout=None):
        if isinstance(request, str): return io.BytesIO(content(request.rsplit("/", 1)[1]))
        path = request.full_url.split("/game-mods/")[1]
        if request.method == "DELETE": gone.append(left.pop(int(path.split("/")[1]))["tag_name"]); return io.BytesIO(b"")
        found = list(left.values()) if "?" in path else next(r for r in left.values() if path.endswith("/" + r["tag_name"]))
        return io.BytesIO(json.dumps(found).encode())
    real, error = (urllib.request.urlopen, subprocess.run, subprocess.check_output, sys.argv), None
    with tempfile.TemporaryDirectory() as folder:
        try:
            urllib.request.urlopen = urlopen
            subprocess.run = lambda *a, **k: types.SimpleNamespace(stdout="password=x\n")
            subprocess.check_output = lambda *a, **k: "repo\n"
            sys.argv = ["publish.py", "prune", version, folder]
            with contextlib.redirect_stdout(io.StringIO()): runpy.run_path(os.path.join(os.path.dirname(os.path.abspath(__file__)), "publish.py"))
        except AssertionError as e: error = str(e)
        finally: urllib.request.urlopen, subprocess.run, subprocess.check_output, sys.argv = real
        return gone, sorted(os.listdir(folder)), error

tags = ["Overcooked2-v5.7.10", "CookingSimulator-v1.4.1", "Overcooked2-v5.7.9", "Overcooked2-v5.7.8"]
gone, saved, error = prune("5.7.10", tags)
assert gone == ["Overcooked2-v5.7.8", "Overcooked2-v5.7.9"] and len(saved) == 4 and not error, (gone, saved, error)   # by number, other games stay
assert prune("5.7.9", tags)[0] == [] and "not the newest" in prune("5.7.9", tags)[2]
assert prune("5.7.10", tags, newest_zips=1)[0] == [] and "lacks a zip" in prune("5.7.10", tags, newest_zips=1)[2]
print("PASS")
