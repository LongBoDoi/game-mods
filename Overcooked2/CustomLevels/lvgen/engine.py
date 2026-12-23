"""Edit OC2DIYLevel scene bundles: delete subtrees and copy GameObject subtrees between bundles.

Serialized file version 17 (Unity 2017.4): an object's type_id indexes sf.types; a MonoBehaviour type
carries script_type_index into sf.script_types, whose entries point at a MonoScript in file 1
(the bundle's .sharedAssets). Cross-file copies remap FileIDs by external path and carry over
missing types, script entries and MonoScripts.
"""
import copy
import UnityPy


def _ptrs(node, fn):
    """Apply fn to every PPtr dict ({'m_FileID','m_PathID'}) inside node, in place."""
    if isinstance(node, dict):
        if set(node.keys()) == {"m_FileID", "m_PathID"}:
            fn(node)
            return
        for v in node.values():
            _ptrs(v, fn)
    elif isinstance(node, (list, tuple)):
        for v in node:
            _ptrs(v, fn)


class Bundle:
    def __init__(self, path):
        self.path = path
        self.env = UnityPy.load(path)
        self.bf = list(self.env.files.values())[0]
        self.scene = None
        self.shared = None
        for name, f in self.bf.files.items():
            if not hasattr(f, "objects"):
                continue
            if name.endswith(".sharedAssets"):
                self.shared = f
            else:
                self.scene = f
        if self.scene is None:  # non-scene bundle (info bundle): single serialized file
            self.scene = self.shared
        self.objs = self.scene.objects
        self._tt = {}  # path_id -> edited typetree (source of truth once touched)

    # ---- reading/writing ----
    def tt(self, pid):
        if pid not in self._tt:
            self._tt[pid] = self.objs[pid].read_typetree()
        return self._tt[pid]

    def commit(self):
        for pid, t in self._tt.items():
            if pid in self.objs:
                self.objs[pid].save_typetree(t)
        self._tt = {}

    def save(self, out_path):
        self.commit()
        data = self.bf.save(packer="lz4")
        with open(out_path, "wb") as fh:
            fh.write(data)

    # ---- queries ----
    def class_name(self, pid):
        o = self.objs[pid]
        if o.type.name != "MonoBehaviour":
            return o.type.name
        si = o.serialized_type.script_type_index if o.serialized_type else -1
        if si is not None and si >= 0:
            ms = self.scene.script_types[si]
            sh = self.shared if ms.local_serialized_file_index == 1 else self.scene
            return sh.objects[ms.local_identifier_in_file].read_typetree()["m_ClassName"]
        return "MonoBehaviour"

    def gameobjects(self):
        return [pid for pid, o in self.objs.items() if o.type.name == "GameObject"]

    def find_go(self, name):
        return [pid for pid in self.gameobjects() if self.tt(pid)["m_Name"] == name]

    def components(self, go_pid):
        return [c["component"]["m_PathID"] for c in self.tt(go_pid)["m_Component"]]

    def transform_of(self, go_pid):
        for c in self.components(go_pid):
            if self.objs[c].type.name in ("Transform", "RectTransform"):
                return c
        raise KeyError(go_pid)

    def go_of_transform(self, tr):
        return self.tt(tr)["m_GameObject"]["m_PathID"]

    def children(self, go_pid):
        return [self.go_of_transform(c["m_PathID"]) for c in self.tt(self.transform_of(go_pid))["m_Children"]]

    def path_name(self, go_pid):
        names = []
        tr = self.transform_of(go_pid)
        while tr:
            names.append(self.tt(self.go_of_transform(tr))["m_Name"])
            tr = self.tt(tr)["m_Father"]["m_PathID"]
        return "/".join(reversed(names))

    def subtree(self, go_pid):
        out = [go_pid]
        for ch in self.children(go_pid):
            out += self.subtree(ch)
        return out

    # ---- mutation ----
    def new_pid(self):
        return max(self.objs) + 1

    def delete_subtree(self, go_pid):
        tr = self.transform_of(go_pid)
        father = self.tt(tr)["m_Father"]["m_PathID"]
        if father:
            kids = self.tt(father)["m_Children"]
            self.tt(father)["m_Children"] = [k for k in kids if k["m_PathID"] != tr]
        for g in self.subtree(go_pid):
            for c in self.components(g):
                self._drop(c)
            self._drop(g)

    def _drop(self, pid):
        self.objs.pop(pid, None)
        self._tt.pop(pid, None)

    def set_parent(self, go_pid, parent_go):
        tr = self.transform_of(go_pid)
        old = self.tt(tr)["m_Father"]["m_PathID"]
        if old:
            self.tt(old)["m_Children"] = [k for k in self.tt(old)["m_Children"] if k["m_PathID"] != tr]
        ptr = self.transform_of(parent_go) if parent_go else 0
        self.tt(tr)["m_Father"] = {"m_FileID": 0, "m_PathID": ptr}
        if ptr:
            self.tt(ptr)["m_Children"].append({"m_FileID": 0, "m_PathID": tr})

    def new_group(self, name, parent_go, template_go):
        """Empty GameObject+Transform cloned from template_go (any plain group in this bundle)."""
        g = self.copy_subtree(self, template_go, parent_go, only_root=True)
        self.tt(g)["m_Name"] = name
        tr = self.transform_of(g)
        t = self.tt(tr)
        t["m_LocalPosition"] = {"x": 0.0, "y": 0.0, "z": 0.0}
        t["m_LocalRotation"] = {"x": 0.0, "y": 0.0, "z": 0.0, "w": 1.0}
        t["m_LocalScale"] = {"x": 1.0, "y": 1.0, "z": 1.0}
        return g

    # ---- cross-file type/external plumbing ----
    def _ext_index(self, src_sf, file_id):
        """Map a FileID valid in src_sf to one valid in self.scene (adding an external if needed)."""
        if file_id == 0:
            return 0
        path = src_sf.externals[file_id - 1].path
        if src_sf is self.scene:
            return file_id
        if path.endswith(".sharedassets"):  # the source bundle's own sharedAssets -> ours (file 1)
            return 1
        for i, e in enumerate(self.scene.externals, 1):
            if e.path == path:
                return i
        ext = copy.copy(src_sf.externals[file_id - 1])
        self.scene.externals.append(ext)
        return len(self.scene.externals)

    def _type_id(self, src, src_obj):
        st = src_obj.serialized_type
        if src is self:
            return src_obj.type_id
        if st.class_id != 114:
            for i, t in enumerate(self.scene.types):
                if t.class_id == st.class_id and t.script_type_index in (-1, None):
                    return i
            nt = copy.copy(st)
            self.scene.types.append(nt)
            return len(self.scene.types) - 1
        # MonoBehaviour: match by script class
        cls = src.class_name(src_obj.path_id)
        for i, t in enumerate(self.scene.types):
            if t.class_id == 114 and t.script_type_index is not None and t.script_type_index >= 0:
                ms = self.scene.script_types[t.script_type_index]
                if self.shared.objects[ms.local_identifier_in_file].read_typetree()["m_ClassName"] == cls:
                    return i
        # carry the MonoScript over
        sms = src.scene.script_types[st.script_type_index]
        src_ms = src.shared.objects[sms.local_identifier_in_file]
        ms_pid = max(self.shared.objects) + 1
        nm = copy.copy(src_ms)
        nm.assets_file = self.shared
        nm.path_id = ms_pid
        ms_type = [i for i, t in enumerate(self.shared.types) if t.class_id == 115][0]
        nm.type_id = ms_type
        nm.serialized_type = self.shared.types[ms_type]
        nm.data = src_ms.get_raw_data()
        self.shared.objects[ms_pid] = nm
        self.shared.mark_changed()
        nse = copy.copy(sms)
        nse.local_serialized_file_index = 1
        nse.local_identifier_in_file = ms_pid
        self.scene.script_types.append(nse)
        nt = copy.copy(st)
        nt.script_type_index = len(self.scene.script_types) - 1
        self.scene.types.append(nt)
        self._script_pid_cache = getattr(self, "_script_pid_cache", {})
        self._script_pid_cache[cls] = ms_pid
        return len(self.scene.types) - 1

    def _script_ptr_for(self, type_id):
        t = self.scene.types[type_id]
        ms = self.scene.script_types[t.script_type_index]
        return {"m_FileID": 1, "m_PathID": ms.local_identifier_in_file}

    def copy_subtree(self, src, src_go, parent_go, only_root=False, extra_remap=None):
        """Copy src_go (and descendants) from bundle src under parent_go. Returns new GO pid.
        Internal references inside the subtree are remapped; references to objects outside the
        subtree within the same file are kept only when src is self (else zeroed)."""
        gos = [src_go] if only_root else src.subtree(src_go)
        old_ids = []
        for g in gos:
            old_ids.append(g)
            old_ids += src.components(g)
        nxt = self.new_pid()
        remap = {}
        for o in old_ids:
            remap[o] = nxt
            nxt += 1
        if extra_remap:
            remap.update(extra_remap)
        for o in old_ids:
            so = src.objs[o]
            t = copy.deepcopy(src.tt(o))
            tid = self._type_id(src, so)

            def fix(p, src=src):
                fid, pid = p["m_FileID"], p["m_PathID"]
                if fid == 0:
                    if pid in remap:
                        p["m_PathID"] = remap[pid]
                    elif src is not self:
                        p["m_PathID"] = 0
                else:
                    p["m_FileID"] = self._ext_index(src.scene, fid)

            _ptrs(t, fix)
            if so.type.name == "MonoBehaviour" and src is not self:
                t["m_Script"] = self._script_ptr_for(tid)
            if o in gos and only_root:
                t["m_Component"] = [c for c in t["m_Component"] if self_is_transform(src, c, remap)]
            if so.type.name in ("Transform", "RectTransform") and only_root:
                t["m_Children"] = []
            n = copy.copy(so)
            n.assets_file = self.scene
            n.path_id = remap[o]
            n.type_id = tid
            n.serialized_type = self.scene.types[tid]
            self.objs[n.path_id] = n
            self._tt[n.path_id] = t
        if only_root:
            for o in old_ids:
                if o != src_go and src.objs[o].type.name not in ("Transform", "RectTransform"):
                    self._drop(remap[o])
        new_go = remap[src_go]
        tr = self.transform_of(new_go)
        self.tt(tr)["m_Father"] = {"m_FileID": 0, "m_PathID": 0}
        self.set_parent(new_go, parent_go)
        self.scene.mark_changed()
        return new_go


def self_is_transform(src, comp_entry, remap):
    pid = [k for k, v in remap.items() if v == comp_entry["component"]["m_PathID"]]
    pid = pid[0] if pid else comp_entry["component"]["m_PathID"]
    return src.objs[pid].type.name in ("Transform", "RectTransform") if pid in src.objs else False
