# Generates Assets/Shaders/Fire/FireFlame.shadergraph (URP Unlit Shader Graph) from the
# package's "Unlit Simple" template. Run: python AgentScripts/make_flame_graph.py
import glob, json, os, re, uuid

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
tpl = glob.glob(os.path.join(ROOT, "Library/PackageCache/com.unity.shadergraph@*/GraphTemplates/Cross Pipeline/Unlit Simple.shadergraph"))[0]
src = open(tpl, encoding="utf-8").read()
objs = [json.loads(o) for o in re.split(r'\n\n(?=\{)', src.strip())]
by = {o["m_ObjectId"]: o for o in objs}
graph = objs[0]
nid = lambda: uuid.uuid4().hex
out = []


def keep(oid):
    out.append(by[oid])


# --- targets: URP only
urp = next(o for o in objs if o["m_Type"].endswith("UniversalTarget"))
urp["m_CastShadows"] = False
urp["m_ReceiveShadows"] = False
urp["m_RenderFace"] = 2
sub = by[urp["m_ActiveSubTarget"]["m_Id"]]
graph["m_ActiveTargets"] = [{"m_Id": urp["m_ObjectId"]}]
graph["m_Path"] = "TITC"
out += [graph, urp, sub]

# --- block nodes + their slots (vertex: Position/Normal/Tangent; fragment: BaseColor/Emission/Alpha)
blocks = {}
for ctx in ("m_VertexContext", "m_FragmentContext"):
    for b in graph[ctx]["m_Blocks"]:
        bn = by[b["m_Id"]]
        out.append(bn)
        for s in bn["m_Slots"]:
            out.append(by[s["m_Id"]])
        blocks[bn["m_SerializedDescriptor"]] = bn


def slot(kind, sid, name, io, stage=3, value=None):
    o = {"m_SGVersion": 0, "m_Type": "UnityEditor.ShaderGraph." + kind, "m_ObjectId": nid(), "m_Id": sid,
         "m_DisplayName": name, "m_SlotType": io, "m_Hidden": False, "m_ShaderOutputName": name,
         "m_StageCapability": stage, "m_Labels": []}
    if kind == "Vector1MaterialSlot":
        o["m_Value"] = value if value is not None else 0.0
        o["m_DefaultValue"] = o["m_Value"]
    elif kind == "Vector3MaterialSlot":
        o["m_Value"] = {"x": 0.0, "y": 0.0, "z": 0.0}
        o["m_DefaultValue"] = dict(o["m_Value"])
    elif kind == "Vector4MaterialSlot":
        o["m_Value"] = {"x": 0.0, "y": 0.0, "z": 0.0, "w": 0.0}
        o["m_DefaultValue"] = dict(o["m_Value"])
    out.append(o)
    return o


def node(kind, name, x, y, slots, ver=0, **extra):
    o = {"m_SGVersion": ver, "m_Type": "UnityEditor.ShaderGraph." + kind, "m_ObjectId": nid(), "m_Group": {"m_Id": ""},
         "m_Name": name,
         "m_DrawState": {"m_Expanded": True, "m_Position": {"serializedVersion": "2", "x": x, "y": y, "width": 200.0, "height": 120.0}},
         "m_Slots": [{"m_Id": s["m_ObjectId"]} for s in slots], "synonyms": [], "m_Precision": 0,
         "m_PreviewExpanded": False, "m_DismissedVersion": 0, "m_PreviewMode": 0,
         "m_CustomColors": {"m_SerializableColors": []}}
    o.update(extra)
    out.append(o)
    return o


props, cat_children = [], []


def prop_common(name, ref):
    return {"m_Guid": {"m_GuidSerialized": str(uuid.uuid4())}, "m_Name": name, "m_DefaultRefNameVersion": 1,
            "m_RefNameGeneratedByDisplayName": name, "m_DefaultReferenceName": ref, "m_OverrideReferenceName": "",
            "m_GeneratePropertyBlock": True, "m_UseCustomSlotLabel": False, "m_CustomSlotLabel": "",
            "m_DismissedVersion": 0, "m_Precision": 0, "overrideHLSLDeclaration": False, "hlslDeclarationOverride": 0,
            "m_Hidden": False, "m_PerRendererData": False, "m_customAttributes": []}


def color_prop(name, ref, rgba):
    o = {"m_SGVersion": 3, "m_Type": "UnityEditor.ShaderGraph.Internal.ColorShaderProperty", "m_ObjectId": nid()}
    o.update(prop_common(name, ref))
    o.update({"m_Value": dict(zip("rgba", rgba)), "isMainColor": False, "m_ColorMode": 1})
    out.append(o); props.append(o)
    return o


def float_prop(name, ref, v, lo, hi):
    o = {"m_SGVersion": 1, "m_Type": "UnityEditor.ShaderGraph.Internal.Vector1ShaderProperty", "m_ObjectId": nid()}
    o.update(prop_common(name, ref))
    o.update({"m_Value": v, "m_FloatType": 1, "m_RangeValues": {"x": lo, "y": hi}, "m_SliderType": 0, "m_SliderPower": 3.0,
              "m_EnumType": 0, "m_CSharpEnumString": "", "m_EnumNames": ["Default"], "m_EnumValues": [0]})
    out.append(o); props.append(o)
    return o


def prop_node(p, x, y):
    kind = "Vector4MaterialSlot" if "Color" in p["m_Type"] else "Vector1MaterialSlot"
    s = slot(kind, 0, p["m_Name"], 1)
    s["m_ShaderOutputName"] = "Out"
    n = node("PropertyNode", "Property", x, y, [s], m_Property={"m_Id": p["m_ObjectId"]})
    return n, s


edges = []


def link(n_out, s_out, n_in, s_in):
    edges.append({"m_OutputSlot": {"m_Node": {"m_Id": n_out["m_ObjectId"]}, "m_SlotId": s_out["m_Id"]},
                  "m_InputSlot": {"m_Node": {"m_Id": n_in["m_ObjectId"]}, "m_SlotId": s_in["m_Id"]}})


cBase = color_prop("Base Color", "_ColorBase", [1.0, 0.42, 0.08, 1.0])
cTip = color_prop("Tip Color", "_ColorTip", [1.0, 0.86, 0.32, 1.0])
fInt = float_prop("Intensity", "_Intensity", 1.6, 0.0, 8.0)
fSway = float_prop("Sway", "_Sway", 0.035, 0.0, 0.3)
fSpeed = float_prop("Speed", "_Speed", 1.0, 0.0, 4.0)
fHeight = float_prop("Flame Height", "_FlameHeight", 0.41, 0.01, 4.0)

# Position (object space)
pos_out = slot("Vector3MaterialSlot", 0, "Out", 1)
pos = node("PositionNode", "Position", -900.0, 0.0, [pos_out], ver=1, m_Space=0, m_PositionSource=0)

SEED = ("float3 o = UNITY_MATRIX_M._m03_m13_m23;\n"
        "float seed = frac(sin(dot(o.xz + o.y, float2(12.9898, 78.233))) * 43758.5453) * 37.0;\n"
        "float t = _TimeParameters.x * Speed + seed;\n"
        "float h = saturate(Pos.y / max(Height, 0.001));\n")

vbody = SEED + (
    "float sx = sin(t * 3.1 + h * 2.2) + 0.5 * sin(t * 5.7 + 1.7);\n"
    "float sz = sin(t * 2.4 + 0.8 + h * 1.6) + 0.5 * sin(t * 4.3 + 2.9);\n"
    "float stretch = 1.0 + 0.13 * sin(t * 4.7) + 0.06 * sin(t * 8.3 + 1.3);\n"
    "float squash = 1.0 - 0.06 * sin(t * 4.7);\n"
    "float k = Sway * h * h;\n"
    "Out = float3(Pos.x * squash + sx * k, Pos.y * stretch, Pos.z * squash + sz * k);")
cbody = SEED + (
    "float pulse = 0.5 + 0.5 * sin(t * 6.3) * (0.65 + 0.35 * sin(t * 2.3 + 1.1));\n"
    "float g = saturate((1.0 - h) * 0.7 + pulse * 0.45);\n"
    "Out = lerp(A.rgb, B.rgb, g) * Intensity * (0.85 + 0.3 * pulse);")


def custom(name, ins, body, x, y):
    slots, n_slots = {}, []
    for i, (nm, kind) in enumerate(ins):
        s = slot(kind, i, nm, 0, value=1.0 if kind == "Vector1MaterialSlot" else None)
        slots[nm] = s; n_slots.append(s)
    o = slot("Vector3MaterialSlot", len(ins), "Out", 1)
    slots["Out"] = o; n_slots.append(o)
    n = node("CustomFunctionNode", name + " (Custom Function)", x, y, n_slots, ver=1,
             m_SourceType=1, m_FunctionName=name, m_FunctionSource="", m_FunctionSourceUsePragmas=True, m_FunctionBody=body)
    n["synonyms"] = ["code", "HLSL"]
    return n, slots


V3, V1, V4 = "Vector3MaterialSlot", "Vector1MaterialSlot", "Vector4MaterialSlot"
vfn, vs = custom("FlameVertex", [("Pos", V3), ("Sway", V1), ("Speed", V1), ("Height", V1)], vbody, -500.0, -150.0)
cfn, cs = custom("FlameColor", [("Pos", V3), ("A", V4), ("B", V4), ("Intensity", V1), ("Speed", V1), ("Height", V1)], cbody, -500.0, 250.0)

link(pos, pos_out, vfn, vs["Pos"])
link(pos, pos_out, cfn, cs["Pos"])
for p, targets in ((fSway, [(vfn, vs["Sway"])]), (fSpeed, [(vfn, vs["Speed"]), (cfn, cs["Speed"])]),
                   (fHeight, [(vfn, vs["Height"]), (cfn, cs["Height"])]), (cBase, [(cfn, cs["A"])]),
                   (cTip, [(cfn, cs["B"])]), (fInt, [(cfn, cs["Intensity"])])):
    pn, ps = prop_node(p, -800.0, 100.0 * len(edges))
    for (n, s) in targets:
        link(pn, ps, n, s)

pos_block = blocks["VertexDescription.Position"]
link(vfn, vs["Out"], pos_block, by[pos_block["m_Slots"][0]["m_Id"]])
col_block = blocks["SurfaceDescription.BaseColor"]
link(cfn, cs["Out"], col_block, by[col_block["m_Slots"][0]["m_Id"]])

cat = {"m_SGVersion": 0, "m_Type": "UnityEditor.ShaderGraph.CategoryData", "m_ObjectId": nid(), "m_Name": "",
       "m_ChildObjectList": [{"m_Id": p["m_ObjectId"]} for p in props]}
out.append(cat)

graph["m_Properties"] = [{"m_Id": p["m_ObjectId"]} for p in props]
graph["m_CategoryData"] = [{"m_Id": cat["m_ObjectId"]}]
block_ids = {b["m_Id"] for ctx in ("m_VertexContext", "m_FragmentContext") for b in graph[ctx]["m_Blocks"]}
graph["m_Nodes"] = [{"m_Id": o["m_ObjectId"]} for o in out
                    if o["m_Type"].endswith("Node") and o["m_Type"] != "UnityEditor.ShaderGraph.BlockNode" or o["m_ObjectId"] in block_ids]
graph["m_Edges"] = edges

dst = os.path.join(ROOT, "Assets/Shaders/Fire/FireFlame.shadergraph")
os.makedirs(os.path.dirname(dst), exist_ok=True)
with open(dst, "w", encoding="utf-8", newline="\n") as f:
    f.write("\n\n".join(json.dumps(o, indent=4) for o in out) + "\n\n")
print("wrote", dst, len(out), "objects,", len(edges), "edges")
