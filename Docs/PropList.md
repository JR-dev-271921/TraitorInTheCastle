# Prop List: Art Pass

Status: `todo`, `modeled` (built in Blender, compare image saved), or `in-game` (FBX + prefab + placed in the castle).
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
| 01 | Stone Wall + Battlements | 4 × 1 × 3.1 | all outer walls | < 300 | modeled (prefab ready) |
| 02 | Wall Corner | 3 × 3 × 3.1 | all | < 300 | modeled (prefab ready) |
| 03 | Wall with Doorway Arch | 4 × 1 × 3 | all room doors | < 300 | modeled (prefab ready) |
| 04 | Great Hall Archway (doors + banners) | 6 × 1.2 × 5 | GH, CY | < 1,500 | modeled (prefab ready) |
| 05 | Wall with Arched Window | 3 × 0.8 × 3 | all | < 300 | modeled (prefab ready) |
| 06 | Wall with Stained Glass | 3 × 0.8 × 3 | CH, GH | < 300 | modeled (prefab ready) |
| 07 | Round Tower + Cone Roof | 4 × 4 × 11 | castle corners, WT | < 2,000 | modeled (prefab ready) |
| 08 | Square Tower | 3.5 × 3.5 × 7.8 | castle corners | < 1,500 | modeled (prefab ready) |
| 09 | Gatehouse + Portcullis | 7 × 4 × 6 | GA | < 3,000 | modeled (prefab ready) |
| 10 | Wooden Drawbridge | 3 × 6 × 0.4 | GA / moat | < 600 | modeled (prefab ready) |
| 11 | Stone Stairs | 3 × 2 × 1.5 | CY, GH dais, wall walks | < 300 | modeled (prefab ready) |
| 12 | Wooden Stairs | 3 × 1.5 × 2.2 | ST loft, LI | < 600 | modeled (prefab ready) |
| 13 | Spiral Staircase | 2.5 × 2.5 × 4 | WT, towers | < 1,500 | modeled (prefab ready) |
| 14 | Wall-Walk + Railing | 4 × 1.5 × 2.1 | CY battlements | < 600 | modeled (prefab ready) |
| 15 | Stone Floor Tile | 2 × 2 × 0.2 | GH, CH, CO | < 100 | modeled (prefab ready) |
| 16 | Wooden Plank Floor | 2 × 2 × 0.15 | LI, ST loft, GH dais | < 100 | modeled (prefab ready) |
| 17 | Cobblestone Tile | 2 × 2 × 0.2 | CY, GA | < 100 | modeled (prefab ready) |
| 18 | Terracotta Kitchen Tile | 2 × 2 × 0.15 | KI | < 100 | modeled (prefab ready) |
| 19 | Red Carpet Runner | 1.5 × 4 × 0.05 | GH, TRC | < 100 | modeled (prefab ready) |
| 20 | Stone Pillar | 1.1 × 1.1 × 3.9 | GH, CH, LI | < 300 | modeled (prefab ready) |
| 21 | Wooden Support Beam | 2.6 × 0.4 × 3.35 | KI, ST, FO | < 300 | modeled (prefab ready) |
| 22 | Wooden Door (closed / open) | 1.2 × 0.15 × 2.2 | room doors | < 300 | modeled (prefab ready) |
| 23 | Iron Gate | 2.5 × 0.3 × 3.5 | DU, TR | < 600 | modeled (prefab ready) |
| 24 | Wall Torch Sconce (lit / unlit) | 0.5 × 0.4 × 0.7 | all (Fire setup) | < 300 | modeled (prefab ready) |
| 25 | Roof Tiles | 3 × 2 × 2.2 | KI, ST, GA, towers | < 300 | modeled (prefab ready) |
| 26 | Chimney + Smoke | 1 × 1 × 3 | KI, FO | < 300 | modeled (prefab ready) |

## Batch 2: Courtyard + nature (Sheet 2, plus nature props not on the sheet). Shared atlas `Atlas_Props` (2048, Batches 2-6)
| # | Prop | Size W×D×H | Rooms | Budget | Status |
|---|---|---|---|---|---|
| 01 | Stone Well (hero, secret passage) | 2.4 × 2.4 × 3.2 | CY | < 3,000 | modeled (prefab ready) |
| 02 | Hay Cart | 2.8 × 1.2 × 1.6 | CY, ST | < 1,500 | modeled (prefab ready) |
| 03 | Market Stall (fruit) | 2.6 × 1.4 × 2.6 | CY | < 1,500 | modeled (prefab ready) |
| 04 | Fruit Crates | 1.6 × 1 × 0.8 | CY, KI | < 600 | modeled (prefab ready) |
| 05 | Flower Pots | 1.4 × 0.6 × 1 | CY, HG | < 600 | modeled (prefab ready) |
| 06 | Flower Bed + Stone Border | 2 × 1 × 0.8 | CY, HG | < 600 | modeled (prefab ready) |
| 07 | Knight Statue | 1.2 × 1.2 × 3 | CY | < 1,500 | modeled (prefab ready) |
| 08 | Lamp Post + Lantern (Fire setup) | 0.8 × 0.6 × 3 | CY, CO | < 600 | modeled (prefab ready) |
| 09 | Wooden Bench | 1.8 × 0.6 × 0.9 | CY | < 600 | modeled (prefab ready) |
| 10 | Hitching Post | 2 × 0.3 × 1.1 | CY, ST | < 600 | modeled (prefab ready) |
| 11 | Water Trough | 1.8 × 0.7 × 0.7 | CY, ST | < 600 | modeled (prefab ready) |
| 12 | Washing Line + Laundry | 3 × 0.3 × 2 | CY | < 600 | modeled (prefab ready) |
| 13 | Notice Board + Posters | 1.6 × 0.4 × 2.3 | CY | < 600 | modeled (prefab ready) |
| 14 | Chicken Coop | 1.8 × 1.4 × 1.6 | CY | < 1,500 | modeled (prefab ready) |
| 15 | Crates (stack) *(no sheet)* | 1 × 1 × 1 | CY, KI, ST | < 300 | modeled (prefab ready) |
| 16 | Barrels *(Sheet 4 #07, shared)* | 1.4 × 0.8 × 1 | CY, KI | < 600 | modeled (prefab ready) |
| 17 | Haystack *(no sheet)* | 1.5 × 1.5 × 1.2 | CY, ST | < 300 | modeled (prefab ready) |
| 18 | Low Stone Wall *(no sheet)* | 3 × 0.5 × 0.8 | CY, HG | < 300 | modeled (prefab ready) |
| 19 | Trees (oak, pine), 2 variants *(no sheet)* | 3 × 3 × 5 | CY, HG | < 1,500 | modeled (prefab ready) |
| 20 | Hedges, Bushes (3 variants) *(no sheet)* | 2 × 1 × 1.2 | CY, HG | < 300 | modeled (prefab ready) |
| 21 | Rocks (3 variants), Grass Tufts (3) *(no sheet)* | 0.3-1.2 | CY, HG | < 150 | modeled (prefab ready) |

## Batch 3: Great Hall (Sheet 3) + Kitchen (Sheet 4). Atlases `Atlas_GreatHall`, `Atlas_Kitchen`
| # | Prop | Size W×D×H | Room | Budget | Status |
|---|---|---|---|---|---|
| GH01 | Golden Throne on Dais (hero) | 3 × 2.4 × 3.3 | GH, TRC | < 3,000 | modeled (prefab ready) |
| GH02 | Great Bell in Frame (hero, gameplay) | 2.2 × 1 × 3.2 | GH | < 3,000 | modeled (prefab ready) |
| GH03 | Long Feast Table (hero) | 4 × 1.2 × 1.3 | GH | < 3,000 | modeled (prefab ready) |
| GH04 | Feast Food Platter | 1.6 × 0.8 × 0.5 | GH | < 1,500 | modeled (prefab ready) |
| GH05 | Wooden Bench | 3 × 0.5 × 0.55 | GH | < 300 | modeled (prefab ready) |
| GH06 | Chandelier + Candles (task station) | 1.8 × 1.8 × 1.45 | GH | < 1,500 | modeled (prefab ready) |
| GH07 | Stone Fireplace + Fire | 2.6 × 1 × 2.6 | GH | < 1,500 | modeled (prefab ready) |
| GH08 | Tapestry (castle crest) | 2 × 0.1 × 2.6 | GH, TRC | < 300 | modeled (prefab ready) |
| GH09 | Red + Blue Banners | 1.6 × 0.1 × 2.4 | GH, all | < 300 | modeled (prefab ready) |
| GH10 | Suit of Armor | 0.8 × 0.6 × 2 | GH, AR | < 1,500 | modeled (prefab ready) |
| GH11 | Shields on the Wall | 2.2 × 0.1 × 1.3 | GH, AR | < 600 | modeled (prefab ready) |
| GH12 | Candelabra (Fire setup) | 0.6 × 0.6 × 1.5 | GH, CH | < 600 | modeled (prefab ready) |
| GH13 | Long Red Carpet | 1.5 × 4 × 0.05 | GH | < 100 | modeled (prefab ready) |
| KI01 | Cauldron over Fire (hero, task station) | 1.6 × 1.6 × 1.4 | KI | < 3,000 | modeled (prefab ready) |
| KI02 | Roasting Spit + Meat | 2.2 × 0.9 × 1.2 | KI | < 1,500 | modeled (prefab ready) |
| KI03 | Pots + Pans Rack | 2 × 0.5 × 2.4 | KI | < 600 | modeled (prefab ready) |
| KI04 | Sausages + Herbs | 1.6 × 0.3 × 1.8 | KI | < 600 | modeled (prefab ready) |
| KI05 | Chopping Block + Cleaver | 0.8 × 0.8 × 1.25 | KI | < 600 | modeled (prefab ready) |
| KI06 | Flour Sacks | 1.2 × 1 × 1 | KI | < 600 | modeled (prefab ready) |
| KI07 | Barrels (= CY_Barrels, shared) | 1.4 × 0.8 × 1 | KI, CY | < 600 | modeled (prefab ready) |
| KI08 | Wine Casks on Cradle | 1.8 × 1 × 1 | KI | < 1,500 | modeled (prefab ready) |
| KI09 | Shelves with Clay Crocks | 1.6 × 0.5 × 2 | KI | < 1,500 | modeled (prefab ready) |
| KI10 | Bread Oven | 2 × 1.6 × 2.4 | KI | < 1,500 | modeled (prefab ready) |
| KI11 | Pie Cooling on Table | 1.2 × 0.8 × 1.3 | KI | < 600 | modeled (prefab ready) |
| KI12 | Basket of Vegetables | 1.3 × 0.6 × 0.95 | KI | < 600 | modeled (prefab ready) |
| KI13 | Broom | 0.5 × 0.4 × 1.5 | KI, ST | < 300 | modeled (prefab ready) |
| KI14 | Wooden Bucket | 0.5 × 0.5 × 0.6 | KI, CY, ST | < 300 | modeled (prefab ready) |

## Batch 4: Library + Treasury + Forge + Armoury (designed in the sheet style; no concept sheet)
| Prop | Room | Notes | Budget | Status |
|---|---|---|---|---|
| LI_Bookshelf | LI | 4 shelves of painted books | < 600 | modeled (prefab ready) |
| LI_BookshelfSecret | LI | secret passage: the whole shelf swings on its left hinge (`_Door`), lever book | < 600 | modeled (prefab ready) |
| LI_ReadingDesk | LI | **task station** Copy the Scroll: scroll, ink, quill, candle | < 600 | modeled (prefab ready) |
| LI_Globe, LI_BookPiles, LI_Ladder, LI_CandleStand | LI | | < 600 | modeled (prefab ready) |
| TR_CoinPiles, TR_GemSacks, TR_CrownPedestal | TR | | < 600 | modeled (prefab ready) |
| TR_ChestClosed, TR_ChestOpen | TR | lid is a hinged part (`_Lid`) | < 300 | modeled (prefab ready) |
| TR_CountingTable | TR | **task station** Count the Coins: scales, coin stacks, ledger | < 600 | modeled (prefab ready) |
| FO_Anvil, FO_QuenchBarrel, FO_ToolRack, FO_CoalPile | FO | | < 600 | modeled (prefab ready) |
| FO_ForgeHearth | FO | **task station** Pump the Bellows: Fire socket, glowing embers, bellows part (`_Bellows`) | < 1,500 | modeled (prefab ready) |
| AR_WeaponRack, AR_RoundShields, AR_ArmourStand, AR_TargetDummy | AR | | < 600 | modeled (prefab ready) |
| AR_Grindstone | AR | **task station** Sharpen the Sword: spinning wheel part (`_Wheel`) | < 600 | modeled (prefab ready) |

## Batch 5: Dungeon + Chapel + Herb Garden + Stables + Gatehouse + Watchtower (designed in the sheet style; no concept sheet)
Reused rather than rebuilt: KI_Bucket, CY_Crates, CY_WaterTrough, CY_Haystack, Arch_Stairs_Spiral, Arch_Wall_StainedGlass, Arch_Gate_Iron.
| Prop | Room | Notes | Budget | Status |
|---|---|---|---|---|
| DU_CellBars | DU | cell door is a hinged part (`_Door`) | < 600 | modeled (prefab ready) |
| DU_WallShackles | DU | **task station** Oil the Chains: chains, shackles, oil can | < 1,500 | modeled (prefab ready) |
| DU_StrawBed, DU_Bones, DU_Cobweb | DU | | < 300 | modeled (prefab ready) |
| DU_CrackedWall | DU | **secret passage**: the cracked slab swings back (`_Door`) | < 300 | modeled (prefab ready) |
| CH_Pew, CH_Altar, CH_Lectern, CH_Statue | CH | | < 600 | modeled (prefab ready) |
| CH_BellFrame | CH | **task station** Ring the Chapel Bells: swinging bells part (`_Bells`) + pull rope | < 600 | modeled (prefab ready) |
| HG_HerbBed | HG | **task station** Water the Herbs: raised bed + watering can | < 1,500 | modeled (prefab ready) |
| HG_Pond | HG | **secret passage** entrance: stone rim, lily pads, reeds | < 1,500 | modeled (prefab ready) |
| HG_Fence, HG_Trellis, HG_Beehive, HG_Scarecrow | HG | | < 1,500 | modeled (prefab ready) |
| ST_Stall, ST_HayRack, ST_Saddle | ST | | < 600 | modeled (prefab ready) |
| ST_FarrierStand | ST | **task station** Nail the Horseshoe | < 600 | modeled (prefab ready) |
| GA_PortcullisWinch | GA | **task station** Raise the Portcullis: spinning wheel part (`_Wheel`) + chain | < 600 | modeled (prefab ready) |
| GA_GuardStool, GA_SpearStand, GA_Brazier (Fire socket) | GA | | < 300 | modeled (prefab ready) |
| WT_Flagpole | WT | **task station** Raise the Banner: banner part (`_Banner`) slides up the pole | < 300 | modeled (prefab ready) |
| WT_Spyglass | WT | | < 300 | modeled (prefab ready) |

## Batch 6: Gameplay + living details + Victory Ceremony (designed in the sheet style; no concept sheet)
| Group | Props | Status |
|---|---|---|
| Task stations | built in Batches 2-5: CY_Well (Draw Water), GH_Chandelier, KI_Cauldron, LI_ReadingDesk, TR_CountingTable, FO_ForgeHearth, AR_Grindstone, DU_WallShackles, CH_BellFrame, HG_HerbBed, ST_FarrierStand, GA_PortcullisWinch, WT_Flagpole | modeled (prefab ready) |
| Secret passages | LI_BookshelfSecret, DU_CrackedWall, HG_Pond, CY_Well, Arch_Door_Wood (hidden door) | modeled (prefab ready) |
| Living details | LV_Chicken (Head), LV_Horse (Head, Tail), LV_Duck (Head), LV_Cat (Tail), LV_Dog (Head, Tail), LV_Bird (WingL/R): moving parts pivoted on the joints | modeled (prefab ready) |
| Victory Ceremony | VC_Croc (Jaw), VC_Bear (Head, PawL/R), VC_Dragon (Head, Jaw, WingL/R), VC_Stocks, VC_Catapult (Arm), VC_IronMaiden (Door), VC_Rack (Roller, Wheel), VC_DunkingChair (Beam, Chair) | modeled (prefab ready) |
