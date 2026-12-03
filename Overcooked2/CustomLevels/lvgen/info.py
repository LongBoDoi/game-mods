"""Build a one-level OC2DIYLevel info bundle (LevelSetInfo + LevelInfo + 4 configs + screenshot)
from the installed test_level info bundle."""
import copy
import UnityPy
from lvgen.engine import _ptrs

TEMPLATE_CAB = "CAB-e98a7d4b56f85d56ea2216bc86218ac9"
KEEP_LEVEL = "LevelInfo_Test_5"  # space-themed level: its music/ambience/death effect suit the void


def build_info(template_path, out_path, *, cab, set_key, set_name, set_name_zh, author, uid, version,
               level_key, level_name, level_name_zh, scene_name, recipes, configs, dependencies,
               max_orders, screenshot_png=None):
    """recipes: list of (fileID-in-template-externals, pathID). configs: {'1p': {...}, ...}."""
    env = UnityPy.load(template_path)
    bf = list(env.files.values())[0]
    sf = bf.files[TEMPLATE_CAB]
    objs = sf.objects
    tts = {}

    def tt(pid):
        if pid not in tts:
            tts[pid] = objs[pid].read_typetree()
        return tts[pid]

    def script_class(pid):
        o = objs[pid]
        if o.type.name != "MonoBehaviour":
            return o.type.name
        s = tt(pid)["m_Script"]
        return objs[s["m_PathID"]].read_typetree()["m_ClassName"] if s["m_FileID"] == 0 else "?"

    mbs = {pid: script_class(pid) for pid, o in objs.items() if o.type.name == "MonoBehaviour"}
    setinfo = [p for p, c in mbs.items() if c == "LevelSetInfoSO"][0]
    info = [p for p, c in mbs.items() if c == "LevelInfoSO" and tt(p)["m_Name"] == KEEP_LEVEL][0]
    li = tt(info)

    # ---- edit LevelSetInfo
    s = tt(setinfo)
    s.update(levelSetName=set_name, levelSetNameZH=set_name_zh, author=author, uid=uid, version=version,
             lastVersion=version, baseUID=uid)
    s["levelInfos"] = [{"m_FileID": 0, "m_PathID": info}]

    # ---- edit LevelInfo
    li["m_Name"] = "LevelInfo_" + level_key
    li.update(levelName=level_name, levelNameZH=level_name_zh, sceneName=scene_name, debugRecipeCount=0,
              minOrderCount=2, maxOrderCount=max_orders, dependencies=list(dependencies))
    li["recipes"] = [{"m_FileID": f, "m_PathID": p} for f, p in recipes]
    for n in ("1p", "2p", "3p", "4p"):
        c = tt(li["config_" + n]["m_PathID"])
        c.update(configs[n])
        c["m_Name"] = "config_" + n

    # ---- screenshot
    sprite = li["screenshot"]["m_PathID"]
    tex = tt(sprite)["m_RD"]["texture"]["m_PathID"]

    # ---- keep only what the level needs (reachability from the two roots)
    keep = set()

    def walk(pid):
        if pid in keep or pid not in objs:
            return
        keep.add(pid)
        if objs[pid].type.name in ("Texture2D",):
            return
        node = tt(pid)
        refs = []
        _ptrs(node, lambda p: refs.append(p["m_PathID"]) if p["m_FileID"] == 0 and p["m_PathID"] else None)
        for r in refs:
            walk(r)

    walk(setinfo)
    ab_pid = [p for p, o in objs.items() if o.type.name == "AssetBundle"][0]
    for pid in list(objs):
        if pid not in keep and pid != ab_pid:
            del objs[pid]
            tts.pop(pid, None)

    for pid, t in tts.items():
        if pid in objs and objs[pid].type.name != "Texture2D":
            objs[pid].save_typetree(t)

    # ---- AssetBundle container + preload table
    def deps(root):
        ext, inner, seen = set(), set(), set()

        def w(pid):
            if pid in seen or pid not in objs:
                return
            seen.add(pid)
            inner.add(pid)
            if objs[pid].type.name in ("Texture2D", "AssetBundle"):
                return
            node = objs[pid].read_typetree()

            def f(p):
                if p["m_PathID"] == 0:
                    return
                if p["m_FileID"] == 0:
                    w(p["m_PathID"])
                else:
                    ext.add((p["m_FileID"], p["m_PathID"]))
            _ptrs(node, f)
        w(root)
        return [{"m_FileID": a, "m_PathID": b} for a, b in sorted(ext, key=lambda x: (x[0], x[1]))] + \
               [{"m_FileID": 0, "m_PathID": b} for b in sorted(inner)]

    base = f"assets/levelsets/{set_key}/data"
    lvl = f"{base}/level_{level_key.lower()}"
    entries = [(f"{base}/levelsetinfo.asset", setinfo), (f"{lvl}/levelinfo_{level_key.lower()}.asset", info)]
    for n in ("1p", "2p", "3p", "4p"):
        entries.append((f"{lvl}/config_{n}.asset", li["config_" + n]["m_PathID"]))
    entries.append((f"{lvl}/screenshot.png", tex))
    entries.append((f"{lvl}/screenshot.png", sprite))
    ab = objs[ab_pid].read_typetree()
    table, cont = [], []
    for path, pid in sorted(entries):
        d = deps(pid)
        cont.append([path, {"preloadIndex": len(table), "preloadSize": len(d), "asset": {"m_FileID": 0, "m_PathID": pid}}])
        table += d
    ab["m_PreloadTable"] = table
    ab["m_Container"] = cont
    ab["m_Name"] = ab["m_AssetBundleName"] = f"{set_key}/info_{set_key}"
    objs[ab_pid].save_typetree(ab)

    # ---- rename the CAB (and its .resS, and texture stream paths)
    new_ress = cab + ".resS"
    for pid, o in objs.items():
        if o.type.name == "Texture2D":
            t = o.read_typetree()
            sd = t.get("m_StreamData")
            if sd and sd.get("path"):
                sd["path"] = f"archive:/{cab}/{new_ress}"
                o.save_typetree(t)
    if screenshot_png:  # uncompressed RGBA32 inline; Unity rows run bottom-up
        from PIL import Image
        t = objs[tex].read_typetree()
        w, h = t["m_Width"], t["m_Height"]
        img = Image.open(screenshot_png).convert("RGBA")
        sw, sh = img.size  # centre-crop to the sprite's aspect, then scale
        cw = min(sw, int(sh * w / h)); chh = min(sh, int(sw * h / w))
        img = img.crop(((sw - cw) // 2, (sh - chh) // 2, (sw - cw) // 2 + cw, (sh - chh) // 2 + chh)).resize((w, h), Image.LANCZOS)
        raw = img.transpose(Image.FLIP_TOP_BOTTOM).tobytes()
        t.update(m_TextureFormat=4, m_MipCount=1, m_CompleteImageSize=len(raw))
        t["image data"] = raw
        t["m_StreamData"] = {"offset": 0, "size": 0, "path": ""}
        objs[tex].save_typetree(t)
    files = {}
    for name, f in bf.files.items():
        nn = name.replace(TEMPLATE_CAB, cab)
        f.name = nn
        files[nn] = f
    bf.files = files
    sf.mark_changed()
    data = bf.save(packer="lz4")
    with open(out_path, "wb") as fh:
        fh.write(data)
    return {"levelinfo_pid": info, "setinfo_pid": setinfo}
