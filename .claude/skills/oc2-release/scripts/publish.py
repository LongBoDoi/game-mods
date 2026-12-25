#!/usr/bin/env python3
"""GitHub part of an Overcooked2 release: release is for the Mac (Release.ps1's step 6 does it on Windows), the rest for both. The login is the one git has saved; it is never printed.
  publish.py release <version> <folder with the zips of pack.py>    creates the tag and the release at HEAD, uploads both zips, checks them
  publish.py delete <folder with saved copies> <tag>...             deletes these releases (their git tags stay), each only if every file of it is
                                                                    saved in the folder unchanged
  publish.py prune <version> <folder for saved copies>              deletes every Overcooked2 release older than <version>, which must be the newest
                                                                    and complete; saves their files in the folder first. Other games' stay"""
import hashlib, json, os, re, subprocess, sys, urllib.parse, urllib.request

repo, slug = subprocess.check_output(["git", "-C", os.path.dirname(os.path.abspath(__file__)), "rev-parse", "--show-toplevel"], text=True).strip(), "LongBoDoi/game-mods"
git = lambda *a, **k: subprocess.run(["git", "-C", repo, *a], check=True, capture_output=True, text=True, **k).stdout.strip()
login = dict(l.split("=", 1) for l in git("credential", "fill", input="protocol=https\nhost=github.com\n\n", env={**os.environ, "GIT_TERMINAL_PROMPT": "0"}).splitlines())
sha = lambda p: "sha256:" + hashlib.sha256(open(p, "rb").read()).hexdigest()

def api(method, url, data=None, kind="application/json"):
    if not url.startswith("https://"): url = f"https://api.github.com/repos/{slug}/{url}"
    r = urllib.request.Request(url, data, {"Authorization": "Bearer " + login["password"], "Accept": "application/vnd.github+json", "Content-Type": kind}, method=method)
    body = urllib.request.urlopen(r, timeout=600).read()
    return json.loads(body) if body else None

if sys.argv[1] == "release":
    ver, folder = sys.argv[2:]
    tag, head = "Overcooked2-v" + ver, git("rev-parse", "HEAD")
    assert not git("status", "--porcelain", "--", "Overcooked2") and head == git("ls-remote", "origin", "refs/heads/main").split()[0], "commit and push first"
    assert tag not in [r["tag_name"] for r in api("GET", "releases?per_page=100")], tag + " exists already"
    zips = [os.path.join(folder, n) for n in (tag + ".zip", f"Overcooked2-Installer-v{ver}.zip")]
    assert all(map(os.path.exists, zips))
    readme = open(os.path.join(repo, "Overcooked2/README.md"), encoding="utf-8").read()
    title = re.search(r"^#\s+(.+)$", readme, re.M).group(1).strip()
    notes = re.sub(r"\]\((?!https?:|#)([^)]+)\)", lambda m: f"](https://github.com/{slug}/tree/{tag}/Overcooked2/{m.group(1)})", readme)
    notes = re.sub(r"^#\s+.+\r?\n", "", notes, count=1).strip()
    made = api("POST", "releases", json.dumps(dict(tag_name=tag, target_commitish=head, name=f"{title} v{ver}", body=notes, make_latest="true")).encode())
    for z in zips:
        api("POST", made["upload_url"].split("{")[0] + "?name=" + urllib.parse.quote(os.path.basename(z)), open(z, "rb").read(), "application/zip")
    now = api("GET", "releases/tags/" + tag)
    there = {a["name"]: (a["size"], a.get("digest")) for a in now["assets"]}
    for z in zips: assert there[os.path.basename(z)] == (os.path.getsize(z), sha(z)), (z, there)
    print(now["html_url"], now["name"], "at", now["target_commitish"][:8], "draft" if now["draft"] else "public", there)
    print("latest:", api("GET", "releases/latest")["tag_name"])
elif sys.argv[1] in ("delete", "prune"):
    if sys.argv[1] == "prune":
        ver, folder = sys.argv[2:]
        number = lambda r: tuple(map(int, r["tag_name"][len("Overcooked2-v"):].split(".")))
        ours = sorted((r for r in api("GET", "releases?per_page=100") if re.fullmatch(r"Overcooked2-v\d+\.\d+\.\d+", r["tag_name"]) and not r["draft"]), key=number)
        assert ours and ours[-1]["tag_name"] == "Overcooked2-v" + ver, f"{ver} is not the newest release; nothing deleted"
        assert {f"Overcooked2-v{ver}.zip", f"Overcooked2-Installer-v{ver}.zip"} <= {a["name"] for a in ours[-1]["assets"] if a["state"] == "uploaded"}, f"{ver} lacks a zip; nothing deleted"
        tags = [r["tag_name"] for r in ours[:-1]]
        os.makedirs(folder, exist_ok=True)
    else:
        folder, tags = sys.argv[2], sys.argv[3:]
    for tag in tags:
        r = api("GET", "releases/tags/" + tag)
        assert r["tag_name"] == tag and (r["assets"] or sys.argv[1] == "prune")
        if sys.argv[1] == "prune":
            for a in r["assets"]:
                f = os.path.join(folder, a["name"])
                if os.path.exists(f) and os.path.getsize(f) == a["size"] and (not a.get("digest") or sha(f) == a["digest"]): continue
                with urllib.request.urlopen(a["browser_download_url"], timeout=600) as d, open(f, "wb") as o: o.write(d.read())
        for a in r["assets"]:
            f = os.path.join(folder, a["name"])
            assert os.path.getsize(f) == a["size"] and (not a.get("digest") or sha(f) == a["digest"]), "not saved: " + f
        api("DELETE", f"releases/{r['id']}")
        print("deleted", tag, "saved:", [a["name"] for a in r["assets"]])
    print("left:", [r["tag_name"] for r in api("GET", "releases?per_page=100")])
