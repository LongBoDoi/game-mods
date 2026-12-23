"""Collect LevelInfoSO.dependencies: every bundleName reachable from the SOs a level references."""
import json
import os

_IDX, _IDS = None, {}


def index():
    global _IDX
    if _IDX is None:
        _IDX = json.load(open(os.path.join(os.path.dirname(__file__), "..", "so_index.json")))
        for cab in _IDX.values():
            cab["mb"] = {int(k): v for k, v in cab["mb"].items()}
    return _IDX


def _exists(cab, pid):
    """Is there such an object in that common bundle? The index knows only those that have a script."""
    if cab not in _IDS:
        import UnityPy
        from build_level import L
        files = list(UnityPy.load(os.path.join(L, "..", "..", index()[cab]["file"])).files.values())[0].files.values()
        _IDS[cab] = {i for f in files if hasattr(f, "objects") for i in f.objects}
    return pid in _IDS[cab]


def bundles_for(roots):
    """roots: iterable of (cab_lower, pathID). Returns (bundle names, unresolved roots)."""
    idx = index()
    seen, out, missing = set(), set(), []
    stack = list(roots)
    while stack:
        cab, pid = stack.pop()
        if (cab, pid) in seen:
            continue
        seen.add((cab, pid))
        c = idx.get(cab)
        if c is None:
            missing.append((cab, pid))
            continue
        e = c["mb"].get(pid)
        if e is None:  # a material, a texture...: it lives in the common bundle itself
            if not _exists(cab, pid):
                missing.append((cab, pid))
            continue
        if e.get("bundleName"):
            out.add(e["bundleName"])
        for fid, rp in e.get("refs", []):
            if fid == 0:
                stack.append((cab, rp))
            elif fid - 1 < len(c["externals"]):
                stack.append((c["externals"][fid - 1], rp))
    return out, missing


def scene_roots(bundle):
    """All external PPtrs used by a scene bundle (lvgen.engine.Bundle), as (cab, pathID)."""
    from lvgen.engine import _ptrs
    roots = set()
    ext = [e.path.split("/")[-1].lower() for e in bundle.scene.externals]
    for pid, o in bundle.objs.items():
        if o.type.name not in ("MonoBehaviour",):
            continue
        t = bundle.tt(pid)

        def f(p):
            if p["m_FileID"] and p["m_PathID"]:
                roots.add((ext[p["m_FileID"] - 1], p["m_PathID"]))
        _ptrs({k: v for k, v in t.items() if k != "m_Script"}, f)
    return roots
