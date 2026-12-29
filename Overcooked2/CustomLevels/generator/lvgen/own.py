"""Put our own dishes into an info bundle: for each a CustomRecipeSO, its model and its ticket icon.

Object types (and the CustomRecipeSO script) that the bundle lacks are taken from another installed set's info bundle;
only the types, never its content. Models are lvgen.clay meshes that share one palette texture and two materials, clay and glow;
a clay.Painted has its own."""
import copy
import hashlib
import math
import struct

import UnityPy
from UnityPy.enums import TextureFormat
from UnityPy.export.Texture2DConverter import image_to_texture2d

from lvgen import clay

BUILTIN = "resources/unity_builtin_extra"  # Unity's own shaders, in every Mac and Windows player, so we ship none:
SHADERS = dict(clay=7, glow=6, light=10770)  # Legacy Shaders/Diffuse; VertexLit, to which that one falls back; UI/Default, which can be seen through
NONE = {"m_FileID": 0, "m_PathID": 0}
C01, C02, C03 = "cab-4558fbec2b8aed34ce01f9819ecf7c45", "cab-fda47fdffa73dbc8c09f84c1b164339b", "cab-8def1e947f120a70ff0092bb160ac4c0"  # common01 to common03
# What is done to food: CustomRecipeSO.type (1 put together, 2 cooked, 3 mixed), the cooking step, its sign on the ticket
STEPS = dict(
    plate=(1, None, None),
    pot=(2, (C01, 5415265745413738596), (C01, -3260329770283768167)),
    pan=(2, (C01, 2737024231265154292), (C01, 6903239124366228407)),
    fry=(2, (C01, -7056239110455777307), (C01, 6887522438161846734)),
    steam=(2, (C02, -8299425260033268173), (C02, 5390032777336222421)),
    bake=(2, (C02, -452388990395436212), (C01, -6462325594734512152)),  # the mixing bowl in the oven
    grill=(2, (C02, 5191552299957393015), (C02, -4236240360053178430)),  # on a skewer
    griddle=(2, (C02, -7617928049527455592), (C02, 8210614386923790416)),  # in the pan with four parts, on a hob
    roast=(2, (C03, -5342057200316567179), (C01, -6462325594734512152)),  # in the roasting tray, in an oven
    mix=(3, None, (C02, -4381015707685326507)),
    blend=(3, None, (C02, -792940445859810883)),
)
UIDS = 770_000_000  # our recipes' IDs in the match list start here; no installed set uses 770000000-770000999
PLATES = dict(plate=(C01, 9185464720951686778), glass=(C02, 3599491874234721235))


def label(food):
    """A food is an ingredient's name or (step, food, food...): ("pot", "Rice") -> 'pot(Rice)'."""
    return food if isinstance(food, str) else f"{food[0]}({'+'.join(map(label, food[1:]))})"


def pid_of(name):
    """The same path ID for the same name on every build."""
    return struct.unpack("<q", hashlib.md5(("own/" + name).encode()).digest()[:8])[0]


def local(name):
    return {"m_FileID": 0, "m_PathID": pid_of(name)}


def materials(name, shape):
    """The materials that a mesh wears, one for each of its parts as clay.mesh_tree writes them."""
    if isinstance(shape, clay.Painted):
        return [name + "/paint"]
    glow = shape.shining()
    return [m for m, on in (("clay", not glow.all()), ("glow", glow.any())) if on]


class Adder:
    def __init__(self, sf, tts, source=None):
        """sf: the info bundle's file; tts: its edited typetrees {pathID: tree}; source: the bundle to take types from."""
        self.sf, self.tts, self.kind, self.made, self.wears = sf, tts, {}, {}, {}  # made: recipe name -> uID; wears: mesh name -> its materials
        if source:
            self.src = [f for f in list(UnityPy.load(source).files.values())[0].files.values() if hasattr(f, "objects")][0]

    def fid(self, path):
        """FileID of an external file, added when missing."""
        for i, e in enumerate(self.sf.externals, 1):
            if e.path == path:
                return i
        e = copy.copy(self.sf.externals[0])
        e.path = path
        self.sf.externals.append(e)
        return len(self.sf.externals)

    def ref(self, r):
        """r: None, the name of an own object, or (cab, pathID)."""
        if r is None:
            return dict(NONE)
        if isinstance(r, str):
            return local(r)
        return {"m_FileID": self.fid(f"archive:/{r[0]}/{r[0]}"), "m_PathID": r[1]}

    def sample(self, type_name, script=None):
        """An object of the wanted type in src, and its class index in our file (the type is copied over if missing)."""
        key = (type_name, script)
        if key in self.kind:
            return self.kind[key]
        for o in self.src.objects.values():
            if o.type.name == type_name and (script is None or self.script_of(o) == script):
                break
        else:
            raise KeyError(key)
        st = o.serialized_type
        for i, t in enumerate(self.sf.types):
            if t.class_id == st.class_id and (script is None or self.script_at(self.sf, t) == script):
                break
        else:
            t = copy.copy(st)
            if script:
                old = self.src.script_types[st.script_type_index]
                ms = copy.copy(self.src.objects[old.local_identifier_in_file])
                mt, i = [(q, k) for k, q in enumerate(self.sf.types) if q.class_id == 115][0]
                ms.data, ms.assets_file = ms.get_raw_data(), self.sf
                ms.type_id, ms.serialized_type = i, mt
                self.sf.objects[ms.path_id] = ms
                self.sf.script_types.append(copy.copy(old))  # file 0: the MonoScript lies in the info bundle itself, as in src
                t.script_type_index = len(self.sf.script_types) - 1
            self.sf.types.append(t)
            i = len(self.sf.types) - 1
        self.kind[key] = (o, i)
        return self.kind[key]

    def script_of(self, o):
        return self.script_at(self.src, o.serialized_type) if o.type.name == "MonoBehaviour" else None

    @staticmethod
    def script_at(sf, t):
        if t.class_id != 114 or t.script_type_index is None or t.script_type_index < 0:
            return None
        s = sf.script_types[t.script_type_index]
        return sf.objects[s.local_identifier_in_file].read_typetree()["m_ClassName"] if s.local_serialized_file_index == 0 else None

    def add(self, name, type_name, script=None, **fields):
        """A new object: the sample's typetree with `fields` replaced."""
        o, i = self.sample(type_name, script)
        n, pid = copy.copy(o), pid_of(name)
        assert pid not in self.sf.objects, name + " is there already"
        n.assets_file, n.path_id, n.type_id, n.serialized_type = self.sf, pid, i, self.sf.types[i]
        t = copy.deepcopy(o.read_typetree())
        unknown = set(fields) - set(t)
        assert not unknown, f"{type_name} has no {unknown}"
        t.update(fields)
        if script:
            t["m_Script"] = {"m_FileID": 0, "m_PathID": self.sf.script_types[self.sf.types[i].script_type_index].local_identifier_in_file}
        self.sf.objects[pid] = n
        self.tts[pid] = t
        return pid

    def copied(self, name, o, t):
        """A new object of the kind of `o`, an object of any bundle without scripts, with the typetree t."""
        i = next((i for i, k in enumerate(self.sf.types) if k.class_id == o.serialized_type.class_id), None)
        if i is None:
            self.sf.types.append(copy.copy(o.serialized_type))
            i = len(self.sf.types) - 1
        n, pid = copy.copy(o), pid_of(name)
        assert pid not in self.sf.objects, name + " is there already"
        n.assets_file, n.path_id, n.type_id, n.serialized_type = self.sf, pid, i, self.sf.types[i]
        self.sf.objects[pid], self.tts[pid] = n, t
        return pid

    # ---- assets
    def texture(self, name, img, point=False, fmt=TextureFormat.RGBA32):
        data, _ = image_to_texture2d(img.convert("RGBA"), fmt)  # turns the rows over, as Unity stores them
        return self.add(name, "Texture2D", m_Name=name, m_Width=img.width, m_Height=img.height, m_CompleteImageSize=len(data), m_TextureFormat=int(fmt), m_MipCount=1, m_ImageCount=1,
                        m_TextureSettings=dict(m_FilterMode=0 if point else 1, m_Aniso=1, m_MipBias=0.0, m_WrapU=1, m_WrapV=1, m_WrapW=1), m_LightmapFormat=0,
                        m_StreamData=dict(offset=0, size=0, path=""), **{"image data": data})

    def icon(self, name, img):
        w, h = img.size
        self.texture(name + "/tex", img, fmt=TextureFormat.DXT5)
        o, _ = self.sample("Sprite")
        t = copy.deepcopy(o.read_typetree())
        rd, ppu, rect = t["m_RD"], 100.0, dict(x=0.0, y=0.0, width=float(w), height=float(h))
        x, y = w / ppu / 2, h / ppu / 2
        chan = [dict(stream=0, offset=0, format=0, dimension=0) for _ in rd["m_VertexData"]["m_Channels"]]
        chan[0]["dimension"] = 3
        chan[3].update(offset=12, dimension=2)
        rd.update(texture=local(name + "/tex"), alphaTexture=dict(NONE), textureRect=dict(rect), textureRectOffset=dict(x=0.0, y=0.0), atlasRectOffset=dict(x=-1.0, y=-1.0),
                  uvTransform=dict(x=ppu, y=w / 2, z=ppu, w=h / 2), downscaleMultiplier=1.0, m_IndexBuffer=list(struct.pack("<6H", 0, 1, 2, 2, 1, 3)),
                  m_SubMeshes=[dict(rd["m_SubMeshes"][0], firstByte=0, indexCount=6, topology=0, baseVertex=0, firstVertex=0, vertexCount=4)],
                  m_VertexData=dict(rd["m_VertexData"], m_CurrentChannels=9, m_VertexCount=4, m_Channels=chan, m_DataSize=b"".join(
                      struct.pack("<5f", *v) for v in ((-x, y, 0, 0, 1), (x, y, 0, 1, 1), (-x, -y, 0, 0, 0), (x, -y, 0, 1, 0)))))
        key = struct.unpack("<4I", hashlib.md5(name.encode()).digest())
        return self.add(name, "Sprite", m_Name=name, m_Rect=rect, m_Offset=dict(x=0.0, y=0.0), m_Border=dict(x=0.0, y=0.0, z=0.0, w=0.0), m_PixelsToUnits=ppu,
                        m_Pivot=dict(x=0.5, y=0.5), m_Extrude=1, m_IsPolygon=False, m_AtlasTags=[], m_SpriteAtlas=dict(NONE), m_RD=rd, m_PhysicsShape=[],
                        m_RenderDataKey=[{f"data[{i}]": k for i, k in enumerate(key)}, 21300000])

    def material(self, name, texture, kind="clay"):
        """kind: one of SHADERS. glow shines by itself: its shader doubles what it gets, so emission 0.45 and a bit of daylight show the texture about as bright as it is."""
        tex = ["_MainTex", dict(m_Texture=local(texture), m_Scale=dict(x=1.0, y=1.0), m_Offset=dict(x=0.0, y=0.0))]
        grey = lambda name, k: [name, dict(r=k, g=k, b=k, a=1.0)]
        return self.add(name, "Material", m_Name=name, m_Shader={"m_FileID": self.fid(BUILTIN), "m_PathID": SHADERS[kind]}, m_ShaderKeywords="", m_LightmapFlags=4,
                        m_EnableInstancingVariants=False, m_DoubleSidedGI=False, m_CustomRenderQueue=-1, stringTagMap=[], disabledShaderPasses=[],
                        m_SavedProperties=dict(m_TexEnvs=[tex], m_Floats=[], m_Colors=[grey("_Color", 0.15), grey("_Emission", 0.45), grey("_SpecColor", 0.0)] if kind == "glow" else [grey("_Color", 1.0)]))

    def mesh(self, name, shape, palette):
        sample, _ = self.sample("Mesh")
        self.wears[name] = materials(name, shape)
        self.add(name + "/mesh", "Mesh", **clay.mesh_tree(shape, palette, sample.read_typetree(), name))

    def model(self, name, *meshes, scale=1.0):
        """A prefab showing meshes: (mesh name, x, y, z, yaw). One mesh at the origin needs no children."""
        def node(key, mesh, at, yaw, father, kids):
            size = 1.0 if father else float(scale)
            comps = ["tr"] + (["mf", "mr"] if mesh else [])
            self.add(key, "GameObject", m_Name=key, m_Layer=0, m_Tag=0, m_IsActive=True, m_Component=[{"component": local(f"{key}/{c}")} for c in comps])
            half = math.radians(yaw) / 2
            self.add(key + "/tr", "Transform", m_GameObject=local(key), m_LocalRotation=dict(x=0.0, y=math.sin(half), z=0.0, w=math.cos(half)), m_LocalPosition=dict(zip("xyz", at)),
                     m_LocalScale=dict(x=size, y=size, z=size), m_Children=[local(k + "/tr") for k in kids], m_Father=local(father + "/tr") if father else dict(NONE))
            if mesh:
                self.add(key + "/mf", "MeshFilter", m_GameObject=local(key), m_Mesh=local(mesh + "/mesh"))
                self.add(key + "/mr", "MeshRenderer", m_GameObject=local(key), m_Enabled=True, m_Materials=[local(m) for m in self.wears[mesh]], m_StaticBatchInfo=dict(firstSubMesh=0, subMeshCount=0),
                         m_StaticBatchRoot=dict(NONE), m_ProbeAnchor=dict(NONE), m_LightProbeVolumeOverride=dict(NONE), m_AdditionalVertexStreams=dict(NONE))
        if len(meshes) == 1 and not any(meshes[0][1:]):
            return node(name, meshes[0][0], (0.0, 0.0, 0.0), 0, None, [])
        kids = [f"{name}/{i}" for i in range(len(meshes))]
        node(name, None, (0.0, 0.0, 0.0), 0, None, kids)
        for k, (mesh, x, y, z, yaw) in zip(kids, meshes):
            node(k, mesh, (float(x), float(y), float(z)), yaw, name, [])

    # ---- recipes
    def recipe(self, food, ingredients, name=None, score=0, dish=None, model=None, icon=None):
        """A CustomRecipeSO for `food` (see label), and one for each cooked or mixed food in it that has none yet.
        ingredients: name -> (cab, pathID). dish: 'plate' or 'glass' for what can be served, with its model and icon.
        Returns its name."""
        name = name or label(food)
        if name in self.made:
            return name
        self.made[name] = UIDS + len(self.made)
        kind, step, sign = STEPS[food[0]]
        parts = [self.ref(ingredients[p]) if isinstance(p, str) else local(self.recipe(p, ingredients)) for p in food[1:]]
        self.add(name, "MonoBehaviour", "CustomRecipeSO", m_Name=name, type=kind, recipeName=name, uID=self.made[name], score=score, platingStepSO=self.ref(PLATES.get(dish)),
                 modelSO=dict(NONE), model=self.ref(model), iconSO=dict(NONE), icon=self.ref(icon), compositionSOs=parts, optionalSOs=[],
                 cookingStepSO=self.ref(step), cookingStepIconSO=self.ref(sign if kind == 2 else None), cookingStepIcon=dict(NONE), cookingProgress=int(kind == 2),
                 mixingIconSO=self.ref(sign if kind == 3 else None), mixingIcon=dict(NONE), mixingProgress=int(kind == 3))
        return name
