# Tidelight · 代码定位表

逐文件读取 71 份程序、着色器和界面源码，共 10,642 行。这里列出类型、函数或界面名字以及按词法找到的同项目引用示例。部分重载只列一次。引用名用于定位，无法证明运行时一定调用。入口与玩法见同目录主文档。


## Editor

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [BrainPattern.cs](../../Tidelight/Editor/BrainPattern.cs) | 81 | BrainPattern | BrainPattern, Wrap, BakeRelief, Sample | ColonySculpt |
| [BranchSkin.cs](../../Tidelight/Editor/BranchSkin.cs) | 137 | BranchSkin | Id, BranchSkin, Limb, Weather, UnderTable, Extract | ColonySculpt, ReefFramework |
| [ColonySculpt.cs](../../Tidelight/Editor/ColonySculpt.cs) | 434 | ColonySculpt, Shoot | R, Dir, Grid, Vertex, Whorls, Ring, Stem, Staghorn, Elk, Bloom, AntlerGrove, Grow, Paddles, Florets, Maze, ColonySculpt, Append, Platter, Radius, Top, Bake | ReefFramework |
| [CoralSculpt.cs](../../Tidelight/Editor/CoralSculpt.cs) | 216 | CoralSculpt | R, Ray, Surface, Branch, Stag, Cauliflower, Plate, Table, Elk, Brain, Build, Bake |  |
| [MakeFacilities.cs](../../Tidelight/Editor/MakeFacilities.cs) | 178 | MakeFacilities | Paint, Furniture, Piece, Icon, Link, Use, Bake, Add, Rule |  |
| [MakeIsland.cs](../../Tidelight/Editor/MakeIsland.cs) | 167 | Item, Layout, MakeIsland, PoseData | Read, Visual, ClearWildReefs, Model, FitInterior, Attach, Create, D | Backpack, Collectible, Dive, Grid |
| [ReefArt.cs](../../Tidelight/Editor/ReefArt.cs) | 228 | ReefArt | Bind, Rebuild, Bake, BakeStacks, Render, Stamp |  |
| [ReefFramework.cs](../../Tidelight/Editor/ReefFramework.cs) | 272 | Growth, ReefFramework, Site | Site, Add, Contour, R, Dir, ReefFramework, Skeleton, Encrust, Build | ColonySculpt, CoralCleaning, LivingReef, ReefGarden |
| [ResortArt.cs](../../Tidelight/Editor/ResortArt.cs) | 443 | BakedMeshes, ResortArt | Model, Finish, Bake, Save, Part, Beam, Group, Villa, Shell, Openings, BakedMeshes, Add, Wall, Boardwalk, Piece, Lounge, Deck |  |
| [Tidelight.Editor.asmdef](../../Tidelight/Editor/Tidelight.Editor.asmdef) | 1 |  |  |  |

## .

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [LivingReef.shader](../../Tidelight/LivingReef.shader) | 215 | V | vert, hash, grain, shadowFrag, depthFrag, Tidelight/LivingReef, Forward, ShadowCaster, DepthOnly, DepthNormalsOnly |  |

## Reef

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [AlgaeRosettes.shader](../../Tidelight/Reef/AlgaeRosettes.shader) | 125 | Input, Output | ShadeMeadow, Vert, Depth, Tidelight/Algae Rosettes, DepthOnly, DepthNormalsOnly | ResortArt |

## Runtime/Coral

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [AlgaePatch.cs](../../Tidelight/Runtime/Coral/AlgaePatch.cs) | 140 | AlgaePatch | OnDestroy, Sweep, Attach, Build, Rand | ReefGarden, ReefView |
| [BrushAction.cs](../../Tidelight/Runtime/Coral/BrushAction.cs) | 111 | BrushAction | Initialize, Begin, RefreshScrubSurfaces, Update, OnDisable, EndScrub | IslandPlay, PlayLoop, ReefUI |
| [ColonyLayout.cs](../../Tidelight/Runtime/Coral/ColonyLayout.cs) | 126 | AdultShape, ColonyLayout, Profile, Specimen | Profile, Silhouette, Sculpt, Specimen, Compose, Height, Reach, ShapeOf | ColonySculpt, ReefArt, ReefFramework, ReefGarden |
| [ColonyPalette.cs](../../Tidelight/Runtime/Coral/ColonyPalette.cs) | 40 | ColonyPalette | ColonyPalette, Dye, Pigment, Apply | ColonySculpt, ReefArt, ReefView |
| [CoralCleaning.cs](../../Tidelight/Runtime/Coral/CoralCleaning.cs) | 43 | CoralCleaning | Start, Advance, Commit, Reset | BrushAction |
| [ReefGarden.cs](../../Tidelight/Runtime/Coral/ReefGarden.cs) | 253 | Form, Plug, Reef, ReefGarden, ReefStage | Dirty, CleanCount, PrepareSlots, RecipeId, PairId, Known, Discover, Add, Insert, PlantAt, Harvest, Obscured, Supporting, Store, Recipe, Pair, Clean, Clear, Sunrise, Breed | AlgaePatch, Backpack, BrainPattern, BrushAction |
| [ReefStack.cs](../../Tidelight/Runtime/Coral/ReefStack.cs) | 31 | ReefStack | Mask, Key, Colors, Shape, Icon | Backpack, ColonyPalette, Hotbar, Placement |
| [ReefView.cs](../../Tidelight/Runtime/Coral/ReefView.cs) | 126 | IslandPlay | Sculpture, DrawReef, R, Highlight | Backpack, BrushAction, CoralSculpt, Dive |

## Runtime/Facilities

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [Facilities.cs](../../Tidelight/Runtime/Facilities/Facilities.cs) | 321 | Facilities | Facilities, Id, Structure, Register, Create, Furnish, Placed, Removed, Moved, IsChild, Select, PlacePlan, Release, Plan, Get, RoomAt, Host, Building, RoomReady, Ready, Repair, Owner, Interaction, Count, Complete, Seat, Bed, Guest, IsFurniture, Extent, Blocks, Refuge, Spot, Rotation, Rule, Example, Fits, ReceptionMatch, Aligned, Whole, Bind, Resolve, Expired | ActorRecovery, FacilityGhosts, FacilityRoutes, GuestStay |
| [FacilityCatalog.cs](../../Tidelight/Runtime/Facilities/FacilityCatalog.cs) | 60 | Decoration, FacilityCatalog, Furnishing, ItemRequirement | Has, Matches, Get, Extend | Facilities, MakeFacilities, PlayLoop, ResortArt |
| [FacilityGhosts.cs](../../Tidelight/Runtime/Facilities/FacilityGhosts.cs) | 40 | FacilityGhosts | FacilityGhosts, Refresh, Slot, Dispose | PlayLoop |
| [FacilityRoutes.cs](../../Tidelight/Runtime/Facilities/FacilityRoutes.cs) | 125 | Demonstration, FacilityRoutes | Inside, Flat, FacilityRoutes, Failed, Failure, Forget, Cancel, Begin, Sample, Find, Search, H, At, Add | ActorRecovery, Facilities, FacilityStore, GuestStay |
| [FacilityStore.cs](../../Tidelight/Runtime/Facilities/FacilityStore.cs) | 87 | Facility, FacilityStore, OldPose, OldReef, OldSlot, Transaction | At, ReadIsland, Side, Write, Recover, Save, Load | Facilities, FacilityGhosts, Grid, Placement |

## Runtime/Guests

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [ActorRecovery.cs](../../Tidelight/Runtime/Guests/ActorRecovery.cs) | 46 | ActorRecovery | ActorRecovery, Clear, Land, Refuge, TryStand | Facilities |
| [GuestController.cs](../../Tidelight/Runtime/Guests/GuestController.cs) | 132 | GuestController, Visit | Initialize, Spawn, Update, OnDestroy, Sit, Aim, LateUpdate | Footpath, Hotbar, IslandPlay, PlayLoop |
| [GuestStay.cs](../../Tidelight/Runtime/Guests/GuestStay.cs) | 294 | GuestStay | GuestStay, Dispose, Parts, ClearRoute, Walk, Phase, Stand, Housing, WaitForService, Reconcile, Rest, Advance | GuestController |

## Runtime/Interface

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [Backpack.cs](../../Tidelight/Runtime/Interface/Backpack.cs) | 318 | Cell, IslandPlay, KitWords | Quantity, StoredCount, ReefColors, ItemName, Describe, Cell, Display, DrawStack, SetStackImage, SetupBag, Upgrade, Address, DropAddress, BindCell, CancelDrag, RefreshBelt, SelectItem, ClearSelection, Assign, OpenBag, CloseBag, TurnPage, UpdatePack, BagKeys, ToolInput | BrushAction, CoralSculpt, Dive, Footpath |
| [CoralIndicators.cs](../../Tidelight/Runtime/Interface/CoralIndicators.cs) | 104 | CoralIndicators | CoralIndicators, Present, DrawMarks, DrawRing | ReefUI |
| [IslandDesk.cs](../../Tidelight/Runtime/Interface/IslandDesk.cs) | 484 | DeskWords, IslandDesk | IslandDesk, Show, SetReading, Hide, Open, Text, Row, ActionButton, FacilityId, Levels, OpeningPage, Lead, Rooms, Reservations, TrackLabel, ToggleTracking, TrackButton, PresentTracking, Destination, AcceptWish, Invite, Tasks | Placement, ReefNotebook, ShoreUI |
| [IslandGuide.cs](../../Tidelight/Runtime/Interface/IslandGuide.cs) | 114 | IslandPlay, Step | Suggest, Recommend, FindGoal, Reach, Guide, FollowGuide | Backpack, BrushAction, CoralSculpt, Dive |
| [IslandHud.cs](../../Tidelight/Runtime/Interface/IslandHud.cs) | 54 | IslandHud | Initialize, LateUpdate | IslandPlay, ShoreUI |
| [IslandInk.cs](../../Tidelight/Runtime/Interface/IslandInk.cs) | 57 | IslandInk | Bind | IslandDesk |
| [PickupFeed.cs](../../Tidelight/Runtime/Interface/PickupFeed.cs) | 141 | IslandPlay, Pickup | BindFeed, ShowGain, TickFeed, DrawEcho, DrawConch, DrawUniversal, Spiral, DrawShell | Backpack, BrushAction, CoralSculpt, Dive |
| [ReefNotebook.cs](../../Tidelight/Runtime/Interface/ReefNotebook.cs) | 157 | Recipe, ReefNotebook | ReefNotebook, Resize, Open, Icon, Count, Ingredients, Add, Render | IslandDesk, ReefGarden |
| [ReefUI.cs](../../Tidelight/Runtime/Interface/ReefUI.cs) | 246 | IslandPlay, ReefWords | Species, WarnSupported, NameOf, Progress, ReportGrowth, PresentCoralIndicators, SetupTools, WaterControls, RefreshHand, DiveHud, CollectReef, OpenPouch, AddCoralIcon, PickMaterial | Backpack, BrushAction, CoralSculpt, Dive |
| [ShoreUI.cs](../../Tidelight/Runtime/Interface/ShoreUI.cs) | 537 | GuestLines, InteractionRow, IslandPlay, Words | GuestActivity, Label, Show, Bind, Toast, Tool, DrawFish, DrawItem, Line, InteractionRow, BindInteractions, DrawInteractions, ConnectUI, PresentNavigation, OpenCatalog, ChangePage, ShortColors, RefreshStrip, Refresh, Close, Entry, Offer, Talk, Sleep, SellCatch, BeginModal, Panel | Backpack, BrushAction, CoralSculpt, Dive |

## Runtime/Player

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [Collectible.cs](../../Tidelight/Runtime/Player/Collectible.cs) | 20 | Collectible | Attach | NearbyInteractions, PickupRange, ReefView, ShoreUI |
| [Dive.cs](../../Tidelight/Runtime/Player/Dive.cs) | 279 | IslandPlay | AimPlug, PaintTarget, AimReef, SetupReefs, FloorAt, Replenish, Sunrise, Dive, EnterWater, Submerge, RestoreSea, SurfaceSwim, ReturnShore, Swim, DiveTick, StartHeldLift, DiveAction | Backpack, BrushAction, CoralSculpt, Footpath |
| [Footpath.cs](../../Tidelight/Runtime/Player/Footpath.cs) | 49 | IslandPlay | WalkTo, Point, Visit | Backpack, BrushAction, CoralSculpt, Dive |
| [Hotbar.cs](../../Tidelight/Runtime/Player/Hotbar.cs) | 83 | Hotbar, Item | At, Set, Receive, Sync, Move | Backpack, Collectible, Dive, Grid |
| [IslandControls.cs](../../Tidelight/Runtime/Player/IslandControls.cs) | 39 | IslandControls | Start, Update | IslandPlay |
| [NearbyInteractions.cs](../../Tidelight/Runtime/Player/NearbyInteractions.cs) | 114 | NearbyInteractions, Option | Option, NearbyInteractions, Scroll, Available, TrySelect, Refresh, Compare | ShoreUI, Swimmer |
| [PickupRange.cs](../../Tidelight/Runtime/Player/PickupRange.cs) | 26 | PickupRange | Initialize, LateUpdate, OnTriggerEnter, OnTriggerExit, OnDisable | NearbyInteractions, Swimmer |
| [PlayerInputFrame.cs](../../Tidelight/Runtime/Player/PlayerInputFrame.cs) | 61 | PlayerInputFrame | Read | Backpack, Dive, Grid, IslandControls |
| [ResortView.cs](../../Tidelight/Runtime/Player/ResortView.cs) | 142 | ResortView | ResortView, Toggle, Visibility, Follow, Pose, SwimMotion, Swimming, Begin, Navigate, Orbit | Dive, PlayLoop |
| [SwimAnimator.cs](../../Tidelight/Runtime/Player/SwimAnimator.cs) | 55 | SwimAnimator | Initialize, LateUpdate, SwimPose, Bone, Side, Aim | IslandPlay, PlayLoop |
| [Swimmer.cs](../../Tidelight/Runtime/Player/Swimmer.cs) | 93 | IslandPlay | SetupInteractions, PresentInteractions, InteractionInput, Take, SwimView | Backpack, BrushAction, CoralSculpt, Dive |

## Runtime/Presentation

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [IslandEnvironment.cs](../../Tidelight/Runtime/Presentation/IslandEnvironment.cs) | 79 | IslandEnvironment | IslandEnvironment, Present, Dispose | LagoonRenderer |
| [Lagoon.cs](../../Tidelight/Runtime/Presentation/Lagoon.cs) | 42 | Lagoon | Lagoon, Present, Dispose | AlgaeRosettes, IslandEnvironment, LagoonDivePass |
| [LagoonDivePass.cs](../../Tidelight/Runtime/Presentation/LagoonDivePass.cs) | 55 | DrawData, LagoonDivePass | LagoonDivePass, RecordRenderGraph |  |
| [LagoonRenderer.cs](../../Tidelight/Runtime/Presentation/LagoonRenderer.cs) | 30 | LagoonRenderer | Initialize, LateUpdate, OnDisable | IslandPlay, PlayLoop |
| [ResortLights.cs](../../Tidelight/Runtime/Presentation/ResortLights.cs) | 28 | ResortLights | Awake, LateUpdate | ResortArt |

## Runtime/Session

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [Island.cs](../../Tidelight/Runtime/Session/Island.cs) | 149 | Booking, Design, DinnerReward, Island, Kind, Plot, Stay | At, Local, Watered, BeforeBoat, Occupant, FreeRoom, Find, AdvanceDay, ClaimDinner, Gather, FinishRequest | ActorRecovery, Collectible, Facilities, FacilityCatalog |
| [IslandPlay.cs](../../Tidelight/Runtime/Session/IslandPlay.cs) | 37 | IslandPlay | TogglePointer | Backpack, BrushAction, CoralSculpt, Dive |
| [OceanJournal.cs](../../Tidelight/Runtime/Session/OceanJournal.cs) | 55 | OceanJournal | Connect, Assign, Saved | Island, PlayLoop |
| [OpeningQuest.cs](../../Tidelight/Runtime/Session/OpeningQuest.cs) | 48 | IslandUpgrade, OpeningQuest, Stage | Accept, Inspect, Confirm, Shortfall, Eligible | Island, IslandDesk, IslandGuide |
| [PlayLoop.cs](../../Tidelight/Runtime/Session/PlayLoop.cs) | 487 | Gain, IslandPlay | RollEcho, Receive, Start, Save, OnApplicationQuit, OnApplicationPause, OnEnable, OnDisable, OnDestroy, DayChanged, ChangeView, CameraPose, SyncPointer, ShoreControls, Walk, TickFishing, Blocked, Fish, FindNearby, Interact, UsePlot, Accept, CancelGuide, GuestServiceNotice, GuestChanged | Backpack, BrushAction, CoralSculpt, Dive |

## Runtime/World

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [Cabin.cs](../../Tidelight/Runtime/World/Cabin.cs) | 84 | Cabin | Cabin, Slide, Blocks, BedOffset, AtBed, Present | Island, Placement, PlayLoop, ResortView |
| [Grid.cs](../../Tidelight/Runtime/World/Grid.cs) | 444 | IslandPlay | RotateBuild, EditLand, ToggleSnap, InteriorView, TargetSurface, Half, Contains, BeginBuild, MoveModels, CancelMove, CancelTool, ToggleBuildChoice, SelectBuild, EndBuild, RefreshRocks, HandHit, PlantFromHand, Place, RecoverPlayer, FinishPlot, HideMarinePreview, ClearMarinePreview, ShowMarinePreview, HidePlacement, Highlight, Dismantle, Edit | Backpack, BrushAction, CoralSculpt, Dive |
| [IslandClock.cs](../../Tidelight/Runtime/World/IslandClock.cs) | 24 | IslandClock | Initialize, Update | IslandPlay, PlayLoop |
| [IslandSimulation.cs](../../Tidelight/Runtime/World/IslandSimulation.cs) | 40 | IslandSimulation | IslandSimulation, AdvanceHours, Sleep, StartDay | IslandClock, PlayLoop |
| [Meadow.cs](../../Tidelight/Runtime/World/Meadow.cs) | 50 | IslandPlay | PlantCover, Patch | Backpack, BrushAction, CoralSculpt, Dive |
| [Placement.cs](../../Tidelight/Runtime/World/Placement.cs) | 359 | Placement, PlacementChoice, Plan | PlacementChoice, Placement, Price, Stored, Plan, Trace, Shelf, Sample, Evaluate, Commit, BeginMove, Half, Bounds, Contains, Protected, Check, Seabed, Beach, SurfaceAt, Snap, Magnet | Backpack, Dive, Facilities, Grid |
| [PlacementGrid.cs](../../Tidelight/Runtime/World/PlacementGrid.cs) | 134 | Footprint, GridFrame, PlacementGrid | GridFrame, Local, Snap, Footprint, Overlaps, HitsAxes, Clip, Raster, Occupied | Facilities, Grid, Placement |
| [ShoreWorld.cs](../../Tidelight/Runtime/World/ShoreWorld.cs) | 178 | IslandPlay | Ground, Surface, WalkingSurface, Distance, Shape, Make, Boat, ScatterConches, Scatter, Animate, PlayGather | Backpack, BrushAction, CoralSculpt, Dive |

## .

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [Shore.tss](../../Tidelight/Shore.tss) | 1 |  |  |  |
| [Shore.uss](../../Tidelight/Shore.uss) | 343 |  | #screen, .row, .float, #clock,#foot,#actionArea,#shade, .icon, #tip, .primary:hover,.active:hover, #notice, #act, #plantPoint, #plantPoint.invalid, .card, .picture, .price, #shade, #sheet, #heading, #sheet, #sheet, #sheet, #sheet, #content, .entry, .entry, .entry, .value, #confirm, #strip, #items, #strip,#shade,#notice,#act, #screen, #next, #next:hover, #reticle, #content, #marker, #tip, .toolArt, .fullColor, .index, #strip, #strip, #strip, #strip, #buildBar, #buildIndex, #notice, #pickups, .pickup, .gainArt, .gainName, .gainAmount, #sheet, #heading, #pack, #satchel, #packTitle, #satchel, #packClose, #pageNum, #storage, .cell, #bindings, #bindings, #storage, .stack, #itemDetail, #dragArt, #interactions, .interaction, .interaction, .interaction, .interaction, .interaction, .interaction.focused, .interaction.focused, .interaction.focused, #interactionWheel, #speech, #shade.talking, #shade.talking, #shade.talking, #sheet.reefSheet, #sheet.reefSheet, #sheet.reefSheet, #nursery, .plugRow, #sheet, #sheet, #sheet, #sheet, #sheet, #sheet, #sheet, #sheet, #sheet, #sheet, #playLayer, #screen.covered, #clock, #time, #depth,#budget, #budget, #menu, #menu:hover, #sun, #coin, #wallet, #objective, #foot, #actionArea, #hint, #tools, #tools, #tools, #tools, #tools, #tools, #tools, #strip, #strip, #strip, #screen.constructing, #screen.expanded, #act.scrubbing, #coralMarks, #actionRing, #coralHint, #goalHeader, #guideSection, #requirements, #requirements, #requirements, #goalCount, #build, #build:hover, #build, #buildLabel, #pinnedTask, #pinnedTask, #pinnedTask, #pinnedTask, #deskBackdrop, #deskFrame, #deskFrame.reading, #deskFrame.reading.spread, #deskFrame.reading.stacked, #nav, #deskFrame.reading, #nav, #nav, #nav, #nav, #desk, #desk, #desk, #desk, #desk, #desk, #desk, #desk, #deskList, #desk, #desk, #desk, #desk, #pageIndex, #deskHeader, #deskTitle, #headerSpace, #desk, #desk, #summary,#researchTotal, #date, #notebook, #speciesFilters, #desk, #desk, #desk, #recipeGrid, #recipeGrid, .recipeLine, #notebook.single, .recipeInputs,.recipeOutput, .recipeInputs, .recipeOutput, .recipeLine, .recipeLine, .recipeArrow, #desk, #desk, #desk, #desk, #desk, #desk, #desk, #desk, #desk, #desk, #desk, #desk, #desk, #desk, #desk, #deskFrame.shortPage, #deskFrame.stacked, #deskFrame.stacked, #deskFrame.stacked, #deskFrame.stacked, #deskFrame.stacked, #deskFrame.stacked, #deskFrame, #deskList, #itemDetail, #sheet, #sheet, #satchel, #satchel, .recipeInputs.fourSlots, .coralSocket, .coralSocket.matching, .recipeLine, #deskFrame.spread, #deskFrame, #deskFrame, #deskFrame, #islandScroll, #islandPanel, #islandPanel, #islandPanel, #islandPanel, #islandPanel, #islandPanel, #islandPanel, #islandPanel, #islandPanel, #islandPanel, #islandPanel, #islandPanel, #tideTrack, #tideFill, #reflection, #islandPanel, #facilityHeading, #desk, #desk, #desk, #desk, .facility, .facility.built, .facility, .facility, .facility.built, #desk, #desk, #desk, #deskFrame.shortPage, #deskFrame.shortPage, #deskFrame.shortPage, #deskFrame.shortPage, #deskFrame.shortPage, #deskFrame.shortPage, #deskFrame.shortPage, #deskFrame.stacked, #deskFrame.stacked, #deskFrame.stacked, #deskFrame.stacked, #requirements, #requirements, #requirements, #requirements, #checklist, #checklist, #desk, #desk, #desk, #deskFrame.stacked, #upgradeProgress, #mandatory, #desk, #buildBar, #strip, .guestBubble, #echoGain |  |
| [Shore.uxml](../../Tidelight/Shore.uxml) | 329 |  | screen, playLayer, build, buildLabel, clock, depth, time, menu, budget, pinnedTask, pinnedTitle, pinnedSteps, interactions, interaction0, interaction1, interaction2, interaction3, interactionWheel, coralMarks, actionRing, coralHint, reticle, plantPoint, marker, echoGain, pickups, actionArea, notice, act, foot, tools, slot0, slot1, slot2, slot3, slot4, slot5, slot6, slot7, slot8, strip, buildBar, landTab, seaTab, buildPages, prevBuild, buildIndex, nextBuild, snapBuild, moveBuild, rotate, remove, end, items, design0, design1, design2, design3, design4, design5, design6, design7, hint, pack, satchel, packTitle, sellCatch, prevPage, pageNum, nextPage, packClose, storage, itemDetail, bindings, dragArt, deskBackdrop, deskFrame, nav, hotel, hotelLabel, journal, journalLabel, tasks, tasksLabel, island, islandLabel, desk, deskHeader, deskTitle, tabs, mixTab, giantTab, headerSpace, researchTotal, islandScroll, islandPanel, perks, isleName, isleLevel, privateStage, privateNumber, privateLevel, privatePerks, hotelStage, hotelNumber, hotelLevel, hotelPerks, hotelPage, hotelTitle, hotelStatus, summary, sun, date, coin, wallet, occupancy, roomLedger, roomList, taskPage, taskTitle, guide, goalHeader, guideSection, goalLine, objective, goalCount, tip, next, onLand, guestPage, guestTitle, deskLead, deskList, requirements, nextHeading, questState, tracking, questSummary, islandBalance, pointsHint, upgradeProgress, pointsNeed, pointsProgress, tideTrack, tideFill, reflection, mandatory, openingLink, checklist, facilityHeading, facilityTitle, facilityCount, pierBuild, pierNeed, pierProgress, lobbyBuild, lobbyNeed, lobbyProgress, roomBuild, roomNeed, roomProgress, acceptOpening, confirmOpening, upgradeIsland, islandNext, notebook, speciesFilters, filter0, filter1, filter2, filter3, filter4, filter5, filter6, recipeGrid, dismiss, pager, backPage, pageIndex, morePage, shade, sheet, heading, close, nursery, plug0, plug1, plug2, plug3, plug4, plug5, plug6, plug7, speech, content, confirm |  |
| [Tidelight.asmdef](../../Tidelight/Tidelight.asmdef) | 1 |  |  |  |
