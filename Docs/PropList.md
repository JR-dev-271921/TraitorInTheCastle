# Prop List: Art Pass

Status: `todo`, `modeled` (built in Blender, compare image saved), `prefab ready` (FBX + prefab, not placed), or `in-game` (placed in the castle by AgentScripts/BuildCastle.cs).
Sizes come from the concept sheets (W × D × H, metres). Budgets are triangles for LOD0. Every prop gets an LOD1 at
about 40 %, and big pieces also get an LOD2.

## Reference images (Doc/Reference/)
| Image | Contents |
|---|---|
| `props/Sheet 1 HQ · Castle Architecture Kit (enhanced).png` | 26 architecture pieces + materials + modelling notes (**used for Batch 1**) |
| `props/Sheet 1 · Castle Architecture Kit.png` | Older Sheet 1. Same pieces, but the stone and wooden stairs differ (HQ version wins) |
| `props/Sheet 2 · Courtyard.png` | 14 courtyard props |
| `props/Sheet 3 · Great Hall.png` | 13 Great Hall props |
| `props/Sheet 4 · Kitchen.png` | 14 kitchen props |
| `props/Component · Sallet Knight.png` | Character component (scale reference, 1 m knight) |
| `Base_character_design.png`, `Home.png`, `Lobby.png` | Character and UI style |

**Missing sheets.** There are no concept sheets for the Library, Treasury, Forge, Armoury, Dungeon, Chapel,
Herb Garden, Stables, Gatehouse or Watchtower, or for the living details. Batches 4-6 below are a **proposal**
built from the game's rooms and tasks, in the same style. Please confirm them or add sheets before those batches.

## Room key
Courtyard (CY), Great Hall (GH), Kitchen (KI), Library (LI), Treasury (TR), Forge (FO), Armoury (AR), Dungeon (DU),
Chapel (CH), Herb Garden (HG), Stables (ST), Gatehouse (GA), Watchtower (WT), corridors (CO), Throne Room ceremony (TRC).

## Batch 1: Architecture kit (Sheet 1 HQ). Shared 1024 trim sheet
| # | Prop | Size W×D×H | Rooms | Budget | Status |
|---|---|---|---|---|---|
| 01 | Stone Wall + Battlements | 4 × 1 × 3.1 | all outer walls | < 300 | in-game |
| 02 | Wall Corner | 3 × 3 × 3.1 | all | < 300 | in-game |
| 03 | Wall with Doorway Arch | 4 × 1 × 3 | all room doors | < 300 | in-game |
| 04 | Great Hall Archway (doors + banners) | 6 × 1.2 × 5 | GH, CY | < 1,500 | in-game |
| 05 | Wall with Arched Window | 3 × 0.8 × 3 | all | < 300 | in-game |
| 06 | Wall with Stained Glass | 3 × 0.8 × 3 | CH, GH | < 300 | in-game |
| 07 | Round Tower + Cone Roof | 4 × 4 × 11 | castle corners, WT | < 2,000 | prefab ready (no slot in the current castle layout) |
| 08 | Square Tower | 3.5 × 3.5 × 7.8 | castle corners | < 1,500 | prefab ready (no slot in the current castle layout) |
| 09 | Gatehouse + Portcullis | 7 × 4 × 6 | GA | < 3,000 | prefab ready (no slot in the current castle layout) |
| 10 | Wooden Drawbridge | 3 × 6 × 0.4 | GA / moat | < 600 | prefab ready (no slot in the current castle layout) |
| 11 | Stone Stairs | 3 × 2 × 1.5 | CY, GH dais, wall walks | < 300 | prefab ready (no slot in the current castle layout) |
| 12 | Wooden Stairs | 3 × 1.5 × 2.2 | ST loft, LI | < 600 | prefab ready (no slot in the current castle layout) |
| 13 | Spiral Staircase | 2.5 × 2.5 × 4 | WT, towers | < 1,500 | in-game |
| 14 | Wall-Walk + Railing | 4 × 1.5 × 2.1 | CY battlements | < 600 | prefab ready (no slot in the current castle layout) |
| 15 | Stone Floor Tile | 2 × 2 × 0.2 | GH, CH, CO | < 100 | in-game |
| 16 | Wooden Plank Floor | 2 × 2 × 0.15 | LI, ST loft, GH dais | < 100 | in-game |
| 17 | Cobblestone Tile | 2 × 2 × 0.2 | CY, GA | < 100 | in-game |
| 18 | Terracotta Kitchen Tile | 2 × 2 × 0.15 | KI | < 100 | in-game |
| 19 | Red Carpet Runner | 1.5 × 4 × 0.05 | GH, TRC | < 100 | prefab ready (no slot in the current castle layout) |
| 20 | Stone Pillar | 1.1 × 1.1 × 3.9 | GH, CH, LI | < 300 | in-game |
| 21 | Wooden Support Beam | 2.6 × 0.4 × 3.35 | KI, ST, FO | < 300 | prefab ready (no slot in the current castle layout) |
| 22 | Wooden Door (closed / open) | 1.2 × 0.15 × 2.2 | room doors | < 300 | prefab ready (no slot in the current castle layout) |
| 23 | Iron Gate | 2.5 × 0.3 × 3.5 | DU, TR | < 600 | in-game |
| 24 | Wall Torch Sconce (lit / unlit) | 0.5 × 0.4 × 0.7 | all (Fire setup) | < 300 | in-game |
| 25 | Roof Tiles | 3 × 2 × 2.2 | KI, ST, GA, towers | < 300 | prefab ready (no slot in the current castle layout) |
| 26 | Chimney + Smoke | 1 × 1 × 3 | KI, FO | < 300 | prefab ready (no slot in the current castle layout) |

## Batch 2: Courtyard + nature (Sheet 2, plus nature props not on the sheet). Shared atlas `Atlas_Props` (2048, Batches 2-6)
| # | Prop | Size W×D×H | Rooms | Budget | Status |
|---|---|---|---|---|---|
| 01 | Stone Well (hero, secret passage) | 2.4 × 2.4 × 3.2 | CY | < 3,000 | in-game |
| 02 | Hay Cart | 2.8 × 1.2 × 1.6 | CY, ST | < 1,500 | in-game |
| 03 | Market Stall (fruit) | 2.6 × 1.4 × 2.6 | CY | < 1,500 | in-game |
| 04 | Fruit Crates | 1.6 × 1 × 0.8 | CY, KI | < 600 | in-game |
| 05 | Flower Pots | 1.4 × 0.6 × 1 | CY, HG | < 600 | in-game |
| 06 | Flower Bed + Stone Border | 2 × 1 × 0.8 | CY, HG | < 600 | in-game |
| 07 | Knight Statue | 1.2 × 1.2 × 3 | CY | < 1,500 | in-game |
| 08 | Lamp Post + Lantern (Fire setup) | 0.8 × 0.6 × 3 | CY, CO | < 600 | in-game |
| 09 | Wooden Bench | 1.8 × 0.6 × 0.9 | CY | < 600 | in-game |
| 10 | Hitching Post | 2 × 0.3 × 1.1 | CY, ST | < 600 | in-game |
| 11 | Water Trough | 1.8 × 0.7 × 0.7 | CY, ST | < 600 | in-game |
| 12 | Washing Line + Laundry | 3 × 0.3 × 2 | CY | < 600 | in-game |
| 13 | Notice Board + Posters | 1.6 × 0.4 × 2.3 | CY | < 600 | in-game |
| 14 | Chicken Coop | 1.8 × 1.4 × 1.6 | CY | < 1,500 | in-game |
| 15 | Crates (stack) *(no sheet)* | 1 × 1 × 1 | CY, KI, ST | < 300 | in-game |
| 16 | Barrels *(Sheet 4 #07, shared)* | 1.4 × 0.8 × 1 | CY, KI | < 600 | in-game |
| 17 | Haystack *(no sheet)* | 1.5 × 1.5 × 1.2 | CY, ST | < 300 | in-game |
| 18 | Low Stone Wall *(no sheet)* | 3 × 0.5 × 0.8 | CY, HG | < 300 | in-game |
| 19 | Trees (oak, pine), 2 variants *(no sheet)* | 3 × 3 × 5 | CY, HG | < 1,500 | in-game |
| 20 | Hedges, Bushes (3 variants) *(no sheet)* | 2 × 1 × 1.2 | CY, HG | < 300 | in-game |
| 21 | Rocks (3 variants), Grass Tufts (3) *(no sheet)* | 0.3-1.2 | CY, HG | < 150 | in-game |

## Batch 3: Great Hall (Sheet 3) + Kitchen (Sheet 4). Atlases `Atlas_GreatHall`, `Atlas_Kitchen`
| # | Prop | Size W×D×H | Room | Budget | Status |
|---|---|---|---|---|---|
| GH01 | Golden Throne on Dais (hero) | 3 × 2.4 × 3.3 | GH, TRC | < 3,000 | in-game |
| GH02 | Great Bell in Frame (hero, gameplay) | 2.2 × 1 × 3.2 | GH | < 3,000 | in-game |
| GH03 | Long Feast Table (hero) | 4 × 1.2 × 1.3 | GH | < 3,000 | in-game |
| GH04 | Feast Food Platter | 1.6 × 0.8 × 0.5 | GH | < 1,500 | in-game |
| GH05 | Wooden Bench | 3 × 0.5 × 0.55 | GH | < 300 | in-game |
| GH06 | Chandelier + Candles (task station) | 1.8 × 1.8 × 1.45 | GH | < 1,500 | in-game |
| GH07 | Stone Fireplace + Fire | 2.6 × 1 × 2.6 | GH | < 1,500 | in-game |
| GH08 | Tapestry (castle crest) | 2 × 0.1 × 2.6 | GH, TRC | < 300 | in-game |
| GH09 | Red + Blue Banners | 1.6 × 0.1 × 2.4 | GH, all | < 300 | in-game |
| GH10 | Suit of Armor | 0.8 × 0.6 × 2 | GH, AR | < 1,500 | in-game |
| GH11 | Shields on the Wall | 2.2 × 0.1 × 1.3 | GH, AR | < 600 | in-game |
| GH12 | Candelabra (Fire setup) | 0.6 × 0.6 × 1.5 | GH, CH | < 600 | in-game |
| GH13 | Long Red Carpet | 1.5 × 4 × 0.05 | GH | < 100 | in-game |
| KI01 | Cauldron over Fire (hero, task station) | 1.6 × 1.6 × 1.4 | KI | < 3,000 | in-game |
| KI02 | Roasting Spit + Meat | 2.2 × 0.9 × 1.2 | KI | < 1,500 | in-game |
| KI03 | Pots + Pans Rack | 2 × 0.5 × 2.4 | KI | < 600 | in-game |
| KI04 | Sausages + Herbs | 1.6 × 0.3 × 1.8 | KI | < 600 | in-game |
| KI05 | Chopping Block + Cleaver | 0.8 × 0.8 × 1.25 | KI | < 600 | in-game |
| KI06 | Flour Sacks | 1.2 × 1 × 1 | KI | < 600 | in-game |
| KI07 | Barrels (= CY_Barrels, shared) | 1.4 × 0.8 × 1 | KI, CY | < 600 | in-game |
| KI08 | Wine Casks on Cradle | 1.8 × 1 × 1 | KI | < 1,500 | in-game |
| KI09 | Shelves with Clay Crocks | 1.6 × 0.5 × 2 | KI | < 1,500 | in-game |
| KI10 | Bread Oven | 2 × 1.6 × 2.4 | KI | < 1,500 | in-game |
| KI11 | Pie Cooling on Table | 1.2 × 0.8 × 1.3 | KI | < 600 | in-game |
| KI12 | Basket of Vegetables | 1.3 × 0.6 × 0.95 | KI | < 600 | in-game |
| KI13 | Broom | 0.5 × 0.4 × 1.5 | KI, ST | < 300 | in-game |
| KI14 | Wooden Bucket | 0.5 × 0.5 × 0.6 | KI, CY, ST | < 300 | in-game |

## Batch 4: Library + Treasury + Forge + Armoury (designed in the sheet style; no concept sheet)
| Prop | Room | Notes | Budget | Status |
|---|---|---|---|---|
| LI_Bookshelf | LI | 4 shelves of painted books | < 600 | in-game |
| LI_BookshelfSecret | LI | secret passage: the whole shelf swings on its left hinge (`_Door`), lever book | < 600 | prefab ready (the live secret shelves use LI_Bookshelf on a code-driven hinge) |
| LI_ReadingDesk | LI | **task station** Copy the Scroll: scroll, ink, quill, candle | < 600 | in-game |
| LI_Globe, LI_BookPiles, LI_Ladder, LI_CandleStand | LI | | < 600 | in-game |
| TR_CoinPiles, TR_GemSacks, TR_CrownPedestal | TR | | < 600 | in-game |
| TR_ChestClosed, TR_ChestOpen | TR | lid is a hinged part (`_Lid`) | < 300 | in-game |
| TR_CountingTable | TR | **task station** Count the Coins: scales, coin stacks, ledger | < 600 | in-game |
| FO_Anvil, FO_QuenchBarrel, FO_ToolRack, FO_CoalPile | FO | | < 600 | in-game |
| FO_ForgeHearth | FO | **task station** Pump the Bellows: Fire socket, glowing embers, bellows part (`_Bellows`) | < 1,500 | in-game |
| AR_WeaponRack, AR_RoundShields, AR_ArmourStand, AR_TargetDummy | AR | | < 600 | in-game |
| AR_Grindstone | AR | **task station** Sharpen the Sword: spinning wheel part (`_Wheel`) | < 600 | in-game |

## Batch 5: Dungeon + Chapel + Herb Garden + Stables + Gatehouse + Watchtower (designed in the sheet style; no concept sheet)
Reused rather than rebuilt: KI_Bucket, CY_Crates, CY_WaterTrough, CY_Haystack, Arch_Stairs_Spiral, Arch_Wall_StainedGlass, Arch_Gate_Iron.
| Prop | Room | Notes | Budget | Status |
|---|---|---|---|---|
| DU_CellBars | DU | cell door is a hinged part (`_Door`) | < 600 | in-game |
| DU_WallShackles | DU | **task station** Oil the Chains: chains, shackles, oil can | < 1,500 | in-game |
| DU_StrawBed, DU_Bones, DU_Cobweb | DU | | < 300 | in-game |
| DU_CrackedWall | DU | **secret passage**: the cracked slab swings back (`_Door`) | < 300 | prefab ready (the hidden doors use the art-pass wall panel instead) |
| CH_Pew, CH_Altar, CH_Lectern, CH_Statue | CH | | < 600 | in-game |
| CH_BellFrame | CH | **task station** Ring the Chapel Bells: swinging bells part (`_Bells`) + pull rope | < 600 | in-game |
| HG_HerbBed | HG | **task station** Water the Herbs: raised bed + watering can | < 1,500 | in-game |
| HG_Pond | HG | **secret passage** entrance: stone rim, lily pads, reeds | < 1,500 | in-game |
| HG_Fence, HG_Trellis, HG_Beehive, HG_Scarecrow | HG | | < 1,500 | in-game |
| ST_Stall, ST_HayRack, ST_Saddle | ST | | < 600 | in-game |
| ST_FarrierStand | ST | **task station** Nail the Horseshoe | < 600 | in-game |
| GA_PortcullisWinch | GA | **task station** Raise the Portcullis: spinning wheel part (`_Wheel`) + chain | < 600 | in-game |
| GA_GuardStool, GA_SpearStand, GA_Brazier (Fire socket) | GA | | < 300 | in-game |
| WT_Flagpole | WT | **task station** Raise the Banner: banner part (`_Banner`) slides up the pole | < 300 | in-game |
| WT_Spyglass | WT | | < 300 | in-game |

## Batch 6: Gameplay + living details + Victory Ceremony (designed in the sheet style; no concept sheet)
| Group | Props | Status |
|---|---|---|
| Task stations | built in Batches 2-5: CY_Well (Draw Water), GH_Chandelier, KI_Cauldron, LI_ReadingDesk, TR_CountingTable, FO_ForgeHearth, AR_Grindstone, DU_WallShackles, CH_BellFrame, HG_HerbBed, ST_FarrierStand, GA_PortcullisWinch, WT_Flagpole | in-game |
| Secret passages | LI_BookshelfSecret, DU_CrackedWall, HG_Pond, CY_Well, Arch_Door_Wood (hidden door) | in-game (bookshelves = LI_Bookshelf on a hinge, hidden doors = Arch wall panel, HG_Pond, CY_Well) |
| Living details | LV_Chicken (Head), LV_Horse (Head, Tail), LV_Duck (Head), LV_Cat (Tail), LV_Dog (Head, Tail), LV_Bird (WingL/R): moving parts pivoted on the joints | in-game |
| Victory Ceremony | VC_Croc (Jaw), VC_Bear (Head, PawL/R), VC_Dragon (Head, Jaw, WingL/R), VC_Stocks, VC_Catapult (Arm), VC_IronMaiden (Door), VC_Rack (Roller, Wheel), VC_DunkingChair (Beam, Chair) | prefab ready (ceremony acts still use their runtime primitive props, not swapped yet) |

## Performance (measured 2026-12-03, Editor Play Mode, game camera, 8 rooms per tier)
Draw calls = Unity Stats "Batches". "Before" = the pre-art-pass castle (commit 64d36b2) measured with the same tiers.

| Tier | Castle | Tris avg / max | Draw calls avg / max | Frame cap |
|---|---|---|---|---|
| Low | before | 37k / 53k | 44 / 64 | 30 fps |
| Low | **after** | **17-20k / 36k** | **40-43 / 57** | 30 fps |
| Medium | before | 38k / 52k | 45 / 64 | 60 fps |
| Medium | **after** | **29k / 38k** | **68-73 / 99** | 60 fps |
| High | before | 66k / 95k | 71 / 103 | 60 fps |
| High | **after** | **30-33k / 41k** | **81-84 / 112** | 60 fps |

Low meets the target (< 80k tris, < 80 draw calls) in every room. The ToonProp outline pass doubles draw calls,
so Low skips it (QualityTier.SetOutlines); Medium and High keep outlines (worst room ~100-110 draw calls).
Editor frame times stayed at the cap on every tier (33 ms Low / 16.6 ms Medium and High); confirm on a real phone.
