"""Build an OC2DIYLevel info bundle (LevelSetInfo + one LevelInfo per level, each with 4 configs and a
screenshot) from the installed test_level info bundle."""
import copy
import UnityPy
from lvgen.engine import _ptrs
from lvgen.own import Adder, pid_of

TEMPLATE_CAB = "CAB-e98a7d4b56f85d56ea2216bc86218ac9"
# Every level gets the first level's sound and settings, whichever template LevelInfo it was copied from, except what its own fields say:
# LevelInfo_Test_5's music, ambience and death effect suit the void (Test_4 also has disableDynamicParenting=1).
SHARED = ("inLevelMusicSO", "inLevelMusic", "inLevelAmbiences", "audioDirectorySOs", "onDeathEffectSO",
          "disableDynamicParenting", "enableRespawnBounds")


COMMON = {"4558fbec2b8aed34ce01f9819ecf7c45": "common01", "28f03d12dd8723ff509d8abd00c401c6": "common01_textures",
          "fda47fdffa73dbc8c09f84c1b164339b": "common02", "8def1e947f120a70ff0092bb160ac4c0": "common03"}


def sound_roots(template_path, template):
    """The sound SOs build_info copies from the first level's template LevelInfo to every level. The loader reads them
    from their bundles at scene start (PseudoPrefabManager.SetAssetRef), so their bundles must be dependencies: a missing
    one throws there and the level intro never finishes."""
    sf = list(UnityPy.load(template_path).files.values())[0].files[TEMPLATE_CAB]
    cab = sf.externals[0].path.lower().split("/")[-1]
    assert COMMON[cab[4:]] == "common01", cab
    for o in sf.objects.values():
        t = o.read_typetree() if o.type.name == "MonoBehaviour" else {}
        if t.get("m_Name") == template:
            ptrs = [t["inLevelMusicSO"], t["onDeathEffectSO"]] + list(t["audioDirectorySOs"])
            assert all(q["m_FileID"] in (0, 1) for q in ptrs), ptrs
            return {(cab, q["m_PathID"]) for q in ptrs if q["m_FileID"] == 1 and q["m_PathID"]}
    raise AssertionError("no template LevelInfo " + template)


def build_info(template_path, out_path, *, cab, set_key, set_name, set_name_zh, author, uid, version, levels, own=None):
    """levels: dicts with template (the test_level LevelInfo object to reuse, e.g. 'LevelInfo_Test_5'), key, name,
    name_zh, scene, recipes [(cab, pathID) or the name of an own recipe], configs {'1p': {...}, ...}, dependencies,
    max_orders, picture (PNG path or None), and optionally min_orders (as many are always open; 2) and fields {LevelInfoSO field: value, such a ref, or a list of them}.
    own: (path of the info bundle to take object types from, function that adds our own recipes to an own.Adder and
    returns the names of what the scenes use besides the recipes: that is kept and gets a container entry too).
    Returns {key: LevelInfo pathID}."""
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
    adder = Adder(sf, tts, own[0] if own else None)
    shown = own[1](adder) if own else []
    setinfo = [p for p, c in mbs.items() if c == "LevelSetInfoSO"][0]
    by_name = {tt(p)["m_Name"]: p for p, c in mbs.items() if c == "LevelInfoSO"}
    infos = {lv["key"]: by_name[lv["template"]] for lv in levels}
    assert len(set(infos.values())) == len(levels), "each level needs its own template LevelInfo"

    # ---- edit LevelSetInfo
    s = tt(setinfo)
    s.update(levelSetName=set_name, levelSetNameZH=set_name_zh, author=author, uid=uid, version=version,
             lastVersion=version, baseUID=uid)
    s["levelInfos"] = [{"m_FileID": 0, "m_PathID": infos[lv["key"]]} for lv in levels]

    # ---- edit each LevelInfo and its configs
    first = tt(infos[levels[0]["key"]])
    for lv in levels:
        li = tt(infos[lv["key"]])
        li["m_Name"] = "LevelInfo_" + lv["key"]
        li.update(levelName=lv["name"], levelNameZH=lv["name_zh"], sceneName=lv["scene"], debugRecipeCount=0,
                  minOrderCount=lv.get("min_orders", 2), maxOrderCount=lv["max_orders"], dependencies=list(lv["dependencies"]))
        li["recipes"] = [adder.ref(r) for r in lv["recipes"]]
        for k, v in lv.get("fields", {}).items():
            assert k in li, "LevelInfoSO has no " + k
            li[k] = [r if isinstance(r, int) else adder.ref(r) for r in v] if isinstance(v, list) else adder.ref(v) if v is None or isinstance(v, tuple) else v
        if li is not first:
            li.update({k: copy.deepcopy(first[k]) for k in SHARED if k in first and k not in lv.get("fields", {})})
        for n in ("1p", "2p", "3p", "4p"):
            c = tt(li["config_" + n]["m_PathID"])
            c.update(lv["configs"][n])
            c["m_Name"] = "config_" + n

    # ---- screenshots
    shots = {}
    for lv in levels:
        sprite = tt(infos[lv["key"]])["screenshot"]["m_PathID"]
        shots[lv["key"]] = (sprite, tt(sprite)["m_RD"]["texture"]["m_PathID"])
    assert len({tex for _, tex in shots.values()}) == len(levels), "two levels would share one screenshot texture"

    # ---- keep only what the levels need (reachability from the set)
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
    for name in shown:
        walk(pid_of(name))
    ab_pid = [p for p, o in objs.items() if o.type.name == "AssetBundle"][0]
    for pid in list(objs):
        if pid not in keep and pid != ab_pid:
            del objs[pid]
            tts.pop(pid, None)

    for pid, t in tts.items():
        if pid in objs:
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
            node = tts[pid] if pid in tts else objs[pid].read_typetree()  # read_typetree() returns the template's bytes, not our edits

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
    entries = [(f"{base}/levelsetinfo.asset", setinfo)]
    for lv in levels:
        key = lv["key"].lower()
        lvl = f"{base}/level_{key}"
        li = tt(infos[lv["key"]])
        entries.append((f"{lvl}/levelinfo_{key}.asset", infos[lv["key"]]))
        for n in ("1p", "2p", "3p", "4p"):
            entries.append((f"{lvl}/config_{n}.asset", li["config_" + n]["m_PathID"]))
        sprite, tex = shots[lv["key"]]
        entries.append((f"{lvl}/screenshot.png", tex))
        entries.append((f"{lvl}/screenshot.png", sprite))
    entries += [(f"assets/levelsets/{set_key}/own/{name.lower()}", pid_of(name)) for name in shown]
    ab = objs[ab_pid].read_typetree()
    table, cont = [], []
    for path, pid in sorted(entries):
        d = deps(pid)
        cont.append([path, {"preloadIndex": len(table), "preloadSize": len(d), "asset": {"m_FileID": 0, "m_PathID": pid}}])
        table += d
    ab["m_PreloadTable"] = table
    # Without its name here, nothing we refer to in a common bundle gets its script: recipes and steps load as null
    ab["m_Dependencies"] = [COMMON[e.path[13:45]] for e in sf.externals if e.path.startswith("archive:/cab-")]
    ab["m_Container"] = cont
    ab["m_Name"] = ab["m_AssetBundleName"] = f"{set_key}/info_{set_key}"
    objs[ab_pid].save_typetree(ab)

    # ---- rename the CAB (and its .resS, and texture stream paths)
    new_ress = cab + ".resS"
    for pid, o in objs.items():
        if o.type.name == "Texture2D" and pid not in tts:  # ours carry their pixels themselves
            t = o.read_typetree()
            sd = t.get("m_StreamData")
            if sd and sd.get("path"):
                sd["path"] = f"archive:/{cab}/{new_ress}"
                o.save_typetree(t)
    for lv in levels:
        assert lv.get("picture"), lv["key"] + " has no picture: it would show the template level's screenshot"
        if lv.get("picture"):  # uncompressed RGBA32 inline; Unity rows run bottom-up
            from PIL import Image
            tex = shots[lv["key"]][1]
            t = objs[tex].read_typetree()
            w, h = t["m_Width"], t["m_Height"]
            img = Image.open(lv["picture"]).convert("RGBA")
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
    return infos
