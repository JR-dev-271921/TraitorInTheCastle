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

## Sallet Knight (characters)
- Source: `E:\UnityProjects\Art\SalletKnight.blend`, rebuilt by `E:\UnityProjects\Art\salletknight_build.py`
  (in Blender: `exec(open(r"E:\UnityProjects\Art\salletknight_build.py").read()); build_all(); export_unity()`).
  Lineup render: `E:\UnityProjects\Art\SalletKnight_lineup.png`.
- Chibi knight, 1.48 m to the helmet top in Blender (scaled ×1.3 in the prefab). The sallet is tipped back 16° so the
  glowing eyes read from eye level down to ~40°. Base mesh 2,580 tris; each cosmetic < 600 tris.
- One 64×64 palette atlas `Assets/Textures/KnightPalette.png` (imported linear, point, no mips). Alpha encodes the swatch:
  1 = colour, 0.5 = emissive (eyes, lantern, KO stars), 0 = player tint (`lerp(PlayerColour·G, white, R)`: base,
  darker back side, lighter ridge). A knight and all its cosmetics share one material instance → one batch.
- Shader `TITC/Knight`: soft toon lighting (SH + main + Forward+ additional lights), inverted-hull outline
  #14112a, ~3 px at 1080p, extruded along smoothed normals baked into the tangents at import
  (`Assets/Scripts/Editor/KnightImportPostprocessor.cs`).
- Rig: Root, Hips, Spine, Head, Plume, Arm/Hand L/R, Leg L/R, Stars (every part rigidly weighted to one bone).
  Sockets: `Socket_Head`, `Socket_Body`, `Socket_FootL/R`, `Socket_HandL/R`. Cosmetic meshes have their origin at
  their socket; `CosmeticLibrary.asset` stores each part's socket-relative transform.
- Clips (looping, 24 fps): Idle, Walk, Run, DoTask, KnockedOut (lying, stars), Wave, Cheer, Tremble, SitOnThrone
  (body bottom at y = 0: place the root on the seat). `BindPose` is export-only.
- Cosmetics: helmets (Triple Plume, Horns, Crown, Kettle Hat; any helmet hides the plume), tops (Crest Tabard,
  Chainmail, Royal Cape), bottoms (Leather Boots, Gold Greaves), items (Wooden Sword, Round Shield, Lantern, Banner).
- Unity: `Assets/Prefabs/Characters/SalletKnight.prefab` (`CharacterCustomizer` = colour + slots, `KnightAnimator` =
  state from the Character / overrides). Setup: `AgentScripts/KnightSetup.cs` (`Assets`, then `ApplyToScene`).

## UI (candy style)
- References: `Doc/Reference/Home.png`, `Doc/Reference/Lobby.png`. Canvas: CanvasScaler 2400×1080, **Expand**
  (reference mock-up pixels × 1.2); interactive UI lives under a `SafeArea`. Verified at 2400×1080 and 1600×720.
- Font: **Lilita One** (OFL, `Assets/Fonts`), TMP SDF asset `Resources/UI/LilitaOne SDF`; material
  `LilitaOne Outline` = white face, #14112a stroke, solid drop shadow below; `LilitaOne Plain` for ink text.
- One sprite atlas `Resources/UI/UIAtlas.png` (generated by `AgentScripts/BuildUIAssets.cs`): 9-sliced RR (38 px corners),
  RRFill (darker inner bottom edge), Gloss, Circle/CircleFill/GlossRound, RR16, Ribbon, Glow, Cloud and ~30 icons
  drawn from SDF shapes with a 7 px navy outline (`icon_*`, incl. `helmet_fill` + `helmet_face` knight portraits).
- Candy buttons (`Candy.Button`, `CandyButton`): 7 px #14112a border, vertical gradient (`UIGradient`) — gold
  #FFE88E→#FFC83D→#F2A922, blue #7AB3FF→#2E7BF0, green #7AF0A6→#31C26B, red #FF7A85→#E8343F, navy #6A5FB8→#3A2F80 —
  gloss on the top third, 10 px solid navy shadow; pressed = face moves down 8 px, shadow shrinks to 2 px.
- Pills: translucent navy, thick outline, big icon left, small green "+" right. Cards: outline + solid shadow + gradient
  (purple Season Pass, navy Quests/panels). Ribbons: red with swallow-tail ends.
- Screens: `Home.unity` (built by `AgentScripts/BuildHome.cs`; `HomeScreen` builds Home + Lobby UI) → Castle.
  In-game HUD / chore window / meeting / results: `GameUI`. Host rules persist in `MatchSettings`, the player's
  look in `PlayerProfile`.

## Victory Ceremony (Milestone 3)
- Scene `Assets/Scenes/ThroneRoom.unity`, built by `AgentScripts/BuildThroneRoom.cs` (`BuildThroneRoom.All`: sounds, icons,
  judgments + timelines, scene; `BuildThroneRoom.Scene` rebuilds only the scene). `GameManager.EndGame` fills `CeremonyData`
  (every knight's look, side and MVP stats), shows VICTORY/DEFEAT for 2.6 s and loads the Throne Room; with
  **Settings → Skip Victory Ceremony** (Home gear, `GameSettings.SkipCeremony`) it goes straight to the results (`ResultsScreen`).
- Sets: the throne hall is castle kit (stone walls ×2 rows, pillars, `Torch_Sconce` + realtime point lights, floor tiles),
  procedural toon dais / throne / red carpet / banners (TITC/Knight + FlatTint, merged per material). Outdoor sets for the
  judgments that leave the hall: castle wall + moat + courtyard (x ≈ 100), river + waterfall + pool (x ≈ 200), bear pit
  (x ≈ -60), Royal Galleon (x ≈ 300), dungeon darkness (y = -40). No baked lighting.
- Flow (`CeremonyDirector`): Timeline `Ceremony.playable` (Doors 2 s → Walk of Doom 5 s → Crown 3 s) → PASS JUDGMENT (10 s
  ring; cards or WHEEL OF FATE; timer out = wheel; bot King picks after 2-4 s, 30 % via the wheel) while losers plead /
  blame / quick-chat → "THE KING HAS SPOKEN!" → the judgment's Timeline → results (MVP, XP, coins, PLAY AGAIN / LOBBY).
- Who sits on the throne: Traitors win → the Traitor with most knockouts (other Traitors = advisors beside the throne);
  loyal win → MVP (score = chores + correct votes + sabotages fixed + bodies reported; tie-break = chores finished first),
  other winners = royal guards; the Traitors are dragged in by chains. 2 Traitors play with 8 knights, 3 with 10
  (`GameManager` clones extra bots).
- Judgments: `Resources/Ceremony/Judgments/*.asset` (`JudgmentDefinition`: id, name, icon, description, tier, price
  placeholder, map restriction, Timeline, `SoundSet`), listed in `Resources/Ceremony/JudgmentLibrary.asset`. Each Timeline =
  a `CeremonyActTrack` clip (code-animated act, evaluated from the clip time, see `Scripts/Ceremony/Acts`) + a
  `CinemachineTrack` (CamA/B/C, exposed names bound at runtime). The act's `Shots` list is the single source for the cuts.
  **Add a judgment:** write a `CeremonyAct`, register it in `CeremonyActs.Create`, add a row to `BuildThroneRoom.Defs`
  (+ an icon in `IconDefs`), run the builder.
- All punishments are cartoon slapstick: falls into darkness, splats (food chunks, never soft red blobs), splashes, dust-cloud
  fights, cut-aways (the Executioner is a shadow play + "CHOP!" + crows, then bandages); no blood, no gore, no hanging.
- Placeholder props are primitives (`Props`: one toon material per colour, outline-baked meshes, cached per act and reused).
  Particles are 6 pooled systems fed with `Emit` (`CeremonyFX`). At most 10 animated knights (`CeremonyDirector.Budget`
  hides guards/advisors while extras such as peasants, jesters or the executioner are on stage).
- Ownership: Free judgments for everyone; Paid/Legendary are locked shop placeholders for the player ("Unlock in Shop");
  bots own a stable pseudo-random set. Walk the Plank is restricted to the `RoyalGalleon` map.
- Debug menu (Editor / development builds only): DEBUG button in the Throne Room → scenarios (Traitors/loyal win with
  1-3 Traitors, bot King), skip intro, unlock all, play any judgment.
- Icons: `Resources/Ceremony/JudgmentIcons.png` (same SDF style as the UI atlas).

### Placeholder sounds (all need real audio)
All 71 clips in `Assets/Audio/Ceremony` are synthesised placeholders (sine/saw/noise) written by the builder; swap the
clips in the `SoundSet` assets (`Assets/Ceremony/Sounds`) keeping the keys:
- Ceremony: `drum`, `drumroll` (loop), `drumroll_short`, `door_burst`, `torch_whoomp`, `whoosh_slow` (slow-motion walk),
  `chatter` (teeth), `sit_thud`, `whistle_down`, `fanfare` (crown trumpets), `ting`, `gloat`, `cheer` (crowd), `crowd_ooh`,
  `gong`, `plead`, `blame`, `chat_pop`, `card_pick`, `locked`, `tick`, `click` (wheel), `wheel_start`, `ding`.
- Judgments: `scream` (cartoon), `thud`, `splat`, `splash`, `boing`, `snap`, `bonk`, `creak`, `stretch`, `clang`, `slam`,
  `rattle` (loop), `dizzy` (loop), `squeak` (rats), `lever`, `trapdoor`, `throw`, `laugh_king`, `giggle`, `heave`, `chop`,
  `thunk`, `crows`, `growl`, `roar_small`, `roar` (dragon), `snore`, `fight` (loop), `hmph`, `glub`, `bloop`, `spit`, `ptoo`,
  `fish_flop`, `burp`, `gasp`, `wind` (loop), `waterfall` (loop), `waves` (loop), `shark` (loop), `wings_far`, `wing_flap`,
  `poof`, `catapult`, `doom_drum`, `jester_bells`, `whoosh`.

## Art pass: concept-sheet props (in progress)
- Checklist and statuses: `Docs/PropList.md`. Review images: `Docs/ArtReview/batchN_compare.png` (concept sheet left, Blender
  cards right; the yellow figure is the in-game Sallet Knight, 1.92 m) and `batchN_unity.png` (the prefabs in Unity).
- Blender (5.3, headless): `E:\UnityProjects\Art\Props\` holds `props_lib.py` (texture painter, bevelled parts, trim UVs,
  LODs, FBX export), `batchN_*.py` (one builder per batch) and `BatchN_*.blend`. Run:
  `E:\Blender\blender.exe --background --factory-startup --python E:\UnityProjects\Art\Props\batch1_architecture.py`.
- Detail lives in textures. They are hand-painted-looking and generated with numpy in Blender: rounded stones with light
  mortar, a soft top light, AO in the seams, top-edge highlights, cracks, drooping moss, wood grain, worn iron and
  rivets, roof scallops. Per-object contact AO comes from Unity's baked lighting.
- **Architecture trim sheet** `Assets/Textures/Props/Arch_Trim_Albedo/Emission.png` (1024²). Bands from the bottom: wall stone
  (0-384 px = 3.1 m, U = 8 m per tile, absolute height so courses line up between pieces), cap/carved trim, moss band,
  wood, iron (left half) + brick (right half), roof tiles, then 2 m floor squares (flagstone, planks, cobble,
  terracotta), carpet, plain/stained glass and colour swatches. Strips tile along U only (wrap U = Repeat, V = Clamp).
  The emission map lights glass and fire swatches.
- Pieces are built from chunky bevelled boxes, cylinders and extruded outlines (bevel 2-4 cm), with merlon/cap jitter for
  wonky lines and moss on tops. Budgets: walls < 300 tris, small props < 600, medium < 1,500, hero < 3,000.
  LOD1 ≈ 40 % (decimated), LOD2 ≈ 15 % for big pieces. Mesh names `_LOD0/_LOD1/_LOD2` make Unity build the LOD Group.
- Pivots: walls/floors bottom-left (walls run +X, front faces -Z, floors cover +X/+Z with the top at y = 0), props
  bottom-centre. Movable parts are separate child objects pivoted on their hinge (`_DoorL/_DoorR`, `_Leaf`, `_GateL/_GateR`,
  `_Portcullis`, the whole drawbridge). `FlameSocket` / `SmokeSocket` empties mark where the Fire prefab and smoke go.
- Unity (`AgentScripts/PropSetup.cs`): URP Lit material per atlas (`Assets/Materials/Props/M_ArchTrim.mat`, GPU
  instancing, no specular/reflections), ASTC 6x6 on mobile, mesh compression Medium, Read/Write off, lightmap UVs,
  prefabs in `Assets/Prefabs/Props/<Batch>/` with LOD transitions, box/capsule colliders (openings get piers + lintel),
  static flags except movable parts. Review scene: `Assets/Scenes/Dev/PropReview.unity` (`AgentScripts/PropReview.cs`).
- **Knight scale (art pass): the Sallet Knight is 1.1 m** to the helmet top (prefab model scale 0.743), matching the 1 m
  knight of the concept sheets. Castle characters: CharacterController / nav agent height 1.15 m, radius 0.3; name tags
  at 1.55 m; follow camera offset (0, 5.8, -6.8). Staged scenes built around the old 1.92 m knight (Home, Lobby, Throne
  Room ceremony) enlarge only the visual model with `KnightSize.Enlarge`.
- **Prop shader `TITC/ToonProp`** (`Assets/Shaders/ToonProp.shader`): the knight's toon ramp + #14112a inverted-hull
  outline (smoothed normals baked into tangents by `PropImportPostprocessor`), sRGB atlas where alpha 0.5 marks glowing
  swatches (glass, fire, candles), baked lightmaps (Day/Night scenarios), main-light shadows when the tier allows,
  ShadowCaster + Meta passes. Materials: `M_ArchTrim` (outline), `M_ArchTrim_Flat` (floors, carpets: no seams),
  `M_ArchTrim_Dark`/`_FlatDark` (dungeon), `M_Props` / `M_Props_Flat` (shared 2048 prop atlas for Batches 2-6).
- **Castle** (`AgentScripts/BuildCastle.cs`): `KitMap` maps the old kit names onto the art-pass architecture (battlement
  walls, 4/3-scaled corner, doorways, Great Hall archway for wide gates, windows / stained glass in the Chapel and Great
  Hall, pillars for corner posts, torch sconces facing out of the wall); floors are 2 m tiles per room (terracotta Kitchen,
  cobble Courtyard/Gatehouse, planks Library/Stables loft, flagstone elsewhere), merged per region using LOD1;
  walls merged per run using LOD0. `BuildProps` dresses every room with the batch prefabs along walls and in corners,
  keeping doorways, paths and task-station stand points clear; task stations, VisualTasks (chapel bells, watchtower
  banner), the Great Bell, the throne and the secret passages (bookshelf, hidden doors, pond, well) use the new models.
- **Living details**: `Critter` (transform-only animation, sleeps off-screen): chickens wander the Courtyard, horses idle
  in the Stables, ducks paddle on the moat, birds perch on walls and the watchtower, a cat and a dog idle.
- **Quality tiers** (`QualityTier`, `AgentScripts/QualitySetup.cs`): Low / Medium / High quality levels with their own URP
  assets (`Low_RPAsset`: no realtime shadows, render scale 0.7, 2 per-object lights; Medium: hard shadows 25 m, scale
  0.8; High: soft shadows, scale 1), LOD bias 0.55 / 1.0 / 1.6, half-res textures on Low, half the critters on Low,
  30 fps on Low, 60 fps on Medium/High. Auto-picked from device RAM on first launch; Home → Settings → Graphics.

## Art pass 2 (feedback: outdoor floors, density, live map)
- **Seamless floors.** Every floor is now one world-space-UV mesh per region with a tileable painted texture
  (`Assets/Textures/Ground/Ground_*.png`, made by `Art/Props/ground_textures.py` with Blender's bundled Python):
  Cobble (Courtyard, Gatehouse, Gate Passage, 3 m repeat), Grass (Herb Garden, 4 m), Dirt (Stables, 2.5 m),
  Planks (Library, 4 m), Terracotta (Kitchen, 3 m), Flagstone (everything else, 4 m; Dungeon uses a darker tint).
  No more 2 m tile seams. Materials `M_Ground_*` (ToonProp, no outline pass).
- **Dressing pass** (`BuildCastle.DressRooms`): after the hand-placed props it fills wall frontage (room palettes,
  facing into the room), corners, wall decor (banners / shields / tapestries), furniture islands with satellites in
  the open floor, rugs, and small ground detail. Keeps doorways, stations + stand points, passage exits, torches
  and the doorway-to-centre walking lanes clear; fixed seed, so rebuilds are identical. Palettes live in `Palettes`.
- **Camera** follow offset (0, 5.6, -4.4): ~52° pitch, 7.1 m — tighter and more top-down.
- **Live map** (`Assets/Scripts/UI/MiniMap.cs`): HUD top-right schematic of all `Room` areas, current room
  highlighted, your dot, markers on your unfinished chores; other knights are never shown. Tap = big labelled map.
  The role badge moved under the chores list.

## Lush-stylized pass (trees, grass, water)
- **Water** `TITC/ToonWater` (Assets/Shaders): vertex waves, two scrolling ripple layers (`Assets/Textures/Water/Water_Ripples.png`,
  from `Art/Props/water_textures.py`), shallow→deep colour + lapping foam from a *shore map* baked from the castle layout
  (`MoatShore.asset`, no depth texture needed on any tier), toon sun/moon glint. Moat = culled 25 m chunks around the castle +
  the far plane; pond / well = ellipse discs with rim foam (`BuildCastle.BuildWater`).
- **Foliage** Batch 7 (`Art/Props/batch7_foliage.py` → `LT_TreeOak/TreeRound/TreePine/Bush/BushFlower/Hedge`): branching trunks,
  leaf-clump cores + alpha-cut painted leaf cards (`Atlas_Foliage.png`), spherical canopy normals, vertex colours R sway / G height /
  B card. `TITC/ToonFoliage`: wind sway + leaf flutter, back-light glow, probe-lit (never lightmapped). BuildCastle swaps the old
  CY_ trees/bushes/hedges for these (`FoliageSwap`).
- **Grass** `TITC/ToonGrass` (`BuildCastle.BuildGrass`): ~17k blades (3 tris) in 8 m chunks — whole Herb Garden, Courtyard wall
  bands and tree patches; wind gusts, bends away from the 8 nearest knights (`GrassInteraction`), distance fade, tier density
  (Low 40 % / Medium 75 % / High 100 %, `QualityTier.GrassDensity`).
- **High tier** now: shadows 22 m / 1 cascade (2048), no SSAO, no point-light shadows, no depth/opaque textures (they had
  tripled the draw calls).
