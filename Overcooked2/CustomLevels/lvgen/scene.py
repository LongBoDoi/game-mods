"""Turn a template scene bundle into our level's scene bundle: clear it, copy stations into it, rename it, relink it to our info CAB."""
import copy
import math

from lvgen.engine import Bundle


def yaw_quat(yaw):
    r = math.radians(yaw) / 2
    return {"x": 0.0, "y": math.sin(r), "z": 0.0, "w": math.cos(r)}


class Stage:
    """The pack's Dmm/s_dmm_1 with its stations, walls and floors cleared, and prototypes of them to copy."""

    def __init__(self, levels):
        """levels: the installed pack's levels folder, with a slash at the end."""
        s = self.s = Bundle(levels + "Dmm/s_dmm_1")

        def go_with(cls):
            for g in s.gameobjects():
                for c in s.components(g):
                    if s.objs[c].type.name == "MonoBehaviour" and s.class_name(c) == cls:
                        return g
            raise KeyError(cls)

        self.design = s.find_go("Design")[0]
        self.hold = s.new_group("_protos", self.design, s.find_go("Utensils")[0])  # delete it at the end
        self.proto = {
            "stub": s.copy_subtree(s, s.find_go("Counter")[0], self.hold),
            "board": s.copy_subtree(s, [g for g in s.gameobjects() if s.tt(g)["m_Name"] == "ChoppingCounter"][0], self.hold),
            "crate": s.copy_subtree(s, go_with("PseudoPrefabDispenserStub"), self.hold),
            "utensil": s.copy_subtree(s, go_with("PseudoPrefabCookingUtensilStub"), self.hold),
            "serving": s.copy_subtree(s, go_with("PseudoPrefabServingStationStub"), self.hold),
            "return": s.copy_subtree(s, go_with("PseudoPrefabPlateReturnStub"), self.hold),
            "plates": s.copy_subtree(s, go_with("PseudoPrefabCleanPlateStackStub"), self.hold),
            "colfloor": s.copy_subtree(s, s.find_go("Col_Floor")[0], self.hold),
            "wall": s.copy_subtree(s, s.find_go("wall1")[0], self.hold),  # before Collision is cleared
        }
        for grp in ("Counters", "Utensils", "Collision", "Ground"):
            for ch in s.children(s.find_go(grp)[0]):
                s.delete_subtree(ch)
        for name in ("Art", "Design", "Collision", "Counters", "Utensils", "Ground", "Chefs"):
            s.tt(s.transform_of(s.find_go(name)[0]))["m_LocalPosition"] = {"x": 0.0, "y": 0.0, "z": 0.0}
        self.counters, self.utensils, self.collision, self.ground = (s.find_go(n)[0] for n in ("Counters", "Utensils", "Collision", "Ground"))
        self.n = {}

    def name(self, base):
        self.n[base] = self.n.get(base, 0) + 1
        return f"{base} ({self.n[base]})"

    def ptr(self, cab, pid):
        """PPtr to an object in any other bundle, adding the external the first time (map-levels.md 3.6)."""
        path, ext = f"archive:/{cab}/{cab}", self.s.scene.externals
        for i, e in enumerate(ext, 1):
            if e.path == path:
                return {"m_FileID": i, "m_PathID": pid}
        e = copy.copy([e for e in ext if e.path.startswith("archive:/cab-")][0])
        e.path = path
        ext.append(e)
        return {"m_FileID": len(ext), "m_PathID": pid}

    def move(self, g, x, y, z, yaw=0, scale=None, rot=None):
        t = self.s.tt(self.s.transform_of(g))
        t["m_LocalPosition"] = {"x": round(x, 4), "y": y, "z": round(z, 4)}
        t["m_LocalRotation"] = rot or yaw_quat(yaw)
        t["m_LocalScale"] = scale or {"x": 1.0, "y": 1.0, "z": 1.0}

    def place(self, kind, so, name, x, y, z, yaw=0, parent=None, scale=None, rot=None):
        """A copy of a prototype that becomes the game object of `so`, a (cab, pathID). Returns it and its stub component."""
        s = self.s
        g = s.copy_subtree(s, self.proto[kind], parent or self.counters)
        s.tt(g)["m_Name"] = name
        self.move(g, x, y, z, yaw, scale, rot)
        st = [c for c in s.components(g) if s.objs[c].type.name == "MonoBehaviour" and s.class_name(c).endswith("Stub")][0]
        s.tt(st)["pseudoPrefabSO"] = self.ptr(*so)
        return g, st

    def box(self, kind, name, x, z, size, centre, parent=None, yaw=0):
        """An invisible floor ("colfloor") or wall ("wall") with a box collider."""
        s = self.s
        g = s.copy_subtree(s, self.proto[kind], parent or self.collision)
        s.tt(g)["m_Name"] = name
        self.move(g, x, 0.0, z, yaw)
        for comp in s.components(g):
            if s.objs[comp].type.name == "BoxCollider":
                s.tt(comp)["m_Size"], s.tt(comp)["m_Center"] = dict(zip("xyz", size)), dict(zip("xyz", centre))
        return g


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


def rebuild_preload(b, drop_paths=(), info=None):
    """PreloadData (in sharedAssets) = every external asset the scene references, in sharedAssets' FileID space.
    info: our info bundle's name, when the scene uses more of it than its LevelInfo."""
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
            sh.externals.append(copy.copy(src))
            idx = [len(sh.externals)]
        out.append({"m_FileID": idx[0], "m_PathID": pid})
    for o in sh.objects.values():
        if o.type.name == "PreloadData":
            t = o.read_typetree()
            keep = [a for a in t["m_Assets"] if not (a["m_FileID"] and sh.externals[a["m_FileID"] - 1].path in drop_paths)]
            seen = {(a["m_FileID"], a["m_PathID"]) for a in keep}
            t["m_Assets"] = keep + [a for a in out if (a["m_FileID"], a["m_PathID"]) not in seen]
            if info:
                t["m_Dependencies"] = [info if d == "dmm/info_dmm" else d for d in t["m_Dependencies"]]
            o.save_typetree(t)
    sh.mark_changed()
    return len(out)
