"""Turn a template scene bundle into our level's scene bundle: rename it, relink it to our info CAB."""
from lvgen.engine import Bundle


def relink(bundle, *, template_scene, scene_name, set_key, template_info_cab, info_cab, levelinfo_pid):
    b = bundle
    # internal file names
    files = {}
    for name, f in b.bf.files.items():
        nn = name.replace("BuildPlayer-" + template_scene, "BuildPlayer-" + scene_name)
        f.name = nn
        files[nn] = f
    b.bf.files = files
    # externals: our sharedAssets, our info CAB
    old_shared = f"archive:/buildplayer-{template_scene}/buildplayer-{template_scene}.sharedassets"
    for e in b.scene.externals + b.shared.externals:
        if e.path == old_shared:
            e.path = f"archive:/buildplayer-{scene_name}/buildplayer-{scene_name}.sharedassets"
        elif e.path.endswith(template_info_cab.lower()):
            e.path = f"archive:/{info_cab.lower()}/{info_cab.lower()}"
    info_fid = [i for i, e in enumerate(b.scene.externals, 1) if e.path.endswith(info_cab.lower())]
    for pid, o in b.objs.items():
        if o.type.name == "MonoBehaviour" and b.class_name(pid) == "PseudoPrefabManagerStub":
            b.tt(pid)["levelInfo"] = {"m_FileID": info_fid[0], "m_PathID": levelinfo_pid}
    # the AssetBundle object lives in sharedAssets
    for pid, o in b.shared.objects.items():
        if o.type.name == "AssetBundle":
            t = o.read_typetree()
            t["m_Name"] = f"{set_key}/{scene_name}"
            t["m_Container"] = [(f"Assets/LevelSets/{set_key}/scenes/{scene_name}.unity", t["m_Container"][0][1])]
            o.save_typetree(t)
        if o.type.name == "PreloadData":
            pass
    b.shared.mark_changed()
    b.scene.mark_changed()


def rebuild_preload(b, drop_paths=()):
    """PreloadData (in sharedAssets) = every external asset the scene references, in sharedAssets' FileID space."""
    import copy as _copy
    from lvgen.engine import _ptrs
    sh = b.shared
    refs = set()
    for pid, o in b.objs.items():
        if o.type.name in ("GameObject", "Transform", "RectTransform"):
            continue
        t = b.tt(pid)

        def f(p):
            if p["m_FileID"] > 1 and p["m_PathID"]:  # skip 0 (local) and 1 (our own sharedAssets: scripts)
                refs.add((b.scene.externals[p["m_FileID"] - 1].path, p["m_PathID"]))
        _ptrs(t, f)
    out = []
    for path, pid in sorted(refs):
        idx = [i for i, e in enumerate(sh.externals, 1) if e.path == path]
        if not idx:
            src = [e for e in b.scene.externals if e.path == path][0]
            sh.externals.append(_copy.copy(src))
            idx = [len(sh.externals)]
        out.append({"m_FileID": idx[0], "m_PathID": pid})
    for o in sh.objects.values():
        if o.type.name == "PreloadData":
            t = o.read_typetree()
            keep = [a for a in t["m_Assets"] if not (a["m_FileID"] and sh.externals[a["m_FileID"] - 1].path in drop_paths)]
            seen = {(a["m_FileID"], a["m_PathID"]) for a in keep}
            t["m_Assets"] = keep + [a for a in out if (a["m_FileID"], a["m_PathID"]) not in seen]
            o.save_typetree(t)
    sh.mark_changed()
    return len(out)
