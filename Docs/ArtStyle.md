# Traitor in the Castle — Art Style Guide

All new assets must follow this guide.

## Look
- Cute, chunky, stylized **low-poly medieval** — a cozy mobile party game, not realistic.
- Soft bevelled edges; slightly uneven, rounded stone blocks.
- Simple, bold silhouettes that read clearly from a **top-down camera**.
- No detailed textures: **flat colors** sampled from one shared **palette texture** (small color-swatch atlas) so everything batches well on mobile.

## Palette (shared atlas `CastlePalette.png`)
| Swatch | Use |
|---|---|
| Warm grey stone | walls, floors, pillars, well |
| Darker grey trim | wall caps, arches, plinths |
| Warm brown wood | planks, torch handles, roofs, beams |
| Iron dark grey | brackets, bands, crank, chains |
| Gold accents | trims, highlights, important props |
| Mossy green | moss, plants, accents |
| Red banner cloth | banners, cloth |
| Blue banner cloth | banners, cloth |
| Warm orange fire | flames, embers, emissive |

UVs are collapsed onto the centre of the matching swatch — one material per kit.

## Technical rules
- 1 unit = 1 m. Modular grid = **4 m**.
- Pivots: bottom-center for props; **bottom-left edge** for walls/floors so they snap on the 4 m grid.
- Triangle budget: **< 2,000 tris** per piece (hero pieces like the well: < 4,000).
- Apply all transforms, clean (outward) normals, no hidden or duplicate geometry.
- FBX export: Y up, -Z forward, apply scale, apply modifiers, no cameras/lights.
- Unity: URP Lit, palette texture only (no normal/mask maps unless needed). Architecture is **static** for baked lighting.
- Effects that animate (flames, water) are **separate meshes** so Unity can animate them / swap materials.

- Moss: small irregular muted-olive patches on some bottom stones only — never whole blocks.

## Source files
- Blender: `E:\UnityProjects\Art\CastleKit.blend`, rebuilt by `E:\UnityProjects\Art\castlekit_build.py`
  (in Blender: `exec(open(r"E:\UnityProjects\Art\castlekit_build.py").read()); build_all()`).
- Export: one FBX per piece, Y up / -Z forward, apply scale, mesh rotated 180° about Z at export so that in
  Unity walls run along +X and floors cover +X/+Z (the torch is not rotated: its flame points out along +Z).
- Unity models: `Assets/Models/<Kit>/`, prefabs: `Assets/Prefabs/<Kit>/`, palette: `Assets/Textures/CastlePalette.png`,
  material: `Assets/Materials/CastleKit.mat`. Import/prefab setup: `AgentScripts/CastleKitSetup.cs`.

## Castle kit (step 1)
| Piece | Size | Notes |
|---|---|---|
| Wall_Straight / Wall_Short | 4 m / 2 m × 3.5 m × 0.6 m | pivot bottom-left, centred on the grid line |
| Wall_Corner | two 4 m arms (+X, +Z) | corner post at the pivot |
| Wall_Doorway | 4 m, 2 × 2.6 m arch | |
| Wall_Window | 4 m, small arched window | |
| Wall_Archway_Wide | 6 m wide, 4.2 m tall, 4 × 3 m opening | big entrances (Gatehouse, Great Hall doors) |
| Gate_Portcullis | 3.9 × 3 m | fits Wall_Archway_Wide, pivot bottom-centre |
| Floor_Stone / Floor_Wood | 4 × 4 m | top at y = 0 |
| Pillar_Stone | 3.5 m | |
| Torch_Sconce | | iron bracket + nested `Fire` prefab |
| Well_Courtyard | Ø 3.3 m | hero piece, water at y = 0.68 (secret passage) |

## Fire (reusable)
`Assets/Prefabs/FX/Fire.prefab` = `TorchSconce` + shader-animated flame (`TITC/FireFlame` Shader Graph,
`Assets/Materials/FX_FireFlame.mat`: vertex sway/stretch + orange→yellow pulse, per-object time offset hashed
from world position, so no per-renderer data and SRP-batcher friendly) + ≤8 ember particles (only within
`LightingScenarios.emberRange` = 10 m, night) + a baked night light. Night realtime pool lights flicker with
`TorchFlicker`. Drop the prefab on lamp posts, braziers, lanterns or the fireplace and scale it.

## Whole castle (step 2)
- Every room and corridor is built from the kit by `BuildCastle.BuildKit` (grid wall runs → pieces):
  `Wall_Corner` where both runs fit its 4 m arms, otherwise `Wall_CornerPost`; `Wall_Window` on every
  third straight piece of room walls (not the Dungeon, never on a torch); corridor-to-room gaps get
  `Wall_Doorway` (4 m), `Wall_Archway_Wide` (6 m) or archway + short walls (8 m, Great Hall main doors).
- Floors: `Floor_Wood` in the Library, on the Great Hall dais and in the Stables hay loft; `Floor_Stone`
  elsewhere; the Herb Garden keeps its grass. Dungeon walls/floors use `CastleKit_Dark.mat`.
- Mobile: each wall run and each region's floor is merged into one mesh asset
  (`Assets/Models/CastleKit/Combined`, Git LFS) with generated lightmap UVs and one simple box collider;
  corners/doorways/sconces are static-batched prefab instances; static batching is on for Android/iOS/PC;
  all flames are GPU-instanced by `FlameInstancer` (one draw call).
- Day lighting: roofed rooms get baked Day-only fill lights (`BuildDayFill`); the Gatehouse has a lattice roof
  and a weaker fill so it reads by day but stays darker than the Courtyard.
