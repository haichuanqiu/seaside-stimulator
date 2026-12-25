# CoralBayNext · 代码定位表

逐文件读取 514 份程序、着色器和界面源码，共 76,158 行。这里列出类型、函数或界面名字以及按词法找到的同项目引用示例。部分重载只列一次。引用名用于定位，无法证明运行时一定调用。入口与玩法见同目录主文档。


## Director

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [ArrivalChapter.cs](../../CoralBayNext/Director/ArrivalChapter.cs) | 31 | ArrivalChapter, Step | Load, Save | ArrivalDirector, BeachBallPlay, ExclusiveWalkFacility, IslandWalkPlayer.Facilities |
| [ArrivalDirector.cs](../../CoralBayNext/Director/ArrivalDirector.cs) | 201 | ArrivalDirector | GuidedPage, LateUpdate, OnDisable, OnDestroy, NewPreset, AllowIsland, AllowPage, Unread, Initialize, TrialFinished, LayoutSaved, RecordBuiltHouse, AllowPhotography, ReadUnlocks, AcceptLetter, Landfall, UpdateArrival, ReadPages, BookClosed, BuildOpened, OfferExpansion, ReportClosed |  |
| [ArrivalThought.cs](../../CoralBayNext/Director/ArrivalThought.cs) | 281 | ArrivalThought | PromptBookClose, PresentWindow, HasWindow, HasUmbrella, PresentSunset, ObserveBuild, PresentSlide, SlideReaches, PresentScenery, PromptPhoto, Present, HasConnectedHouse, Card, Show | ArrivalDirector |
| [ArrivalWalletDebugButton.cs](../../CoralBayNext/Director/ArrivalWalletDebugButton.cs) | 41 | ArrivalWalletDebugButton | Start, OnGUI |  |
| [CoralBayNext.Director.asmdef](../../CoralBayNext/Director/CoralBayNext.Director.asmdef) | 6 |  |  |  |

## Director/Tests

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [ArrivalDockTests.cs](../../CoralBayNext/Director/Tests/ArrivalDockTests.cs) | 108 | ArrivalDockTests | OnlySlowLargeLayoutsUseTheVoyage, DefaultKeepsPlacementOrderThroughRepackingAndDeletion, MetadataRoundTripsWithoutModifyingLayoutOrOtherIslands, ShallowOrUnknownBedBlocksTheEntireApproach, RejectedPlacementDoesNotEnterHistoryOrSave, PierCanBeBuiltWithoutPurchasingOrSpawningAYacht |  |
| [ArrivalEconomyTests.cs](../../CoralBayNext/Director/Tests/ArrivalEconomyTests.cs) | 106 | ArrivalEconomyTests | SetUp, Island, Open, TearDown, ConstructionQueueKeepsPendingPartsWithoutStoringLabels, PurchasesAndPublicationSurviveReloadExactlyOnce, FailedPurchaseRollsBackWalletAndOwnership, OpeningCatalogFundsTheNextIsland |  |
| [BackpackPrefabTests.cs](../../CoralBayNext/Director/Tests/BackpackPrefabTests.cs) | 38 | BackpackPrefabTests | InventoryAndQuickSlotsAreBoundBeforeEnteringWalkMode |  |
| [BalconyLayoutTests.cs](../../CoralBayNext/Director/Tests/BalconyLayoutTests.cs) | 106 | BalconyLayoutTests | NewRailingEndsMeetRenderedRoofCorners, RemovedAndReplacedSidesSurviveReload, MalformedMiddleRecordDoesNotSwallowLaterItems |  |
| [BuildingArchitectureTests.cs](../../CoralBayNext/Director/Tests/BuildingArchitectureTests.cs) | 959 | BuildingArchitectureTests, Handler | ReceptionCenterInstancesKeepTheirOwnEntrancesFurnitureAndLights, SelectionUsesComposedResizeCapabilities, RotationDialUsesPivotAndPreservesFreeAngle, At, Check, SelectionEdgesKeepOppositeSideFixed, EnvironmentResolvesDiveAssets, SavedItemUsesItsCurrentDefinitionLabel, ValidationIndexesDoNotSurviveMutableCandidatesOrErrors, DiningPresetUsesAreaSelectionAndGroupMovement, PassageAndAreaCanBeCopiedAndRemovedIndependently, MovingAnyConnectedPartKeepsTheLandingAndAreaTogether, Definition, Move, PlatformSnapRangesEndAtStraightKnotsEvenAfterCurvingBothSides, RemovingPlatformCornerKeepsSurvivingEdgeKeysAndRoundTrips, FourKnotCurvedPlatformKeepsItsAuthoredKnotsAfterReload, RightPanelStackOrdersVisibleRowsAndUsesTheirCurrentHeight, Row, Bottom, Top, StairsAndBoardwalkShareAWiredPathEditor, StairSpanInsertionPreservesTheCurveAndRoundTripsThroughTheLayout, Handler, CreateView, UpdateUI, ReleaseUI, RefreshContext, RefreshSelection, RefreshActions, SelectingAChildKeepsItsParentContextAndReleasesOnlyUnusedEditors, ThousandsOfRegisteredTypesOnlyConstructTheRequestedEditor, UnknownSavedTypeDropsItsChildrenAndKeepsTheOtherBranch, PaintedSeabedShadersCompileTheirForwardPasses, GeometryType, Make, Items, Read, CeilingFrameSharesRidgeAndCutsRaftersAtSupports, Face, JoinedSidingOnlyFramesActualCornersAndOpenings, Room, CeilingAndRoomAirMeetBelowTheWeatherSkin, ListOf, Vertices, return, AirAt, TaperedUpperFloorSoffitReachesTheLowerWallWithoutFillingTheStairOpening, Frame, Contains, RectangularWindowJambKeepsItsWidthAndDepthWhenResized, BezierWindowFrameKeepsItsWorldWidthAndDepthWhenResized, PoolLadderStaysTheSameDistanceInsideTheCopingWhenResized, ReplacingHouseFinishKeepsItsChosenTint, ShapedWindowHasASmallAllowancePastTheWallEdge, AFramePresetHasATallerUpperRoomAndAllowsOutwardRidgeEnds, RecoveringASaveKeepsDifferentWallHeightsAndTheCompoundLoft, ShippedIslandLayoutsRoundTripThroughTheRepositoryFormat, SuspensionVariantsUseThePrefabWhenRestoringAnchors, SavedLayoutRecoversWithoutAnEditorOrAnItemPrefab |  |
| [BuildingSessionTests.cs](../../CoralBayNext/Director/Tests/BuildingSessionTests.cs) | 165 | BuildingSessionTests | Chair, Session, ModelIsIndependentOfEditorAndPersistence, MixedHistorySurvivesRepeatedReplayAndBranching, AutomaticCutAndPlacementShareOneUndo, FailedScopedEditAndAppendLeaveStateIntact, ReverseOrderedDescendantsAndCyclesAreHandled, CurrentLayoutRequiresItsHeaderAndBoardwalkFields, QueuedWritesRespectSynchronousChangesAndIslandBoundaries, Add, Load |  |
| [CoralBayNext.Director.Tests.asmdef](../../CoralBayNext/Director/Tests/CoralBayNext.Director.Tests.asmdef) | 7 |  |  |  |
| [GameTextTests.cs](../../CoralBayNext/Director/Tests/GameTextTests.cs) | 71 | GameTextTests | PrefabsAndArrivalSceneKeepCopyInTextAssets, CatalogEntriesHaveNamesAndDistinctBoardwalks |  |
| [InspirationLandmarkTests.cs](../../CoralBayNext/Director/Tests/InspirationLandmarkTests.cs) | 96 | InspirationLandmarkTests | RetakeMovesOneItemAndOnlyTheLayoutRestoresItsMarker, OpenEmpty |  |
| [ItemCompositionTests.cs](../../CoralBayNext/Director/Tests/ItemCompositionTests.cs) | 239 | ItemCompositionTests | Definition, MaterialCardKeepsLocalBindingsAfterInstantiation, ShapeEditRefitsOnlyUnmodifiedAttachments, PlainChairDoesNotPersistUnrelatedState, AllAuthoredItemsRoundTripWithTheirOwnParts, PoolEditDoesNotMutateUndoSnapshotOrPrefabDefaults, Current, CurtainFollowsCopiedWindowAndReleasesWhenWindowIsDeleted, RecoveryNeverConvertsAnOldLayoutIntoAnEmptyIsland, EveryStartingIslandUsesCurrentSchema, OnlyDryItemsActivateTheirAuthoredVolume, UnpaidAncestorSuppressesVisibilityAndIncomeTogether, ShippedHousesHaveOneConfiguredContainerAndFoundation, BoatAndMarinaHaveAuthoredInteractionAnchors |  |
| [SimulationTests.cs](../../CoralBayNext/Director/Tests/SimulationTests.cs) | 127 | Layout, Link, SimulationTests | ParentOf, Describe, Layout, Link, HierarchyResolvesUnorderedChildrenAndRejectsBrokenLinks, HierarchyChecksDepthEvenWhenAncestorsWereAlreadyIndexed, SimulationUsesNoEngineOrPresentationAssembly, PendingHousesMergeAndSplitWithoutDoubleCharging, FastAndFullPreviewRefundOriginalPriceWithoutChangingBalance, PendingOrdersInAnotherIslandBlockImmediatePlacement, ChangingRatesSettlesPreviousPeriodAndPreservesFractionalIncome | BezierStairPathTool, BezierStairView, BuildingMeshBuilder, CeilingTimber |

## Editor

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [AnemoneFloorBaker.cs](../../CoralBayNext/Editor/AnemoneFloorBaker.cs) | 172 | AnemoneFloorBaker | BakeAll, BakeIsland, Vertex, Lift, Install, Matches |  |
| [BuildingDefinitionPath.cs](../../CoralBayNext/Editor/BuildingDefinitionPath.cs) | 13 | BuildingDefinitionPath | For | IslandBuildingSetup, WaterPropSetup |
| [CoconutPalmImporter.cs](../../CoralBayNext/Editor/CoconutPalmImporter.cs) | 304 | CoconutPalmImporter, Form, Geometry | Vertex, Tri, Quad, Join, Finish, Axis, Radius, Radial, YoungStem, YoungPalm, Spine, OnImportAsset, Range, SpineTangent, Blade, Ellipsoid | BezierStairView, CoconutPalm, CurtainLinen, LagoonRootedBlade |
| [CoralBayNext.Editor.asmdef](../../CoralBayNext/Editor/CoralBayNext.Editor.asmdef) | 7 |  |  |  |
| [CurvedFurnitureAssets.cs](../../CoralBayNext/Editor/CurvedFurnitureAssets.cs) | 92 | CurvedFurnitureAssets | Load, Bake, Fabric, Make |  |

## Editor/GoodWater

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [GoodWater.Editor.asmdef](../../CoralBayNext/Editor/GoodWater/GoodWater.Editor.asmdef) | 7 |  |  |  |
| [GoodWaterCloudVolume.cs](../../CoralBayNext/Editor/GoodWater/GoodWaterCloudVolume.cs) | 223 | GoodWaterCloudVolume | Build, Range, BuildCloudSheets, Ribbon, SheetNoise, CellularPeak, Plume, Noise, Row, Hash |  |
| [GoodWaterSetup.cs](../../CoralBayNext/Editor/GoodWater/GoodWaterSetup.cs) | 166 | GoodWaterSetup | Create, BuildMesh, Open | GoodWaterCloudVolume, GoodWaterSpectrum, IslandMeadowBrush |
| [GoodWaterSpectrum.cs](../../CoralBayNext/Editor/GoodWater/GoodWaterSpectrum.cs) | 111 | GoodWaterSpectrum | Build, Hash, Caustic | GoodWaterSetup |
| [IslandMeadowBrush.cs](../../CoralBayNext/Editor/GoodWater/IslandMeadowBrush.cs) | 99 | IslandMeadowBrush | Open, OnEnable, OnDisable, PlayState, ListenForUndo, OnUndo, OnGUI, EndStroke, SceneGUI |  |
| [PostmarkMeadowSurface.cs](../../CoralBayNext/Editor/GoodWater/PostmarkMeadowSurface.cs) | 120 | PostmarkMeadowSurface | Bake, BakeHeights, BakePatch |  |

## Editor

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [ItemMeshThumbnail.cs](../../CoralBayNext/Editor/ItemMeshThumbnail.cs) | 62 | ItemMeshThumbnail | Bake | CurvedFurnitureAssets, RattanPendantAssets, ReceptionBackdropAssets, TropicalGarden |
| [ItemPartPickerDrawer.cs](../../CoralBayNext/Editor/ItemPartPickerDrawer.cs) | 24 | ItemPartPickerDrawer | OnGUI |  |
| [RattanPendantAssets.cs](../../CoralBayNext/Editor/RattanPendantAssets.cs) | 146 | RattanPendantAssets | Load, Bake, Radial, Strip, Turn, Radius, Height, Make |  |
| [ReceptionBackdropAssets.cs](../../CoralBayNext/Editor/ReceptionBackdropAssets.cs) | 148 | ReceptionBackdropAssets | Load, Build, Panel, Add, Bake |  |
| [SeabedMeadowBrush.cs](../../CoralBayNext/Editor/SeabedMeadowBrush.cs) | 281 | SeabedMeadowBrush | Open, OnEnable, OnDisable, UseStage, UseSelection, UndoPaint, OnGUI, CreateFromSelection, EditCanvas, SaveCanvas, FinishStroke, SceneGui |  |

## Editor/Setup

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [BoardwalkSetup.cs](../../CoralBayNext/Editor/Setup/BoardwalkSetup.cs) | 25 | BoardwalkSetup | Install | IslandBuildingSetup |
| [ConstructionListSetup.cs](../../CoralBayNext/Editor/Setup/ConstructionListSetup.cs) | 79 | ConstructionListSetup | Install, SetInitialPrices, SetHouseGroupPrices, Box, Label, Button |  |
| [EnvironmentHierarchySetup.cs](../../CoralBayNext/Editor/Setup/EnvironmentHierarchySetup.cs) | 69 | EnvironmentHierarchySetup | Install, Range, Category |  |
| [HouseSetup.cs](../../CoralBayNext/Editor/Setup/HouseSetup.cs) | 62 | HouseSetup | Source, CopyArt, AddSource, Box, CreateHousePrefab, Install | IslandBuildingSetup |
| [HouseStructureSetup.cs](../../CoralBayNext/Editor/Setup/HouseStructureSetup.cs) | 106 | HouseStructureSetup | MakeEastWallWhole, Install |  |
| [HouseUpperFloorSetup.cs](../../CoralBayNext/Editor/Setup/HouseUpperFloorSetup.cs) | 47 | HouseUpperFloorSetup | Install |  |
| [HouseWallVisibilitySetup.cs](../../CoralBayNext/Editor/Setup/HouseWallVisibilitySetup.cs) | 34 | HouseWallVisibilitySetup | Install |  |
| [IslandBuildingSetup.cs](../../CoralBayNext/Editor/Setup/IslandBuildingSetup.cs) | 102 | IslandBuildingSetup | AttachBuildPanel, Install, Box, Label, Button, Field |  |
| [IslandNatureSetup.cs](../../CoralBayNext/Editor/Setup/IslandNatureSetup.cs) | 76 | IslandNatureSetup | Install, EnsureFishLayer, ConfigureSites, Child, GetOrAdd, Rect, Box, Label, Button, AddRange | EnvironmentHierarchySetup |
| [ItemChoiceSetup.cs](../../CoralBayNext/Editor/Setup/ItemChoiceSetup.cs) | 66 | ItemChoiceSetup | Install, CreateCard, ConfigureGrid |  |
| [LocalSaveTools.cs](../../CoralBayNext/Editor/Setup/LocalSaveTools.cs) | 52 | LocalSaveTools | ClearLocalSaves, DeleteSaveFiles |  |
| [ManagerScopesSetup.cs](../../CoralBayNext/Editor/Setup/ManagerScopesSetup.cs) | 71 | ManagerScopesSetup | Install, Root, Child, GetOrAdd |  |
| [NatureProfileSetup.cs](../../CoralBayNext/Editor/Setup/NatureProfileSetup.cs) | 42 | NatureProfileSetup | AddFishToEnvironments |  |
| [PostmarkPoolVilla.cs](../../CoralBayNext/Editor/Setup/PostmarkPoolVilla.cs) | 136 | PostmarkPoolVilla | Place, World, Attach, AttachPlatform, AddVilla, Align |  |
| [ReefBankImporter.cs](../../CoralBayNext/Editor/Setup/ReefBankImporter.cs) | 420 | Outcrop, Recipe, ReefBankImporter | OnImportAsset, Outcrop, Range, Radial, Vertex, Join, Cap, Boulder, Plate, Limb, Bush, Build, BuildButtress, BuildLagoonStone, BuildFringeCoral, BuildSeaweed, Stipe, BuildSmallColony, FinishMesh | IslandReefGardens, ReefScatterImporter |
| [ReefFishImporter.cs](../../CoralBayNext/Editor/Setup/ReefFishImporter.cs) | 144 | Habitat, Layout, ReefFishImporter | OnImportAsset, FishShape, Vertex, Fin | BezierStairPathTool, BezierStairView, BuildingMeshBuilder, CeilingTimber |
| [ReefScatterImporter.cs](../../CoralBayNext/Editor/Setup/ReefScatterImporter.cs) | 139 | Layout, Placement, ReefScatterImporter, Tile | OnImportAsset, Child, Render, SetLevels | BezierStairPathTool, BezierStairView, BuildingLayout, BuildingMeshBuilder |
| [WaterPropSetup.cs](../../CoralBayNext/Editor/Setup/WaterPropSetup.cs) | 36 | WaterPropSetup | Build |  |
| [WaterSlideSetup.cs](../../CoralBayNext/Editor/Setup/WaterSlideSetup.cs) | 23 | WaterSlideSetup | Install | IslandBuildingSetup |
| [YachtSetup.cs](../../CoralBayNext/Editor/Setup/YachtSetup.cs) | 36 | YachtSetup | Install |  |
| [YachtUISetup.cs](../../CoralBayNext/Editor/Setup/YachtUISetup.cs) | 87 | YachtUISetup | Rebuild, Create, Rect, Image, Panel, Label, Button, Input, Navigate | YachtSetup |

## Editor

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [TropicalGarden.cs](../../CoralBayNext/Editor/TropicalGarden.cs) | 930 | Shape, TropicalGarden | Sprigs, Leaf, Cluster, Range, BarkMasks, Hash, Noise, Tint, BindBrushSite, Shape, R, Ring, Vertex, Quad, Branch, ShadeCanopy, Gradient, Spray, HibiscusBloom, BloomSite, Crown, Limb, Shoot, RainTree, PlumeriaFlower, Rosette, Frangipani, Shrub, Border, YoungTree, Seedling, Finish, Bake, BakeYoungPlants, BakeItems | CurtainLinen, GoodWaterCutouts, HouseEditorUI.PlatformOutline, HouseOutlinePresetIcon |

## Resources

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [LagoonRootedBlade.shader](../../CoralBayNext/Resources/LagoonRootedBlade.shader) | 201 | Attributes, Varyings | StalkBend, Vert, Depth, CoralBayNext/Lagoon Rooted Blade, Forward, DepthOnly, DepthNormals | ClearWindowGlass, CoconutPalm, ConicalPalmThatch, CurtainLinen |
| [SelectionOutline.shader](../../CoralBayNext/Resources/SelectionOutline.shader) | 70 | Attributes, Varyings | Vert, Frag, Hidden/CoralBayNext/SelectionOutline | ClearWindowGlass, CoconutPalm, ConicalPalmThatch, CurtainLinen |
| [UpperFloorPreview.shader](../../CoralBayNext/Resources/UpperFloorPreview.shader) | 30 |  | CoralBayNext/UpperFloorPreview |  |
| [WallShadowCoverage.shader](../../CoralBayNext/Resources/WallShadowCoverage.shader) | 35 |  | Frag, Hidden/CoralBayNext/WallShadowCoverage, ShadowCaster |  |

## Runtime/BuildingContent

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [BuildingDefinition.cs](../../CoralBayNext/Runtime/BuildingContent/BuildingDefinition.cs) | 41 | BuildingDefinition | AcceptsSavedNode, CanReplaceWith, HasTag | ArrivalDirector, ArrivalGuidance, ArrivalStationery, BalconyEdgeProvider |
| [BuildingItemCatalog.cs](../../CoralBayNext/Runtime/BuildingContent/BuildingItemCatalog.cs) | 41 | BuildingItemCatalog | Invalidate, OnEnable, OnValidate, FindDefinition, Find, Register, Contains, ReplacementsFor, ReplacementDefinitions, Validate | ArrivalDockTests, ArrivalEconomyTests, BalconyLayoutTests, BuildingArchitectureTests |
| [BuildingItemDefinition.cs](../../CoralBayNext/Runtime/BuildingContent/BuildingItemDefinition.cs) | 75 | BuildingItemDefinition, ItemPartPickerAttribute | CreateNode, Initialize, CanReplaceWith, AcceptsSavedNode | ArrivalDockDefinition, BoardwalkDefinition, BuildingArchitectureTests, BuildingItemCatalog |
| [BuildingItemViewFactory.cs](../../CoralBayNext/Runtime/BuildingContent/BuildingItemViewFactory.cs) | 33 | BuildingItemViewFactory, IBuildingItemSetup, IBuildingItemViewPart | CreateView | BezierWindow, CurvedFurniture, GroundSupportPattern, IslandBuildingEditor |
| [BuildingWorldData.cs](../../CoralBayNext/Runtime/BuildingContent/BuildingWorldData.cs) | 82 | BuildingWorldData | BuildingWorldData, Find, DefinitionExists, DefinitionForNode, DisplayName, CanRestore, ReadAsync, ReadSavedLayout, NotifySaved, FacilityIncomePerMinute | ArrivalEconomyTests, ArrivalVoyage, BuildingArchitectureTests, EconomyManager |
| [CompletedLayout.cs](../../CoralBayNext/Runtime/BuildingContent/CompletedLayout.cs) | 30 | CompletedLayout | CompletedLayout, Includes | BuildingWorldData, EconomyManager, ItemCompositionTests |
| [CoralBayNext.Runtime.asmref](../../CoralBayNext/Runtime/BuildingContent/CoralBayNext.Runtime.asmref) | 3 |  |  |  |
| [IBuildingPlacementTool.cs](../../CoralBayNext/Runtime/BuildingContent/IBuildingPlacementTool.cs) | 18 | IBuildingPlacementTool, IWalkPointPlacementTool |  | BezierStairDefinition, BezierStairHandler, BuildingDefinition, BuildingItemDefinition |
| [MountableSurface.cs](../../CoralBayNext/Runtime/BuildingContent/MountableSurface.cs) | 47 | MountableSurface | RegisterGenerated, OnEnable, OnDisable, Pick | BuildingMeshBuilder, BuildingMounts, TropicalGarden |
| [NodeView.cs](../../CoralBayNext/Runtime/BuildingContent/NodeView.cs) | 21 | NodeView | SetParts, Apply, HasTag, Bind | ArrivalDirector, ArrivalVoyage, BalconyLayoutTests, BoardwalkPathEditor |
| [SurfaceTagSource.cs](../../CoralBayNext/Runtime/BuildingContent/SurfaceTagSource.cs) | 13 | SurfaceTagSource | HasTag |  |

## Runtime/BuildingDataSystem/Anchors

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [AnchorReferenceValidation.cs](../../CoralBayNext/Runtime/BuildingDataSystem/Anchors/AnchorReferenceValidation.cs) | 59 | AnchorReferenceValidation | Validate, InvalidPaths, DependsOn | BoardwalkPathEditor, BuildingDocument.Recovery, BuildingLayout |

## Runtime/BuildingDataSystem

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [CoralBayNext.Model.asmdef](../../CoralBayNext/Runtime/BuildingDataSystem/CoralBayNext.Model.asmdef) | 6 |  |  |  |

## Runtime/BuildingDataSystem/Core

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [AreaNode.cs](../../CoralBayNext/Runtime/BuildingDataSystem/Core/AreaNode.cs) | 90 | AreaCodec, AreaLayerCodec, AreaLayerKind, AreaLayerNode, AreaNode | RotateHeading, Copy, AddLayer, Selection, AcceptsChild, Create, Validate, Write, Read, AcceptsReparentedChild, AllowsReparenting | BoardwalkBuildingHandler, BuildingArchitectureTests, BuildingLayoutCommands, BuildingWorldData |
| [BuildingDocument.Recovery.cs](../../CoralBayNext/Runtime/BuildingDataSystem/Core/BuildingDocument.Recovery.cs) | 61 | BuildingDocument | RecoverSavedNodes, IsBadRecord | AnchorReferenceValidation, AreaNode, ArrivalDirector, ArrivalDockTests |
| [BuildingHistory.cs](../../CoralBayNext/Runtime/BuildingDataSystem/Core/BuildingHistory.cs) | 71 | BuildingHistory, Edit | Merge, Swap, Record, Undo, Redo, Clear | BuildActionIcon, BuildingPropertiesUI, BuildingSession, CurvePathEditorUI |
| [BuildingLayout.cs](../../CoralBayNext/Runtime/BuildingDataSystem/Core/BuildingLayout.cs) | 295 | BuildingDocument, BuildingNode, GroupNode, NodeTransform, SpatialNode | Copy, CanAlignWith, HasPart, RotateHeading, IndexCommitted, IndexReferences, References, SubtreeIds, DescendantIds, RemoveSubtrees, ReferencingNodes, IsIndependentLeaf, ApplySavedItem, InsertItem, RemoveItem, Find, Require, Children, World, PlacementHeading, RotateGroupHeadings, RemoveNodes, SetWorld, IsInside, ItemsIn, Center, CenterOf, TransformGroup, AcceptsChild, AcceptsReparentedChild, Reparent, ValidateNode, ValidateNewItem, Validate, ValidateAndIndex, ValidateLayout, Finite | AnchorReferenceValidation, AreaNode, ArrivalDirector, ArrivalDockDefinition |
| [BuildingNodeConverter.cs](../../CoralBayNext/Runtime/BuildingDataSystem/Core/BuildingNodeConverter.cs) | 61 | BuildingNodeConverter | CanConvert, WriteJson, ReadJson | BuildingLayout |
| [BuildingSession.cs](../../CoralBayNext/Runtime/BuildingDataSystem/Core/BuildingSession.cs) | 286 | BuildingSession | WithUpdateScope, NotifyChanged, DispatchChanged, EnsureEditable, Transaction, SetPose, BuildingSession, Execute, CommitCandidate, ExecuteAutomatic, CreateAssembly, EditAssembly, ApplyAssembly, EditLeaf, ApplyLeaf, AppendForSave, RollbackAppend, ClearHistory, Load, Undo, Redo, Replay, Add, Group, Ungroup, Delete, CopyWithIds, Duplicate | ArrivalDockTests, ArrivalThought, BalconyLayoutTests, BezierStairHandler |
| [ItemNode.cs](../../CoralBayNext/Runtime/BuildingDataSystem/Core/ItemNode.cs) | 130 | ItemNode, ItemPart, ItemPartKeyAttribute, ItemParts | Has, RequirePart, AddPart, RemovePart, Ensure, EditShape, Copy, ItemPartKeyAttribute, Validate, Accepts, Remap, Detach, Fields, ItemParts, Matches, Key, Create | ArrivalDockDefinition, ArrivalDockTests, ArrivalThought, AttachmentParts |
| [ItemNodeCodec.cs](../../CoralBayNext/Runtime/BuildingDataSystem/Core/ItemNodeCodec.cs) | 107 | ItemNodeCodec | Create, MovesChildren, AcceptsChild, Validate, RemapCopiedReferences, References, DetachRemoved, Write, Read |  |
| [PlatformOutline.cs](../../CoralBayNext/Runtime/BuildingDataSystem/Core/PlatformOutline.cs) | 309 | Knot, PlatformOutline | PlatformOutline, SpanCount, OpenPath, Rectangle, Triangle, Polygon, SameShape, Copy, OccupiedSide, NextSide, PreviousSide, At, SnapSpans, Station, RemapFrom, Evaluate, Split, TryRemove, Move, FitSide, Position, Direction, Handle, Reflect, Sample, WindowPoints, Valid, Cross, Encode, Decode | BezierStairPathTool, BezierWindow, BuildingArchitectureTests, CurvedFurniture |
| [PoolAssembly.cs](../../CoralBayNext/Runtime/BuildingDataSystem/Core/PoolAssembly.cs) | 65 | PoolAssembly | Fit, Edge, Split, EditBasin | BuildingArchitectureTests, CurvedPool, FurnishedBuildingPreset, HouseBuildingHandler |
| [SpecialNodeCodec.cs](../../CoralBayNext/Runtime/BuildingDataSystem/Core/SpecialNodeCodec.cs) | 63 | SpecialNodeCodec, SpecialNodeCodecs | Validate, AcceptsChild, AllowsReparenting, AcceptsReparentedChild, MoveDescendantsWhenDuplicated, References, DetachRemoved, ValidateIndividual, FindConflicts, MovesChildren, RemapCopiedReferences, AfterDocumentEdited, WriteVector, ReadVector, Discover, Find | AreaNode, AttachmentParts, BezierStairNode, BoardwalkNodeCodec |
| [WorldPose.cs](../../CoralBayNext/Runtime/BuildingDataSystem/Core/WorldPose.cs) | 13 | WorldPose | WorldPose, Point, InversePoint | BalconyLayoutTests, BuildingArchitectureTests, BuildingLayout, BuildingSession |

## Runtime/BuildingDataSystem/ItemParts

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [AttachmentParts.cs](../../CoralBayNext/Runtime/BuildingDataSystem/ItemParts/AttachmentParts.cs) | 167 | CurtainPart, PassageLandingLink, PassagePart, SuspensionAnchor, SuspensionPart, VolumeHandlesPart | Write, Read, Validate, Copy, Remap, Release, Detach, Accepts, Occupant, PassageLandingLink | BuildingArchitectureTests, BuildingItemDefinition, BuildingLayoutCommands, BuildingMounts |
| [PlatformHierarchy.cs](../../CoralBayNext/Runtime/BuildingDataSystem/ItemParts/PlatformHierarchy.cs) | 29 | BuildingDocument | PlatformDescendants, PlatformChain | AnchorReferenceValidation, AreaNode, ArrivalDirector, ArrivalDockTests |
| [SurfaceParts.cs](../../CoralBayNext/Runtime/BuildingDataSystem/ItemParts/SurfaceParts.cs) | 24 | ChildSurfacePart, FootprintPart, SurfacePart | Read, Write | IslandBuildingEditor |
| [WaterParts.cs](../../CoralBayNext/Runtime/BuildingDataSystem/ItemParts/WaterParts.cs) | 185 | DeckPart, DryVolumePart, FurniturePathPart, IChildSurface, IFootprintHandles, IShapeAssembly, IVolumeHandles, LadderPart, OutlinePart, PlatformPart, PoolLadderPart, PoolPart, WindowOutlinePart | Copy, Validate, Write, Read, FurniturePathPart, Accepts, EditShape, PoolLadderPart | AttachmentParts, BezierWindow, BuildingArchitectureTests, BuildingItemDefinition |

## Runtime/Economy

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [ConstructionLayout.cs](../../CoralBayNext/Runtime/Economy/ConstructionLayout.cs) | 36 | ConstructionLayout | ConstructionLayout, ParentOf, Describe | EconomyManager |
| [CoralBayNext.Runtime.asmref](../../CoralBayNext/Runtime/Economy/CoralBayNext.Runtime.asmref) | 3 |  |  |  |
| [EconomyManager.cs](../../CoralBayNext/Runtime/Economy/EconomyManager.cs) | 213 | EconomyManager | FlushLayoutWrites, GetIsland, PendingCount, Completed, EconomyManager, Owns, HasReceipt, TryPurchase, PublishOnce, OnLayoutSaved, EnsureAvailable, Income, CompleteConstruction, CommitEconomy, CommitLayout, TryPreviewLeaf, PreviewLayout, NotifyChanged, Advance, Collect, AddMoney, SetConstructionPaused, Save, Dispose | ArrivalEconomyTests, ArrivalFlow, ArrivalVoyage, BuildingWorldData |
| [GlobalEconomyManager.cs](../../CoralBayNext/Runtime/Economy/GlobalEconomyManager.cs) | 28 | GlobalEconomyManager | Initialize, Update, Save, OnApplicationPause, OnApplicationQuit, OnDestroy | ArrivalFlow, ArrivalWalletDebugButton, ConstructionListPanel, InspirationLandmarkTests |

## Runtime/EditorSystem

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [BuildingEditorFactory.cs](../../CoralBayNext/Runtime/EditorSystem/BuildingEditorFactory.cs) | 135 | BuildingEditorFactory, INodeViewFactory, ISelectionEditor | BuildingEditorFactory, Registered, Register, For, CreateView, Present, PresentSelection, PresentActions, Release, Contains | BuildingArchitectureTests, BuildingItemViewFactory, BuildingLayoutCommands, IslandBuildingEditor |
| [CoralBayNext.BuildingEditor.asmdef](../../CoralBayNext/Runtime/EditorSystem/CoralBayNext.BuildingEditor.asmdef) | 8 |  |  |  |

## Runtime/GodView

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [CoralBayNext.Runtime.asmref](../../CoralBayNext/Runtime/GodView/CoralBayNext.Runtime.asmref) | 3 |  |  |  |
| [GodViewMarker.cs](../../CoralBayNext/Runtime/GodView/GodViewMarker.cs) | 50 | GodViewMarker | OnEnable, OnDisable, Present, CloseDetails, CloseOtherDetails | InspirationLandmarkTests, IslandGameSession, SunriseWatchSpot, ViewpointOverlay |
| [IslandExposureFeature.cs](../../CoralBayNext/Runtime/GodView/IslandExposureFeature.cs) | 100 | Data, IslandExposureFeature, Meter | Create, AddRenderPasses, Dispose, Meter, Release, Set, RecordRenderGraph, Draw | ArrivalDockTests, ArrivalEconomyTests, BalconyLayoutTests, BuildingArchitectureTests |
| [IslandOrbitCamera.cs](../../CoralBayNext/Runtime/GodView/IslandOrbitCamera.cs) | 440 | IslandOrbitCamera | OnValidate, Start, OnDestroy, OnOpened, OnClosed, StartFlight, BeginCeiling, EndCeiling, OnDisable, Flight, LookAtCeiling, LateUpdate, HandleMouse, CurrentSelectionPivot, FrameFloor, Zoom, HandleKeyboard, Apply | ArrivalVoyage, HouseEditorUI, HouseEditorUI.ScopeFinishes, IslandBuildingEditor |
| [ViewpointOverlay.cs](../../CoralBayNext/Runtime/GodView/ViewpointOverlay.cs) | 71 | ViewpointOverlay | Bind, Show, CloseDetails, SetDetails, Project | ArrivalStationery, GodViewMarker |
| [ViewpointRanges.cs](../../CoralBayNext/Runtime/GodView/ViewpointRanges.cs) | 75 | ViewpointRanges | Project, OnPopulateMesh, Ring, Stroke | ViewpointOverlay |

## Runtime/GoodWater

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [BlueBayRenderQualityManager.cs](../../CoralBayNext/Runtime/GoodWater/BlueBayRenderQualityManager.cs) | 76 | BlueBayRenderQualityManager | LateUpdate, OnDisable, SetDenseGrass, ExtraLayer | GoodWaterSetup, GoodWaterShoreHistory, GoodWaterSurface |
| [GoodWater.Runtime.asmdef](../../CoralBayNext/Runtime/GoodWater/GoodWater.Runtime.asmdef) | 6 |  |  |  |
| [GoodWaterBeachWalk.cs](../../CoralBayNext/Runtime/GoodWater/GoodWaterBeachWalk.cs) | 136 | GoodWaterBeachWalk | Start, OnEnable, OnDisable, Update, WaterDepth, UpdateCarriedWater, MovePlayer, LateUpdate, FollowPlayer |  |
| [GoodWaterCaustics.cs](../../CoralBayNext/Runtime/GoodWater/GoodWaterCaustics.cs) | 121 | GoodWaterCaustics | GoodWaterCaustics, Map, DrawRegion, Render, Release | GoodWaterSurface |
| [GoodWaterContacts.cs](../../CoralBayNext/Runtime/GoodWater/GoodWaterContacts.cs) | 249 | Contact, GoodWaterContacts | Tick, TickBobbing, Register, Emit, Bind, Arrival, BobFront, BobWidth, Height | CoreOccupancyQuery, GoodWaterSurface, RefreshmentTray |
| [GoodWaterCutouts.cs](../../CoralBayNext/Runtime/GoodWater/GoodWaterCutouts.cs) | 211 | GoodWaterCutouts, Row | Planes, ReadPart, WaterlineDistance, Measure, Bind, CompareHeight, WriteRow, Add, ReleaseTexture, Release | BuildingArchitectureTests, ConstructionListSetup, GoodWaterCloudVolume, GoodWaterSurface |
| [GoodWaterDayNight.cs](../../CoralBayNext/Runtime/GoodWater/GoodWaterDayNight.cs) | 95 | GoodWaterDayNight | OnEnable, ConfigurePreview, LateUpdate, OnDisable |  |
| [GoodWaterDivePass.cs](../../CoralBayNext/Runtime/GoodWater/GoodWaterDivePass.cs) | 47 | DrawData, GoodWaterDivePass | GoodWaterDivePass, RecordRenderGraph | GoodWaterSurface |
| [GoodWaterFootprintAtlas.cs](../../CoralBayNext/Runtime/GoodWater/GoodWaterFootprintAtlas.cs) | 215 | GoodWaterFootprintAtlas | ForGround, Target, Display, Stamp, Reserve, Draw, Release | GoodWaterSurface |
| [GoodWaterGrid.cs](../../CoralBayNext/Runtime/GoodWater/GoodWaterGrid.cs) | 28 | GoodWaterGrid | MakeAxis | GoodWaterSetup |
| [GoodWaterObstacles.cs](../../CoralBayNext/Runtime/GoodWater/GoodWaterObstacles.cs) | 180 | GoodWaterObstacles | GoodWaterObstacles, Target, Update, ReleaseTargets, Destroy, Release | GoodWaterSurface |
| [GoodWaterSandTracks.cs](../../CoralBayNext/Runtime/GoodWater/GoodWaterSandTracks.cs) | 109 | GoodWaterSandTracks, Resident | Reset, UpdateMoisture, Record, Resident, Tick, StampTrail | CatchFarewell, GoodWaterBeachWalk, GoodWaterSurface, IslandResident |
| [GoodWaterShoreHistory.cs](../../CoralBayNext/Runtime/GoodWater/GoodWaterShoreHistory.cs) | 346 | GoodWaterShoreHistory | HistoryMatrix, Find, Create, Update, UpdateDetail, ReleaseDetail, PrepareStamp, WriteWetness, DrawWetStamp, BindSand, Release, DestroyTarget | GoodWaterSurface |
| [GoodWaterSurface.cs](../../CoralBayNext/Runtime/GoodWater/GoodWaterSurface.cs) | 785 | AtlasResolution, CameraState, CausticView, ClosePrecision, GoodWaterSurface | ApplyEnvironment, HasTag, ShoreMapping, WriteSandWetness, WriteSandStep, ReleaseFootprints, SetVoyageTimeLag, ConfigureOpenSea, CreateWalkerTracks, WaveOffset, BeginWalk, ResetInteraction, EndWalk, LateUpdate, UpdateSandTracks, SwimmingHand, WadingLeg, PreviewWaves, OnEnable, OnDisable, DestroyOwned, ReleaseTexture, Restore, EndCamera, BeginCamera, RenderReflection, SampleHeight, UndisturbedHeight, ShoreElevation, BreakerElevation, SwellRestPosition, WaveFlow, HullDistance, SwellHeight, Ramp, QuietHeight | BlueBayRenderQualityManager, GoodWaterBeachWalk, GoodWaterContacts, GoodWaterDayNight |
| [GoodWaterWadingPatch.cs](../../CoralBayNext/Runtime/GoodWater/GoodWaterWadingPatch.cs) | 353 | GoodWaterWadingPatch | GoodWaterWadingPatch, Release, Advance, Shift, Horizontal, RecordWakePath, PublishSurface, SwimStroke, ApplyContact, Propagate, Height, CubicWeights, Bind | GoodWaterSurface |
| [IslandMeadowCanvas.cs](../../CoralBayNext/Runtime/GoodWater/IslandMeadowCanvas.cs) | 237 | IslandMeadowCanvas | UV, Hit, OnEnable, Bind, Release, OnDisable, ReleaseTile, Reload, CopyMask, RestoreMask, BeginStroke, Stroke, Upload, BuildTile, Random01, Surface, MakeMesh | IslandMeadowBrush, MeadowBrushPlayer |
| [MeadowBrushPlayer.cs](../../CoralBayNext/Runtime/GoodWater/MeadowBrushPlayer.cs) | 166 | MeadowBrushPlayer | Start, PlaceCamera, Save, EndStroke, OnDisable, OnApplicationFocus, Update, OnGUI, DrawRing |  |

## Runtime/IslandConstruction

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [AreaCeiling.cs](../../CoralBayNext/Runtime/IslandConstruction/AreaCeiling.cs) | 7 | AreaCeiling |  | IslandBuildingEditor |
| [CoralBayNext.Runtime.asmref](../../CoralBayNext/Runtime/IslandConstruction/CoralBayNext.Runtime.asmref) | 3 |  |  |  |

## Runtime/IslandConstruction/Handbook

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [BuildCategorySidebar.cs](../../CoralBayNext/Runtime/IslandConstruction/Handbook/BuildCategorySidebar.cs) | 88 | BuildCategorySidebar, Category, ShortcutRule | AddShortcut, Bind, FirstAvailable, Shortcuts, Icon, Caption, Present | BuildingDefinition, EnvironmentHierarchySetup, HandbookShortcut, IslandBuildingEditor |
| [BuildToolBarView.cs](../../CoralBayNext/Runtime/IslandConstruction/Handbook/BuildToolBarView.cs) | 89 | BuildToolBarView | Hover, Leave, RefreshHint, Awake, Present | BuildToolCaption, IslandBuildingEditor.Tools |
| [BuildToolCaption.cs](../../CoralBayNext/Runtime/IslandConstruction/Handbook/BuildToolCaption.cs) | 18 | BuildToolCaption | SetCaption, Awake, OnPointerEnter, OnPointerExit, OnDisable | BuildToolBarView, IslandBuildingEditor.Tools |
| [BuildWorkspaceFit.cs](../../CoralBayNext/Runtime/IslandConstruction/Handbook/BuildWorkspaceFit.cs) | 33 | BuildWorkspaceFit | OnEnable, OnDisable, Fit |  |
| [CatalogCardDrag.cs](../../CoralBayNext/Runtime/IslandConstruction/Handbook/CatalogCardDrag.cs) | 102 | CatalogCardDrag | Bind, OnInitializePotentialDrag, OnBeginDrag, InsideList, OnDrag, StartPickup, EndScroll, LeaveCard, OnEndDrag, OnDisable | HandbookItemGrid, IslandBuildingEditor, ItemChoiceSetup |
| [HandbookItemGrid.cs](../../CoralBayNext/Runtime/IslandConstruction/Handbook/HandbookItemGrid.cs) | 105 | HandbookItemGrid | HandbookItemGrid, SetItems, RefreshWindow, TakeCard, Highlight | IslandBuildingEditor |
| [HandbookShortcut.cs](../../CoralBayNext/Runtime/IslandConstruction/Handbook/HandbookShortcut.cs) | 42 | HandbookShortcut | Bind, Show, OnPointerEnter, OnPointerExit, OnSelect, OnDeselect, OnDisable, ShowTip | BuildCategorySidebar, HouseEditorUI, IslandBuildingEditor.Handbook |
| [IslandHierarchyRow.cs](../../CoralBayNext/Runtime/IslandConstruction/Handbook/IslandHierarchyRow.cs) | 97 | IslandHierarchyRow | OnBeginDrag, OnDrag, OnEndDrag, OnDrop, Bind, BindCollection, Assign, Show | IslandBuildingEditor |
| [ItemChoiceCard.cs](../../CoralBayNext/Runtime/IslandConstruction/Handbook/ItemChoiceCard.cs) | 44 | ItemChoiceCard | Highlight, Bind | HandbookItemGrid, HouseEditorUI, IslandBuildingEditor, ItemChoiceSetup |

## Runtime/IslandConstruction/Interaction

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [BuildingLayoutCommands.cs](../../CoralBayNext/Runtime/IslandConstruction/Interaction/BuildingLayoutCommands.cs) | 328 | BuildingLayoutCommands, PlacementCopy | BuildingLayoutCommands, PlacementCopy, Move, Instantiate, Place, Create, PlaceWalkIn, IsWallFixture, PreparePlacement, PlacementHeight, CreateItem, AddAttachedItem, Remove, RemoveFromDocument, ParentForSurface, ParentForMount | IslandBuildingEditor, IslandBuildingEditor.PlacementPreview, IslandBuildingEditor.Tools |
| [FixedBuildingProfiles.cs](../../CoralBayNext/Runtime/IslandConstruction/Interaction/FixedBuildingProfiles.cs) | 241 | Axes, BakedMembers, FixedBuildingProfiles, Member, Pivot, Trim | Attach, Bind, BindMeshes, LateUpdate, Refresh, OnDestroy, AxisLengths, Member, BakedMembers, Find, Release | AnemoneContact, BuildingArchitectureTests, BuildingItemViewFactory, BuildingMeshBuilder |
| [IIslandItemWriter.cs](../../CoralBayNext/Runtime/IslandConstruction/Interaction/IIslandItemWriter.cs) | 56 | IIslandItemWriter, IslandBuildingEditor, IslandItemPlacement | SaveItem | ArrivalIslandWorld, ArrivalThought, BezierStairDefinition, BoardwalkPathEditor |
| [IWalkConstruction.cs](../../CoralBayNext/Runtime/IslandConstruction/Interaction/IWalkConstruction.cs) | 15 | IWalkConstruction |  | IslandBuildingEditor.Outline, IslandBuildingEditor.WalkPlacement, WalkBackpack, WalkBackpack.Grid |
| [SelectionTransformHandles.cs](../../CoralBayNext/Runtime/IslandConstruction/Interaction/SelectionTransformHandles.cs) | 479 | HandleScaleMode, HandleTransformResult, RotationRing, SelectionTransformHandles | ModeFor, Gui, Refresh, BoundsFor, Point, NearestPointDistance, SegmentDistance, Pick, CornerDirection, Begin, Drag, TryScale, Limit, Valid, ResizeFactor, ResizeFootprint, Position, End, Cancel, OnGUI, DrawLine, ScreenPoint, Project, Offset, DistanceToRim, Hit, Draw, Stroke, Marker, IsOuterEdge | BuildingArchitectureTests, HouseEditorUI, IslandBuildingEditor, IslandBuildingEditor.Tools |
| [SpecialBuildingHandler.cs](../../CoralBayNext/Runtime/IslandConstruction/Interaction/SpecialBuildingHandler.cs) | 109 | SpecialBuildingHandler | PrepareInitialView, CreatePanel, UpdateUI, ReleaseUI, CreateReplacement, ReplacementRemovals, SupportsDefinition, SyncView, ChildParent, CanAddChildren, IsContainer, CanOpenInventory, ShowProperties, RedirectSelection, AllowScale, ShowTransformHandles, BeginPlacedItemEdit, HandleSelectionAction, RefreshActions, RefreshContext, AcceptsChild, PreparePlacement, TryResolvePlacement, TryGetDragPlane, ConstrainManipulation, Bind, CloseEditor, RefreshSelection, ValidateConfiguration, FindAnchor, ApplyPose | BuildingDefinition, BuildingLayoutCommands, CurvePathBuildingHandler, CurvePathEditorUI |
| [SpecialEditorUIView.cs](../../CoralBayNext/Runtime/IslandConstruction/Interaction/SpecialEditorUIView.cs) | 14 | SpecialEditorUIView | SetSelected | BoardwalkSetup, BuildingDefinition, CurvePathEditorUI, HouseBlockEditorUI |

## Runtime/IslandConstruction

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [IslandBuildingEditor.Alignment.cs](../../CoralBayNext/Runtime/IslandConstruction/IslandBuildingEditor.Alignment.cs) | 205 | IAlignmentFootprint, IslandBuildingEditor | AlignOnGround, Consider, Feature, SnapDistance, TryFootprint, AddGuide, OnGUI | ArrivalIslandWorld, ArrivalThought, BezierStairDefinition, BoardwalkPathEditor |
| [IslandBuildingEditor.AreaContext.cs](../../CoralBayNext/Runtime/IslandConstruction/IslandBuildingEditor.AreaContext.cs) | 127 | IslandBuildingEditor | ActiveAreaLayer, ClearAreaContext, PresentAreaContext, BindAreaBar, Copy | ArrivalIslandWorld, ArrivalThought, BezierStairDefinition, BoardwalkPathEditor |
| [IslandBuildingEditor.cs](../../CoralBayNext/Runtime/IslandConstruction/IslandBuildingEditor.cs) | 1673 | IslandBuildingEditor | FindDefinition, DisplayName, Available, ReplacementsFor, DuplicateSelection, DeleteSelection, TryGetOrbitPivot, TryFloorBounds, CreateEditorFactory, HandlerFor, InteractionHandlers, ApplyPose, NodeDefinitionId, CanAddChildren, IsContainer, CanOpenInventory, RefreshSelection, SelectableNodeId, SelectNode, PickCurvePath, PathAt, Start, LoadIslandAsync, DefinitionExists, PlaceAt, CatalogYaw, InitialYaw, PlaceSelectedAt, BeginPlacement, PrepareCatalogPlacement, PickUpCatalogItem, CloseIsland, ClearSelectionHandles, OpenInventory, FinishEditing, NotifyLayoutRestored, BeginEditing, SetEditing, Run, ResetSavedLayout, Save, DefinitionForNode, ReadSavedLayoutAsync, ReadSavedLayout, FacilityIncomePerMinute, RestoreRailingJunctions, Reload, OnDestroy, OnEconomyChanged, UpdateConstructionBudget, FinalizeWalkPlacement, ApplyConstructionVisibility, RefreshHouseOpenings, RefreshNegativeSpaces, TryGetNodeObject, FindSocket, AnchorCell, ForgetAnchors, IndexAnchors, Add, SelectedEntrance, DrawConnectionPoints, DrawConnectionPoint, PickConnectionPoint, OpenConnectionChoices, TryFindAnchor, PreviewDocument, PreviewBoardwalks, CreateAnchorResolver, RestorePreview, ConsumeCurveInput, RefreshNetOpening, Update, ReleasePlacementDrag, FinishPointerPlacement, PlaceFromPointer, PlaceDeckRailings, FacingPlayer, FloorForSupport, TryPlacementPose, TryPlacementHit, IsWallMounted, ConstrainManipulation, FinishTransformHandles, Resize, TryGetHouseCenter, BeginObjectCenter, BeginDrag, UsesAnchors, AnchorsOnly, VerticalSlide, StartDragPlane, PreviewDrag, ReleaseDragGeometry, MoveSelection, FinishDrag, CancelDrag, CommitProperty, Duplicate, Delete, Group, Ungroup, ReplaceNode, Replace, BeginHierarchyDrag, EndHierarchyDrag, MoveHierarchyNode, RefreshHierarchy, Children, Listed, Row, BuildInventoryMenu, ShowInventoryChoices, PopulateInventory, BindCatalogCard, HighlightBookItem, ShowInventoryCategory, Refresh, ShowGroupHandle, ClearGroupHandle, BindHierarchy, SelectHierarchyRow, ToggleHierarchyBranch, HierarchyIcon, RevealHierarchyRow | ArrivalIslandWorld, ArrivalThought, BezierStairDefinition, BoardwalkPathEditor |
| [IslandBuildingEditor.CurveEdges.cs](../../CoralBayNext/Runtime/IslandConstruction/IslandBuildingEditor.CurveEdges.cs) | 420 | IslandBuildingEditor | ClipPlatformRail, CutGap, FollowBoardwalkEndpoints, Follow, Move, ShowSocketMove, PreviewSocketMove, ResolveBuildingConnections, ExpandConnectedDecks, CollectChangedPlatformEdges, PathsFollowing, PreserveKnotEdits, Guide, RefitEdgeAttachments, Remap, NewKnot | ArrivalIslandWorld, ArrivalThought, BezierStairDefinition, BoardwalkPathEditor |
| [IslandBuildingEditor.Handbook.cs](../../CoralBayNext/Runtime/IslandConstruction/IslandBuildingEditor.Handbook.cs) | 488 | BookPage, IslandBuildingEditor | PointerInsideHandbook, ShortcutTags, AvailableShortcutSections, Collect, PresentCategories, OpenCategoryShortcut, StructureBookFloor, CurrentPage, RememberBook, StartBook, ReadPage, OpenPage, DefaultBookScope, OpenScopedBook, ResetBookNavigation, HandleHandbookEscape, BackPage, ResumeBookAfterCancel, CloseBook, PaperButton, Caption, TopLeft, RegisterRightPanel, BindHandbook, QuickTab, SetBuildOptions, ToggleHandbook, PresentBuildHeader, RefreshPathShortcuts, PresentHandbook | ArrivalIslandWorld, ArrivalThought, BezierStairDefinition, BoardwalkPathEditor |
| [IslandBuildingEditor.ItemShapes.cs](../../CoralBayNext/Runtime/IslandConstruction/IslandBuildingEditor.ItemShapes.cs) | 227 | IslandBuildingEditor | SelectedPool, CancelWaterLevel, EditWaterLevel, DrawWaterLevel, ResetItemShape, CancelItemShapeDrag, RefreshOutlineEditMode, UpdateItemShape, Commit, Fits, DrawItemShape | ArrivalIslandWorld, ArrivalThought, BezierStairDefinition, BoardwalkPathEditor |
| [IslandBuildingEditor.Outline.cs](../../CoralBayNext/Runtime/IslandConstruction/IslandBuildingEditor.Outline.cs) | 100 | IslandBuildingEditor | LateUpdate, EnsureSelectionOutline, DrawHighlightedStructure, DrawSelection, DrawSelectionMesh | ArrivalIslandWorld, ArrivalThought, BezierStairDefinition, BoardwalkPathEditor |
| [IslandBuildingEditor.PlacementPreview.cs](../../CoralBayNext/Runtime/IslandConstruction/IslandBuildingEditor.PlacementPreview.cs) | 325 | IslandBuildingEditor, PreviewPart | RefreshSelectedOffsetGuide, ClearSelectedOffsetGuide, OnDisable, TryPlacementEdge, TryPickCurveEdge, PrepareRailingGuide, HighlightRailingEdge, HighlightRailingStart, PointerInWorld, UpdatePlacementPreview, DrawPlacementPreview, RenderParams, BuildSpecialPreview, BuildDocumentPreview, ClearPlacementPreview | ArrivalIslandWorld, ArrivalThought, BezierStairDefinition, BoardwalkPathEditor |
| [IslandBuildingEditor.Rotation.cs](../../CoralBayNext/Runtime/IslandConstruction/IslandBuildingEditor.Rotation.cs) | 136 | IslandBuildingEditor | CanTurnInScene, TrySnapRotation, TryInsertStairCorner, RotateBy, Turn, BeginHeldTurn, PreviewHeldTurn, EndHeldTurn | ArrivalIslandWorld, ArrivalThought, BezierStairDefinition, BoardwalkPathEditor |
| [IslandBuildingEditor.Tools.cs](../../CoralBayNext/Runtime/IslandConstruction/IslandBuildingEditor.Tools.cs) | 482 | BuildInteraction, IslandBuildingEditor, PlacementDrag | PaintOption, ToolFloor, ReportDetailReturn, RequestReload, BindBuildTools, HandleVisibleCategoryShortcut, HandleCatalogShortcut, OpenToolCatalog, ReturnToSelection, CloseInventoryPanels, TryStepOutOfHouseSelection, ReturnToHouseFloor, BookDefinitions, OpenScopedInventory, CancelBuildOperation, ShowReplacementCatalog, PlaceSelectedAgain, RepeatDefinition, ContinuePlacement, RememberPlacedItem, RefreshTransformPreviewFields, Number, HandleHistoryShortcut, IsHistoryShortcut, HandleObjectShortcut, PresentToolBar, RefreshToolControls | ArrivalIslandWorld, ArrivalThought, BezierStairDefinition, BoardwalkPathEditor |
| [IslandBuildingEditor.Views.cs](../../CoralBayNext/Runtime/IslandConstruction/IslandBuildingEditor.Views.cs) | 342 | IslandBuildingEditor | PrepareBuildingConnections, WithHouseSynchronization, Sync, TrySynchronizeHouse, SynchronizeViewsAsync, AffectsCuts, FinishHousesAsync, ApplyView, PickBorderPlant, CreateLiveView, CreateNodeView, PositionView, Depth, SyncPlatformCuts, SyncPlatformChain, SyncPlatformCut | ArrivalIslandWorld, ArrivalThought, BezierStairDefinition, BoardwalkPathEditor |
| [IslandBuildingEditor.WalkPlacement.cs](../../CoralBayNext/Runtime/IslandConstruction/IslandBuildingEditor.WalkPlacement.cs) | 122 | IslandBuildingEditor | FinishWalkPlacement, CommitWalkEdit | ArrivalIslandWorld, ArrivalThought, BezierStairDefinition, BoardwalkPathEditor |
| [IslandMetadataSession.cs](../../CoralBayNext/Runtime/IslandConstruction/IslandMetadataSession.cs) | 79 | IslandMetadataSession | IsStorageError, IslandMetadataSession, TrackAdditions, Track, OnSaved, Dispose | IslandScopeManager |

## Runtime/IslandEnvironment

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [IslandAtmosphere.cs](../../CoralBayNext/Runtime/IslandEnvironment/IslandAtmosphere.cs) | 15 | IslandAtmosphere | OnEnable, OnDisable | GoodWaterSetup |
| [IslandNavigation.asmdef](../../CoralBayNext/Runtime/IslandEnvironment/IslandNavigation.asmdef) | 6 |  |  |  |

## Runtime

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [LagoonAnemoneSorting.cs](../../CoralBayNext/Runtime/LagoonAnemoneSorting.cs) | 178 | LagoonAnemoneSorting | OnEnable, BeforeCamera, Pose, Bend, SortByte, AfterCamera, Release, OnDisable |  |

## Runtime/Persistence

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [BuildingStore.cs](../../CoralBayNext/Runtime/Persistence/BuildingStore.cs) | 63 | BuildingStore | BuildingStore, Parse, Decode, Recover, DecodeSaved, LoadOrDefaultAsync, Encode, SerializeSnapshot, Load, Save | BalconyLayoutTests, BuildingArchitectureTests, BuildingSessionTests, ConstructionJournal |
| [ConstructionJournal.cs](../../CoralBayNext/Runtime/Persistence/ConstructionJournal.cs) | 55 | ConstructionJournal, Record | JournalPath, Commit, Recover, Apply, HasPending | BuildingHistory, BuildingSession, BuildingSessionTests, EconomyManager |
| [CoralBayNext.Persistence.asmdef](../../CoralBayNext/Runtime/Persistence/CoralBayNext.Persistence.asmdef) | 6 |  |  |  |
| [InspirationSave.cs](../../CoralBayNext/Runtime/Persistence/InspirationSave.cs) | 75 | Capture, Document, InspirationSave | InspirationSave, Latest, IsCompleted, Confirm, LoadPhotograph | ArrivalDockTests, ArrivalEconomyTests, ArrivalThought, ArrivalVoyage |
| [IslandEconomy.cs](../../CoralBayNext/Runtime/Persistence/IslandEconomy.cs) | 23 | IslandEconomy | IslandEconomy, Capture, Restore, Save | ArrivalEconomyTests, BuildingSessionTests, EconomyManager |
| [IslandLayoutRepository.cs](../../CoralBayNext/Runtime/Persistence/IslandLayoutRepository.cs) | 44 | IslandLayoutRepository | IslandLayoutRepository, Open, Read, ReadAsync | BuildingWorldData |
| [IslandMetadataStore.cs](../../CoralBayNext/Runtime/Persistence/IslandMetadataStore.cs) | 41 | IslandMetadataStore | IslandMetadataStore, Read, Save | ArrivalDockTests, ArrivalVoyage, IslandMetadataSession, IslandScopeManager |
| [IslandSaveAttachment.cs](../../CoralBayNext/Runtime/Persistence/IslandSaveAttachment.cs) | 11 | IslandSaveAttachment |  | ConstructionJournal, EconomyManager, IIslandItemWriter, InspirationSave |
| [IslandSaveSlot.cs](../../CoralBayNext/Runtime/Persistence/IslandSaveSlot.cs) | 44 | IslandSaveSlot | PreferenceKey, Select, WriteJson, WriteAtomic | ArrivalChapter, ArrivalFlow, ArrivalVoyage, BuildingStore |
| [LayoutWriteQueue.cs](../../CoralBayNext/Runtime/Persistence/LayoutWriteQueue.cs) | 93 | LayoutWriteQueue | Flush, InvalidateReplica, Enqueue, Write, Drain | BuildingSessionTests, EconomyManager |
| [SavedLayoutReader.cs](../../CoralBayNext/Runtime/Persistence/SavedLayoutReader.cs) | 95 | SavedLayoutReader, begins, must | ReadRoot, ParseSavedNodes, IsBadRecord, ReadCompleteEntries | ArrivalFlow, BezierStairNode, BuildingArchitectureTests, BuildingCoreSolvers |

## Runtime/Presentation

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [AnemoneContact.cs](../../CoralBayNext/Runtime/Presentation/AnemoneContact.cs) | 79 | AnemoneContact | SetRig, Add, Sample, Bind | IslandReefGardens.Meadow |
| [CoralBayNext.Runtime.asmdef](../../CoralBayNext/Runtime/Presentation/CoralBayNext.Runtime.asmdef) | 6 |  |  |  |
| [GlassExteriorCoating.cs](../../CoralBayNext/Runtime/Presentation/GlassExteriorCoating.cs) | 21 | GlassExteriorCoating | Awake, Apply |  |
| [IslandReefGardens.cs](../../CoralBayNext/Runtime/Presentation/IslandReefGardens.cs) | 291 | AnemoneFloor, IslandReefGardens | OnEnable, Start, RefreshReefPreview, Noise, Fade, Build, BuildSwimColliders, Sphere, PrepareReef, Depth, Random, FilterSector, Populate, CacheSeabed, DepthBelowSea, Floor, OnDisable, Release | AnemoneFloorBaker, ArrivalDockDefinition, ArrivalIslandWorld, ArrivalVoyage |
| [IslandReefGardens.Dive.cs](../../CoralBayNext/Runtime/Presentation/IslandReefGardens.Dive.cs) | 423 | DiveTile, Footprint, IslandReefGardens | Clear, Mark, Hits, Visit, PruneFronds, PreparePlankton, Rand, SetIslandSeed, BeginDiveStream, EndDiveStream, ClearDiveTiles, GrowDiveTile, Range, Place, Extent, Abs, PlanSchool, ReefClearance, SetSchool, RenderDiveReef, DrawCloud, RefreshDiveTiles, UpdateSchool | AnemoneFloorBaker, ArrivalDockDefinition, ArrivalIslandWorld, ArrivalVoyage |
| [IslandReefGardens.Meadow.cs](../../CoralBayNext/Runtime/Presentation/IslandReefGardens.Meadow.cs) | 722 | IslandReefGardens, MeadowBrush, MeadowGeometry, MeadowStamp | DensityTexture, CoralOverlay, TryPaintHit, PaintMeadow, BakeShelfPreset, ResetMeadow, ShelfStamps, R, SampleMeadow, RebuildMeadow, GroundVertex, Triangle, ToWorld, Rasterize, BubbleTipIndices, PrepareAlgae, AddLayer, Covered, DrawAlgae, PlantMeadow, Cover, RootAt, BladeRoot, AddMeadowMesh, AddMeadowRenderer, Billboard, LateUpdate, Track, Bind, ReleaseMeadow | AnemoneFloorBaker, ArrivalDockDefinition, ArrivalIslandWorld, ArrivalVoyage |
| [LagoonDriftingAlgae.cs](../../CoralBayNext/Runtime/Presentation/LagoonDriftingAlgae.cs) | 238 | LagoonDriftingAlgae | Update, OnEnable, Start, Build, BuildPatch, Range, Stipe, Vertex, Quad, FindFloor, OnDisable, Release | IslandReefGardens.Meadow |
| [MeadowExclusion.cs](../../CoralBayNext/Runtime/Presentation/MeadowExclusion.cs) | 92 | MeadowExclusion | MeadowExclusion, Pixels, ToEdge, Cross, Inside, Write, MaxCoverage, StampCircle, Stamp | FlagstoneMeadowMask, IslandReefGardens.Meadow |

## Runtime/Presentation/NegativeSpace

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [RuntimeCutSurface.cs](../../CoralBayNext/Runtime/Presentation/NegativeSpace/RuntimeCutSurface.cs) | 406 | CutAxis, RuntimeCutSurface | IsWindow, SetStructurePreview, SetBuildingPipeline, CacheWall, WarmWall, RefreshSiding, IntersectsRoomCut, IntersectsRoomCutBounds, WindowSlideDirections, FitsWindowOutline, FitsWindowOpening, FitsWindowPath, SupportsOpening, SupportsOpeningPath, OriginalSilhouette, Capture, UpdateProxy, FitWallOutline, Distance, ProjectSource, Subject, Rebuild, Restore, OnDestroy, Point3, Project, Extrude, Path, Point | BuildingArchitectureTests, CurvedPool, FurnishedBuildingPreset, GroundedPosts |
| [RuntimeCutSurface.Platform.cs](../../CoralBayNext/Runtime/Presentation/NegativeSpace/RuntimeCutSurface.Platform.cs) | 134 | PlatformRiser, RuntimeCutSurface | SetOutline, SetRoomOutline, OverlapsPost, Corner, SetChildPlatforms, OnBoundary, OnSegment, CutChildPlatforms | BuildingArchitectureTests, CurvedPool, FurnishedBuildingPreset, GroundedPosts |
| [RuntimeNegativeSpace.cs](../../CoralBayNext/Runtime/Presentation/NegativeSpace/RuntimeNegativeSpace.cs) | 45 | RuntimeNegativeSpace | RefreshTarget, OnEnable, OnDisable, OnDestroy, NotifyHouse, Remember | BezierStairView, BezierWindow, BuildingArchitectureTests, CurvedPool |
| [RuntimeNegativeSpaceSystem.cs](../../CoralBayNext/Runtime/Presentation/NegativeSpace/RuntimeNegativeSpaceSystem.cs) | 198 | CutScope, Members, RuntimeNegativeSpaceSystem | Clear, Scope, Synchronize, RegisterPlaced, SynchronizeHouse, Collect, Group, ReleaseRemoved, Update, SyncDeckOpenings | IslandBuildingEditor, LabGame |

## Runtime/Presentation

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [ReefFishParticles.cs](../../CoralBayNext/Runtime/Presentation/ReefFishParticles.cs) | 152 | Individual, ReefFishParticles, Swim | AnimationRate, OnEnable, Sample, Clock, Position, Draw, LateUpdate, OnDisable | IslandReefGardens.Dive, IslandResident, IslandWalkPlayer, ReefFishImporter |
| [ReefSwimSite.cs](../../CoralBayNext/Runtime/Presentation/ReefSwimSite.cs) | 170 | Member, ReefSwimSite | Load, Unload, Route, Center, MemberPosition, Pose, OnDrawGizmosSelected | BuildingPartSolver, CeilingTimber, FixedBuildingProfiles, ReefWildlifeStream |
| [ReefWildlifeStream.cs](../../CoralBayNext/Runtime/Presentation/ReefWildlifeStream.cs) | 62 | ReefWildlifeStream | Awake, Floor, Surface, RefreshAt, LateUpdate | ReefSwimSite |

## Runtime/Presentation/WalkIn/Core/Animation

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [WalkAvatar.cs](../../CoralBayNext/Runtime/Presentation/WalkIn/Core/Animation/WalkAvatar.cs) | 396 | IWalkItemPose, WalkActionClips, WalkAvatar, WalkMotion | WalkAvatar, MeasureSoleHeight, Bone, ConfigureResidentGait, BeginPickup, Play, Update, Wave, SwimStroke, SwimSide, ReachHand, AimArm, Hide, Dispose | BeachBallPlay, FixedWalkSeat, FloatSeat, HeldBeachBall |
| [WalkAvatar.Hands.cs](../../CoralBayNext/Runtime/Presentation/WalkIn/Core/Animation/WalkAvatar.Hands.cs) | 52 | WalkAvatar | PoseGrip, GripPoint, ReachFor, BendToReach | FloatSeat, IslandResident, IslandResident.Actions, IslandResident.ItemHandling |
| [WalkHandPresentation.cs](../../CoralBayNext/Runtime/Presentation/WalkIn/Core/Animation/WalkHandPresentation.cs) | 65 | WalkHandPresentation | Bind, OnEnable, ResetMotion, Act, OnDisable, LateUpdate | HeldClock, HeldHammer, HeldInspirationCamera, WalkBackpack |

## Runtime/Presentation/WalkIn/Core/Facilities

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [SuspendedSeat.cs](../../CoralBayNext/Runtime/Presentation/WalkIn/Core/Facilities/SuspendedSeat.cs) | 64 | SuspendedSeat, WalkMountPoint | ResidentInput, ProjectPush, Advance, OnBegin, ResetInteraction, Swing, UpdateSuspension | BuildingMounts, HangingChair, RattanPendant, WalkHammock |

## Runtime/Presentation/WalkIn/Core/Inventory

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [BagGridDrag.cs](../../CoralBayNext/Runtime/Presentation/WalkIn/Core/Inventory/BagGridDrag.cs) | 13 | BagGridDrag | OnBeginDrag, OnDrag, OnEndDrag | BackpackPrefabTests, WalkBackpack.Grid |
| [HeldEmptyHand.cs](../../CoralBayNext/Runtime/Presentation/WalkIn/Core/Inventory/HeldEmptyHand.cs) | 24 | HeldEmptyHand | Bind, UseFrame | WalkBackpack |
| [IWalkPickup.cs](../../CoralBayNext/Runtime/Presentation/WalkIn/Core/Inventory/IWalkPickup.cs) | 8 | IWalkPickup |  | HeldEmptyHand, WalkBeachBall |
| [WalkBackpack.Belt.cs](../../CoralBayNext/Runtime/Presentation/WalkIn/Core/Inventory/WalkBackpack.Belt.cs) | 121 | Hand, WalkBackpack | AssignContent, BeltKey, RestoreBelt, CanClearQuickSlot, FindEmptyQuickSlot, TryClearQuickSlot, TrySelectQuickSlot, UnequipHand, HandUses, ReplaceBinding, ToggleSlot, EquipSlot | BackpackPrefabTests, HeldBeachBall, HeldBuildingPreset, HeldEmptyHand |
| [WalkBackpack.cs](../../CoralBayNext/Runtime/Presentation/WalkIn/Core/Inventory/WalkBackpack.cs) | 277 | QuickSlot, Slot, WalkBackpack | HoldingSlotKey, SetActivityAim, RefreshAim, SetCaptureHidden, ItemAt, PositionInHand, SetRight, Awake, Bind, SelectSlot, RefreshSlots, Close, OnEnable, Toggle, ShowHandHint, ShowPickupHint, OnDisable, Update, Dispatch | BackpackPrefabTests, HeldBeachBall, HeldBuildingPreset, HeldEmptyHand |
| [WalkBackpack.Grid.cs](../../CoralBayNext/Runtime/Presentation/WalkIn/Core/Inventory/WalkBackpack.Grid.cs) | 185 | Cell, WalkBackpack | HandLabel, BindGrid, MoveDragLabel, OpenBagGrid, Describe, Paint, PaintGrid, AssignBagSlot | BackpackPrefabTests, CoreOccupancyQuery, GoodWaterWadingPatch, HeldBeachBall |
| [WalkHeldItem.cs](../../CoralBayNext/Runtime/Presentation/WalkIn/Core/Inventory/WalkHeldItem.cs) | 57 | HandAction, HandInput, IWalkInventoryInstance, WalkHeldItem | Has, Read, ShortcutIcon, InterruptUse | HeldBeachBall, HeldBuildingPreset, HeldClock, HeldEmptyHand |

## Runtime/Presentation/WalkIn/Core/Player

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [IslandWalkMode.cs](../../CoralBayNext/Runtime/Presentation/WalkIn/Core/Player/IslandWalkMode.cs) | 290 | IslandWalkMode | OnEnable, SetQualityTier, Start, MenuButton, ConfigureQualitySettings, HighlightQuality, ShowSettings, ConfigurePerspectiveSetting, RefreshPerspectiveLabel, TryEnterAt, Enter, EnterOnShip, Update, LateUpdate, RestoreShadowProfile, Exit, OnDisable, OnDestroy | BlueBayRenderQualityManager, GoodWaterSurface, IslandGameSession, IslandNatureSetup |
| [IslandWalkPlayer.Climb.cs](../../CoralBayNext/Runtime/Presentation/WalkIn/Core/Player/IslandWalkPlayer.Climb.cs) | 79 | IslandWalkPlayer | TryClimb, FindLedge, EndClimb | ArrivalDirector, CatchFarewell, GardenCanopy, GoodWaterContacts |
| [IslandWalkPlayer.cs](../../CoralBayNext/Runtime/Presentation/WalkIn/Core/Player/IslandWalkPlayer.cs) | 320 | IslandWalkPlayer | SetThirdPerson, TryGetWaterContactLimb, TryGetWadingLeg, ExitWater, SetPauseShortcutBlocked, SetMenuOpen, RefreshCursor, Initialize, SetPaused, OnApplicationFocus, Update, UpdateGrassTrail, LateUpdate, EndInteractions, OnDisable, CreateAvatar, PlayAction, OnDestroy, Follow | ArrivalDirector, CatchFarewell, GardenCanopy, GoodWaterContacts |
| [IslandWalkPlayer.Facilities.cs](../../CoralBayNext/Runtime/Presentation/WalkIn/Core/Player/IslandWalkPlayer.Facilities.cs) | 151 | IslandWalkPlayer | LeaveSeat, ClearOpeningAim, UseFacilities, UpdateFacilityPrompt, CreateFacilityPrompt | ArrivalDirector, CatchFarewell, GardenCanopy, GoodWaterContacts |
| [WalkGroundMovement.cs](../../CoralBayNext/Runtime/Presentation/WalkIn/Core/Player/WalkGroundMovement.cs) | 41 | WalkGroundMovement | Move, SnapDownStair | IslandWalkPlayer |
| [WalkPromptLayout.cs](../../CoralBayNext/Runtime/Presentation/WalkIn/Core/Player/WalkPromptLayout.cs) | 104 | WalkPromptLayout | WalkPromptLayout, VisibleArea, Fit, Place, Consider | CatchFarewell, IslandWalkPlayer.Facilities, ResidentCatchGame |
| [WalkSwimming.cs](../../CoralBayNext/Runtime/Presentation/WalkIn/Core/Player/WalkSwimming.cs) | 107 | WalkSwimming | SetDiveCollider, Initialize, Exit, Move | IslandWalkPlayer |

## Runtime/Presentation/WalkIn/Core/World

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [DryFootprint.cs](../../CoralBayNext/Runtime/Presentation/WalkIn/Core/World/DryFootprint.cs) | 75 | ConvexPart, DryFootprint | ConvexPart, DryFootprint, Contains, BoundsOf | HouseBlockView, PlatformAir, WalkDryVolume |
| [WalkDryVolume.cs](../../CoralBayNext/Runtime/Presentation/WalkIn/Core/World/WalkDryVolume.cs) | 130 | Grid, WalkDryVolume | TryGetWorldBounds, TransformBounds, InScene, Cell, Query, NearWaterline, OnEnable, OnDisable, Contains | BuildingLayoutCommands, GoodWaterCutouts, GoodWaterSetup, GoodWaterSurface |
| [WalkWater.cs](../../CoralBayNext/Runtime/Presentation/WalkIn/Core/World/WalkWater.cs) | 114 | IIslandSeaSurface, ISandTrackSource, ISandWalkerTracks, WalkWater | DepthAt, CanSwim, Contains, OnEnable, OnDisable, PoolSurface, ClampToPool, TryPlacementPoint, SeaHeight, Wave | ArrivalIslandWorld, ArrivalVoyage, BoardwalkBuildingHandler, BuildingLayoutCommands |

## Runtime/Presentation/WalkIn/NPC/Activities

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [ResidentCoast.cs](../../CoralBayNext/Runtime/Presentation/WalkIn/NPC/Activities/ResidentCoast.cs) | 65 | ResidentCoast | AttractionForAge, Plan, Use, PoseFor, Cancel | IslandResident |
| [ResidentConversation.cs](../../CoralBayNext/Runtime/Presentation/WalkIn/NPC/Activities/ResidentConversation.cs) | 82 | ResidentConversation | AttractionForAge, CanInvite, DiscoverableBy, Plan, Use, Exchange, OnDisable, Cancel | BeachBallPlay, IslandResident |

## Runtime/Presentation/WalkIn/NPC/API

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [ExclusiveWalkFacility.cs](../../CoralBayNext/Runtime/Presentation/WalkIn/NPC/API/ExclusiveWalkFacility.cs) | 52 | ExclusiveWalkFacility | AvailableTo, ReservedFor, UsedBy, Reserve, Begin, Step, Release, ResetInteraction, ClearUse, OnDisable, OnBegin, OnEnd, Advance | RefreshmentTray, WalkSeat |
| [IIslandInteraction.cs](../../CoralBayNext/Runtime/Presentation/WalkIn/NPC/API/IIslandInteraction.cs) | 17 | IIslandInteraction, ISurfaceTagSource, ITaggedSource, InteractionReset |  | ArrivalIslandWorld, ExclusiveWalkFacility, GoodWaterSurface, IIslandItemWriter |
| [IItemHands.cs](../../CoralBayNext/Runtime/Presentation/WalkIn/NPC/API/IItemHands.cs) | 25 | IItemHands, ItemGrip | ItemGrip | IslandResident.Actions, IslandResident.ItemHandling, WalkAvatar.Hands, WalkBeachBall |
| [IslandResident.Actions.cs](../../CoralBayNext/Runtime/Presentation/WalkIn/NPC/API/IslandResident.Actions.cs) | 152 | IslandResident | PickUpItem, PlaceItem, RestFromSocializing, FacePoint, SetRunning, Doing, TryPairWith, EndPair, ClearPartner, WavingTo, WaveToPartner, Rest, CanWalkDirectlyTo, RunForRoute, Route, Travel, RouteBeside, CanSeeNeighbor, FollowInteractionPath, Sees | BeachBallPlay, CatchFarewell, ExclusiveWalkFacility, FixedWalkSeat |
| [ResidentActivity.cs](../../CoralBayNext/Runtime/Presentation/WalkIn/NPC/API/ResidentActivity.cs) | 28 | ResidentActivity, ResidentActivityPose | ApplyPose, DiscoverableBy, TryPlan, PoseFor | BeachBallPlay, IslandResident, IslandResident.Actions, ResidentCoast |
| [ResidentAttraction.cs](../../CoralBayNext/Runtime/Presentation/WalkIn/NPC/API/ResidentAttraction.cs) | 49 | ResidentAge, ResidentAgeInterest, ResidentAttraction | For, Start, RefreshAttraction, AttractionForAge, TimeMultiplier, Interest | FloatSeat, IslandResident, IslandResident.Actions, IslandResidents |
| [ResidentAttractionArea.cs](../../CoralBayNext/Runtime/Presentation/WalkIn/NPC/API/ResidentAttractionArea.cs) | 40 | ResidentAttractionArea | Contains, HorizontalDistanceSquared, OnDrawGizmosSelected | GodViewMarker, ResidentAttractionMap |
| [ResidentAttractionMap.cs](../../CoralBayNext/Runtime/Presentation/WalkIn/NPC/API/ResidentAttractionMap.cs) | 47 | ResidentAttractionMap | ForIsland, Initialize, Refresh, Resolve | IIslandItemWriter, IslandBuildingEditor, IslandResidents, ResidentAttraction |
| [ResidentBuildingBindings.cs](../../CoralBayNext/Runtime/Presentation/WalkIn/NPC/API/ResidentBuildingBindings.cs) | 31 | ResidentBuildingBindings | Bind | IslandBuildingEditor.Views |
| [ResidentItem.cs](../../CoralBayNext/Runtime/Presentation/WalkIn/NPC/API/ResidentItem.cs) | 19 | ResidentItem | HasTag, OnEnable, OnDisable | IslandResident, IslandResident.Actions, IslandResidents, IslandWalkPlayer.Facilities |
| [ResidentTimeScope.cs](../../CoralBayNext/Runtime/Presentation/WalkIn/NPC/API/ResidentTimeScope.cs) | 71 | Binding, ResidentTimeScope, Schedule | Binding, Evaluate, TryResolve, DefaultMultiplier | BuildingMeshBuilder, ResidentAttraction, ResidentAttractionMap, ResidentBuildingBindings |
| [WalkFacility.cs](../../CoralBayNext/Runtime/Presentation/WalkIn/NPC/API/WalkFacility.cs) | 91 | IWalkFacilityAim, WalkFacility | AttractionForAge, PositionFor, DirectionFor, RotationFor, HipFor, ResidentInput, Plan, RouteToApproach, Use, Ride, Cancel, Approach, AvailableTo | ExclusiveWalkFacility, FixedWalkSeat, FloatSeat, IslandResident |
| [WalkLandmark.cs](../../CoralBayNext/Runtime/Presentation/WalkIn/NPC/API/WalkLandmark.cs) | 33 | WalkLandmark | OnEnable, OnDisable, Matches, AttractionForAge, VisitCenter, HasTag | BoardwalkViewCurrent, HouseSetup, IslandResident, IslandResident.Actions |
| [WalkSeat.cs](../../CoralBayNext/Runtime/Presentation/WalkIn/NPC/API/WalkSeat.cs) | 17 | WalkSeat |  | DiningChair, FixedWalkSeat, FloatSeat, SuspendedSeat |

## Runtime/Presentation/WalkIn/NPC/Core

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [IslandResident.cs](../../CoralBayNext/Runtime/Presentation/WalkIn/NPC/Core/IslandResident.cs) | 500 | Activity, IslandResident | Initialize, Bone, SampleWater, UpdateWading, ArriveOnIsland, Live, ChooseActivity, Stroll, RouteWithinArea, ChooseWalk, ChooseDoor, AtDoor, Visit, StayInside, ChooseItem, DrawPriority, TrySelect, RunActivity, EndActivity, OnEnable, OnDisable, Update, LateUpdate, OnDestroy | BeachBallPlay, CatchFarewell, ExclusiveWalkFacility, FixedWalkSeat |
| [IslandResident.ItemHandling.cs](../../CoralBayNext/Runtime/Presentation/WalkIn/NPC/Core/IslandResident.ItemHandling.cs) | 25 | IslandResident | TransferItem | BeachBallPlay, CatchFarewell, ExclusiveWalkFacility, FixedWalkSeat |
| [IslandResident.Navigation.cs](../../CoralBayNext/Runtime/Presentation/WalkIn/NPC/Core/IslandResident.Navigation.cs) | 71 | IslandResident | StopRoute, TrySetRoute, FollowRoute, FollowWaypoints, Cross | BeachBallPlay, CatchFarewell, ExclusiveWalkFacility, FixedWalkSeat |
| [IslandResidents.cs](../../CoralBayNext/Runtime/Presentation/WalkIn/NPC/Core/IslandResidents.cs) | 353 | Entrance, IslandResidents | CreateAvatar, AttractionForAge, ChooseOuting, Consider, For, Start, OnEnable, Initialize, Begin, WaterHeight, Build, CollectLandPoints, TrySpawn, WalkDestination, Sample, GuestAtDoor, OnDisable | BeachBallPlay, FixedWalkSeat, FloatSeat, IslandResident |
| [ResidentGround.cs](../../CoralBayNext/Runtime/Presentation/WalkIn/NPC/Core/ResidentGround.cs) | 33 | ResidentGround | DryBounds | IslandResidents |

## Runtime/Shared

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [CoralBayNext.Runtime.asmref](../../CoralBayNext/Runtime/Shared/CoralBayNext.Runtime.asmref) | 3 |  |  |  |

## Runtime/Shared/Curves/Anchors

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [CurveEdgeProvider.cs](../../CoralBayNext/Runtime/Shared/Curves/Anchors/CurveEdgeProvider.cs) | 173 | CurveEdgeProvider, CurveScreenProjection, SnapCurveEdge | AttachmentEdges, RailingEdges, Cut, AddRailings, AfterPlacement, RemapStation, ExcludeOpening, End, Fit, SampleCount, TryPickAttachment, TryPick, TryNearest | BalconyEdgeProvider, BezierStairHandler, BoardwalkPathEditor, BuildingDefinition |
| [CurveScreenHandles.cs](../../CoralBayNext/Runtime/Shared/Curves/Anchors/CurveScreenHandles.cs) | 141 | CurveScreenHandles, HeightDrag | HitsArrow, Begin, Position, DrawGrip, Draw, ArrowDirection, ArrowDistance, DrawArrow, Distance, Proximity, DrawOnApproach | BezierStairPathTool, BoardwalkPathEditor, CurvePathTool, HouseBlockEditorUI |
| [IslandAnchorSocket.cs](../../CoralBayNext/Runtime/Shared/Curves/Anchors/IslandAnchorSocket.cs) | 6 | IslandAnchorSocket |  | BoardwalkDefinition, FurnishedBuildingPreset, HouseBuildingHandler, IslandBuildingEditor |
| [PathAnchorResolver.cs](../../CoralBayNext/Runtime/Shared/Curves/Anchors/PathAnchorResolver.cs) | 401 | Anchor, PathAnchorResolver | ResolveStairAnchor, StairControls, ResolveEnd, PrefabSocket, SocketPoint, SocketForward, EndpointApproach, Horizontal, EndpointHandle, PathAnchorResolver, Definition, IsFlagstone, SurfaceHeight, FollowsSurface, Ground, GroundSurface, FitWorld, PlaceOnIsland, SurfacePoint, GroundAt, FitStoneRailing, RailOffset, LateralOffset, LocalPoints, ToWorld, ToLocal, ResolvePoint, Sample, Evaluate, EvaluatePoints, At, PlacementEdge, Delta, TryPickEdge | BalconyEdgeProvider, BezierStairHandler, BoardwalkAnchorGrowth, BoardwalkBuildingHandler |

## Runtime/Shared/Curves

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [CurvePathBuildingHandler.cs](../../CoralBayNext/Runtime/Shared/Curves/CurvePathBuildingHandler.cs) | 61 | CurvePathBuildingHandler | RefreshSelection, PausePointEditing, ResumePointEditing, CloseEditor, BeginPlacedItemEdit | BezierStairHandler, BoardwalkBuildingHandler, CurvePathEditorUI, CurvePathTool |
| [CurvePathEditorUI.cs](../../CoralBayNext/Runtime/Shared/Curves/CurvePathEditorUI.cs) | 145 | CurvePathEditorUI | Hint, ShowMode, Present, SetSelected, Bind, RefreshGuidance | BezierStairHandler, BoardwalkBuildingHandler, BuildingArchitectureTests, CurvePathBuildingHandler |
| [CurvePathTool.cs](../../CoralBayNext/Runtime/Shared/Curves/CurvePathTool.cs) | 297 | CurvePathTool, SelectionBookmark | ResolvePoint, EndTools, ResetAdjustmentPreview, BeginWidthAdjustment, ChangeWidth, EndWidthAdjustment, CommitWidth, CancelWidthAdjustment, CloseExtraTool, SelectionBookmark, Restore, Bind, Select, SelectionChanged, End, SetMode, ShowWidth, Present, DeletePath, BeforeInput, EditHeightHandle, Update, HandleKeyboard, CancelInput, PickPath, SelectLastEndpoint | BezierStairHandler, BezierStairPathTool, BoardwalkBuildingHandler, BoardwalkPathEditor |
| [CurveWidthSlider.cs](../../CoralBayNext/Runtime/Shared/Curves/CurveWidthSlider.cs) | 26 | CurveWidthSlider | OnPointerDown, OnPointerUp | CurvePathEditorUI |

## Runtime/Shared/Curves/Model

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [BezierPath.cs](../../CoralBayNext/Runtime/Shared/Curves/Model/BezierPath.cs) | 153 | BezierPath, BezierPathKind, BranchAttachment, OffsetBezierPath, ResolvedKnots, RibbonBezierPath | Create, Copy, ResolvedKnots, EvaluateSpan, EvaluateCubic, GetControlPoints, SetControlPoints, SplitSpan, Evaluate, CreateBranch, BranchBaseOffset | BalconyEdgeProvider, BalconyLayoutTests, BezierPathSlice, BezierStairHandler |
| [BezierPathSlice.cs](../../CoralBayNext/Runtime/Shared/Curves/Model/BezierPathSlice.cs) | 50 | BezierPathSlice | Times, Slice, Handle | BoardwalkRailingCut, CurveEdgeProvider, IslandBuildingEditor.CurveEdges |
| [CoralBayNext.Model.asmref](../../CoralBayNext/Runtime/Shared/Curves/Model/CoralBayNext.Model.asmref) | 3 |  |  |  |
| [CurvePoint.cs](../../CoralBayNext/Runtime/Shared/Curves/Model/CurvePoint.cs) | 26 | BoardwalkPointData, PathAnchorReference | Copy, Free | BalconyEdgeProvider, BezierPath, BezierPathSlice, BoardwalkAnchorGrowth |

## Runtime/Shared/Curves

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [OutlineEditTool.cs](../../CoralBayNext/Runtime/Shared/Curves/OutlineEditTool.cs) | 368 | OutlineEditTool | DefaultShape, WidthFrame, EditWidth, DeleteSelected, OutlineEditTool, Cancel, OutlineWorld, OutlinePointer, PickOutline, StraightClick, UpdateOutline, MoveTo, Fits, SlideToBoundary, Furthest, DrawOutline | HouseEditorUI.PlatformOutline, IslandBuildingEditor.ItemShapes |

## Runtime/Shared/GroundSupports

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [GroundedPosts.cs](../../CoralBayNext/Runtime/Shared/GroundSupports/GroundedPosts.cs) | 137 | GroundedPosts, Post | SetFootprint, Anchor, Edge, Configure, SetPlatformDecks, Invalidate, LateUpdate, Fit, TrySupport | BoardwalkViewCurrent, BuildingPartSolver, GroundSupportPattern, IslandBuildingEditor.PlacementPreview |
| [GroundSupportPattern.cs](../../CoralBayNext/Runtime/Shared/GroundSupports/GroundSupportPattern.cs) | 14 | GroundSupportPattern | Matches, InitializeView | GroundedPosts, IslandBuildingEditor.PlacementPreview |

## Runtime/Shared/Suspension

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [BuildingMounts.cs](../../CoralBayNext/Runtime/Shared/Suspension/BuildingMounts.cs) | 106 | BuildingMounts, ISuspensionView, IVerticalSlide | BuildingMounts, Pick, CaptureSupports, RecordHammockPoints, WalkPoint, ResolveEnd, DescribeEnd | HangingChair, IslandBuildingEditor, IslandBuildingEditor.Views, RattanPendant |

## Runtime/Simulation

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [BuildingHierarchy.cs](../../CoralBayNext/Runtime/Simulation/BuildingHierarchy.cs) | 94 | BuildingHierarchy, IBuildingLink | BuildingHierarchy, Add, Remove, Find, HasChildren, Children, Validate, DescendantIds | BuildingLayout, SimulationTests |
| [ConstructionEntry.cs](../../CoralBayNext/Runtime/Simulation/ConstructionEntry.cs) | 20 | ConstructionEntry, ConstructionPart | Copy | ArrivalEconomyTests, ConstructionPlanning, EconomyManager, ResortLedger |
| [ConstructionPlanning.cs](../../CoralBayNext/Runtime/Simulation/ConstructionPlanning.cs) | 212 | ConstructionBudgetPreview, ConstructionSpec, IConstructionLayout, PlacementBudget, ResortLedger | ConstructionBudgetPreview, PlacementBudget, TryPreview, ConstructionSpec, Preview, ApplyLayout, AddSingle, Append | ConstructionLayout, EconomyManager, IslandBuildingEditor, IslandEconomy |
| [CoralBayNext.Simulation.asmdef](../../CoralBayNext/Runtime/Simulation/CoralBayNext.Simulation.asmdef) | 7 |  |  |  |
| [IslandEconomySnapshot.cs](../../CoralBayNext/Runtime/Simulation/IslandEconomySnapshot.cs) | 14 | IslandEconomySnapshot | IslandEconomySnapshot | EconomyManager, IslandChartView, ResortLedger |
| [IslandMetadata.cs](../../CoralBayNext/Runtime/Simulation/IslandMetadata.cs) | 42 | DockClearance, IslandMetadata | ReconcileDocks, Fits | ArrivalDockDefinition, ArrivalDockTests, ArrivalVoyage, IslandController |
| [ResortLedger.cs](../../CoralBayNext/Runtime/Simulation/ResortLedger.cs) | 232 | IslandAccount, ResortLedger, State | ResortLedger, LoadState, StateForSave, Valid, ValidateParts, CopyConstructionQueue, HasReceipt, AddMoney, RecordPublication, Purchase, IsPending, RemoveBuilding, AddGroup, EnqueueGroup, SetPaused, ProcessQueue, Account, GetIsland, Settle, SetRate, Collect | ConstructionPlanning, IslandEconomy, ManagerScopesSetup, SimulationTests |

## Runtime/SpecialItems/BeachBall/WalkIn

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [BeachBallPlay.cs](../../CoralBayNext/Runtime/SpecialItems/BeachBall/WalkIn/BeachBallPlay.cs) | 578 | BeachBallPlay | BeachBallPlay, Includes, PoseFor, BelongsTo, FollowHand, Join, ApproachBall, MoveBall, StillHeld, ReturnBall, FinishReturn, SetChasePace, RecoverBall, Participating, ThrowAt, PickSoloTarget, SoloToss, TryCatchIncoming, PlayerCatch, RouteForPass, ResidentPasses, ReleasePlaymate, InviteNearBall, TryInvite, RouteToGame, JoinNearbyGame, PlayCatch, EndBallGame | WalkBeachBall |
| [CatchFarewell.cs](../../CoralBayNext/Runtime/SpecialItems/BeachBall/WalkIn/CatchFarewell.cs) | 64 | CatchFarewell | Show, LateUpdate | ResidentCatchGame |
| [HeldBeachBall.cs](../../CoralBayNext/Runtime/SpecialItems/BeachBall/WalkIn/HeldBeachBall.cs) | 100 | HeldBeachBall | ShortcutIcon, LateUpdate, OnDisable, Bind, UseFrame, ReleaseAfterWindup | WalkBackpack.BeachBall |
| [IslandWalkPlayer.BeachBall.cs](../../CoralBayNext/Runtime/SpecialItems/BeachBall/WalkIn/IslandWalkPlayer.BeachBall.cs) | 23 | IslandWalkPlayer | TryBallCenter, PlayBallThrow | ArrivalDirector, CatchFarewell, GardenCanopy, GoodWaterContacts |
| [ResidentCatchGame.cs](../../CoralBayNext/Runtime/SpecialItems/BeachBall/WalkIn/ResidentCatchGame.cs) | 228 | Marker, ResidentCatchGame | For, IsActive, Prompt, Score, End, OnDisable, MakeBubble, MakeMarker, OffersCatch, LateUpdate, OnDestroy | BeachBallPlay, SelectionTransformHandles |
| [WalkAvatar.BeachBall.cs](../../CoralBayNext/Runtime/SpecialItems/BeachBall/WalkIn/WalkAvatar.BeachBall.cs) | 54 | WalkAvatar | BeginLob, BeginSoloLob, PoseReceiving, PoseLob | FloatSeat, IslandResident, IslandResident.Actions, IslandResident.ItemHandling |
| [WalkBackpack.BeachBall.cs](../../CoralBayNext/Runtime/SpecialItems/BeachBall/WalkIn/WalkBackpack.BeachBall.cs) | 33 | WalkBackpack | PackBall, RemovePackedBall | BackpackPrefabTests, HeldBeachBall, HeldBuildingPreset, HeldEmptyHand |
| [WalkBeachBall.cs](../../CoralBayNext/Runtime/SpecialItems/BeachBall/WalkIn/WalkBeachBall.cs) | 309 | WalkBeachBall | DiscoverableBy, ApplyPose, PoseFor, Plan, Use, Cancel, LateUpdate, ReservedBy, Reserve, Grip, Release, PutDown, PlaceFromHand, Awake, FixedUpdate, ResumeFlight, IgnoreWalker, OnCollisionEnter, OnCollisionStay, CheckLanding, TryPack, StopBody, Throw, ResetEntity, OnDisable | BeachBallPlay, HeldBeachBall, IslandWalkPlayer.BeachBall, LabGame |

## Runtime/SpecialItems/BezierStairs

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [BezierStairDefinition.cs](../../CoralBayNext/Runtime/SpecialItems/BezierStairs/BezierStairDefinition.cs) | 35 | BezierStairDefinition, StairShape | InitialControls, Preview, Place | BezierStairHandler, BuildingArchitectureTests, FurnishedBuildingPreset, IslandBuildingEditor.Passage |
| [BezierStairHandler.cs](../../CoralBayNext/Runtime/SpecialItems/BezierStairs/BezierStairHandler.cs) | 271 | BezierStairHandler | SupportsDefinition, Supports, BindTool, PreparePlacement, Locate, Preview, Draw, Pick, IndoorPoints, OutdoorPoints, Handle, Resolve, ResolvedPoints, ValidateConfiguration, Create, NewPathNode, AddCompanions, CreateView, PreviewGeometry, SyncView | BezierStairDefinition, BezierStairPathTool, IslandBuildingEditor.Rotation, SlideBuildingHandler |
| [BezierStairPathTool.cs](../../CoralBayNext/Runtime/SpecialItems/BezierStairs/BezierStairPathTool.cs) | 521 | BezierStairPathTool | VisibleControl, AnchorAt, SelectionChanged, ApplyAdjustment, PreviewAdjustment, Refresh, ShowPreview, CancelGesture, RemovePoint, DetachPoint, MoveControl, FindInsertion, Sample, BeforeInput, BeginEndpointHeightDrag, EditHeightHandle, TryInsertRightAngle, Pick, EditPath, UpdateDrag, FinishDrag, SplitFlight, DrawPath, OnGUI, DrawHandleLine | BezierStairHandler, IslandBuildingEditor.Rotation, WaterSlidePathEditor |
| [BezierStairView.cs](../../CoralBayNext/Runtime/SpecialItems/BezierStairs/BezierStairView.cs) | 292 | BezierStairView | HitFlight, EvaluateSpan, Present, Edge, Release, OnEnable, LateUpdate, OnDisable, OnDestroy, SyncClearanceHouse, BuildWalkSurface, Face, BuildLandings, ClearFloor, Center, ForEachTread, Point, AddClearance | BezierStairHandler, BezierStairPathTool, HouseRoomConnectivity, RuntimeNegativeSpaceSystem |

## Runtime/SpecialItems/BezierStairs/Model

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [BezierStairNode.cs](../../CoralBayNext/Runtime/SpecialItems/BezierStairs/Model/BezierStairNode.cs) | 220 | BezierStairNode, BezierStairNodeCodec, StairEdgeAnchor | Copy, DefaultControls, Evaluate, SeparateReturnFlights, ReturnHalfWidth, SimplifyControls, BezierStairNode, References, RemapCopiedReferences, Remap, AfterDocumentEdited, Create, Write, Read, ReadAnchor, Validate | AttachmentParts, BalconyEdgeProvider, BezierStairDefinition, BezierStairHandler |
| [CoralBayNext.Model.asmref](../../CoralBayNext/Runtime/SpecialItems/BezierStairs/Model/CoralBayNext.Model.asmref) | 3 |  |  |  |

## Runtime/SpecialItems/BezierStairs

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [StairLandingLayout.cs](../../CoralBayNext/Runtime/SpecialItems/BezierStairs/StairLandingLayout.cs) | 225 | Flight, Landing, Section, StairLandingLayout | Section, Edge, Point, Measure, At, Flat, Right, StairLandingLayout, MakeLanding, FlightPoint, FlightLength, EdgePoint, Build | BezierStairPathTool, BezierStairView, BuildingGeometryPipeline, CoreFinishRegions |

## Runtime/SpecialItems/Boardwalk

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [BoardwalkAnchorGrowth.cs](../../CoralBayNext/Runtime/SpecialItems/Boardwalk/BoardwalkAnchorGrowth.cs) | 68 | BoardwalkAnchorGrowth, BoardwalkArcTable | BoardwalkArcTable, Interpolate, Distance, Parameter, MovePoint | BoardwalkPathEditor, BoardwalkViewCurrent, FlagstonePathMesh |
| [BoardwalkBuildingHandler.cs](../../CoralBayNext/Runtime/SpecialItems/Boardwalk/BoardwalkBuildingHandler.cs) | 101 | BoardwalkBuildingHandler | SupportsDefinition, BindTool, BeginPlacedItemEdit, HandleSelectionAction, RefreshActions, ValidateConfiguration, FindAnchor, TryResolvePlacement, Supports, Create, CanStartAtSocket, CreateFromSocket, CreateDeck, CreateView, SyncView | ArrivalThought, BoardwalkPathEditor, BoardwalkSetup, IslandBuildingEditor |
| [BoardwalkDefinition.cs](../../CoralBayNext/Runtime/SpecialItems/Boardwalk/BoardwalkDefinition.cs) | 41 | BoardwalkDefinition, PathHeightMode | CanReplaceWith, AcceptsSavedNode | BoardwalkBuildingHandler, BoardwalkPathEditor, BoardwalkSetup, BoardwalkViewCurrent |
| [BoardwalkPathEditor.cs](../../CoralBayNext/Runtime/SpecialItems/Boardwalk/BoardwalkPathEditor.cs) | 965 | BoardwalkPathEditor, EndpointPlacement | TryGetSelectedPointPivot, PanelGrip, EditHeightHandle, CancelPanelHeight, ResolvePoint, ResizeFitted, RemovePoint, DetachPoint, CancelGesture, CancelInput, EndTools, CloseExtraTool, RefreshEndpointActions, ToggleHouseMenu, CloseHouseMenu, ClearHouseEndpoints, SelectEndpoint, CreateEndpointBuilding, Run, ApplyAdjustment, PreviewAdjustment, ResetAdjustmentPreview, BeginInsertDrag, InsertPoint, Remove, Detach, Refresh, EditPath, EndpointPlacement, BeginEndpointPlacement, UpdateEndpointPreview, CreateBranch, PlaceBranch, FinishInsert, RefitDeckRails, ApplyEndpoint, MovePoint, FinishDrag, Apply, LateUpdate, CancelPointerDrag, CancelDrag, RefreshConnectedPaths, HandlePosition, PickNetworkPoint, TryPickNetworkEdge, UpdateBranchHover, DrawSnapRing, OnGUI | BoardwalkBuildingHandler, BoardwalkSetup, IslandBuildingEditor |
| [BoardwalkRailingCut.cs](../../CoralBayNext/Runtime/SpecialItems/Boardwalk/BoardwalkRailingCut.cs) | 251 | BoardwalkRailingCut | Segments, Opening, Edge, Boundary, InGap, OpenEntrance, TryCorner, At, ConnectCornerPosts, CutFitted, Local, Cut, Keep | BoardwalkPathEditor, IslandBuildingEditor, IslandBuildingEditor.CurveEdges, PathAnchorResolver |
| [BoardwalkViewCurrent.cs](../../CoralBayNext/Runtime/SpecialItems/Boardwalk/BoardwalkViewCurrent.cs) | 586 | BoardwalkRailingLayout, BoardwalkViewCurrent, Opening, Post | TryPickPost, RopeCenter, TryPickRailingForInsert, AddCenterLane, OnEnable, OnDisable, SetOffsetGuideMaterial, UpdateOffsetGuide, Sync, EndPosition, Pick, Quad, Box, Edge, Rope, AddPost, PreviewMove, EndMovePreview, OnDestroy, Build, CrossesOpening | BoardwalkBuildingHandler, BoardwalkDefinition, BoardwalkPathEditor, BoardwalkRailingCut |
| [FlagstoneMeadowMask.cs](../../CoralBayNext/Runtime/SpecialItems/Boardwalk/FlagstoneMeadowMask.cs) | 100 | FlagstoneMeadowMask | Initialize, SetRoad, Mark, LateUpdate, OnDestroy | BoardwalkViewCurrent |
| [FlagstonePathMesh.cs](../../CoralBayNext/Runtime/SpecialItems/Boardwalk/FlagstonePathMesh.cs) | 116 | FlagstonePathMesh | Build, Noise, Surface, Vertex, Face | BoardwalkViewCurrent |

## Runtime/SpecialItems/Boardwalk/Model

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [BoardwalkNode.cs](../../CoralBayNext/Runtime/SpecialItems/Boardwalk/Model/BoardwalkNode.cs) | 36 | BoardwalkNode | WithinPathBounds, Copy, Validate | AnchorReferenceValidation, ArrivalThought, AttachmentParts, BalconyEdgeProvider |
| [BoardwalkNodeCodec.cs](../../CoralBayNext/Runtime/SpecialItems/Boardwalk/Model/BoardwalkNodeCodec.cs) | 114 | BoardwalkNodeCodec | References, RemapCopiedReferences, Create, Validate, Write, Read |  |
| [CoralBayNext.Model.asmref](../../CoralBayNext/Runtime/SpecialItems/Boardwalk/Model/CoralBayNext.Model.asmref) | 3 |  |  |  |

## Runtime/SpecialItems/Boardwalk

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [RibbonEdgeProvider.cs](../../CoralBayNext/Runtime/SpecialItems/Boardwalk/RibbonEdgeProvider.cs) | 117 | RibbonEdge, RibbonEdgeProvider, StairEdge | Edges, AfterPlacement, AttachmentEdges, StairEdge, WorldPoint, Sample, CreateGuide, RibbonEdge |  |

## Runtime/SpecialItems/BuildingPreset

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [FurnishedBuildingPreset.cs](../../CoralBayNext/Runtime/SpecialItems/BuildingPreset/FurnishedBuildingPreset.cs) | 130 | FurnishedBuildingPreset, Part, RootKind | FitDiningDeck, Point, Add, Place | BuildingArchitectureTests, BuildingLayoutCommands, BuildingMeshBuilder, CurvedPool |

## Runtime/SpecialItems/BuildingPreset/WalkIn

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [HeldBuildingPreset.cs](../../CoralBayNext/Runtime/SpecialItems/BuildingPreset/WalkIn/HeldBuildingPreset.cs) | 43 | HeldBuildingPreset | ShortcutIcon, Bind, InterruptUse, OnDisable, UseFrame | WalkBackpack.Belt |

## Runtime/SpecialItems/Clock/WalkIn

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [HeldClock.cs](../../CoralBayNext/Runtime/SpecialItems/Clock/WalkIn/HeldClock.cs) | 33 | HeldClock | UseFrame |  |

## Runtime/SpecialItems

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [CoralBayNext.Runtime.asmref](../../CoralBayNext/Runtime/SpecialItems/CoralBayNext.Runtime.asmref) | 3 |  |  |  |

## Runtime/SpecialItems/CurvedFurniture

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [CurvedFurniture.cs](../../CoralBayNext/Runtime/SpecialItems/CurvedFurniture/CurvedFurniture.cs) | 218 | Builder, CurvedFurniture | ApplyItem, WriteMesh, Build, OnDestroy, Builder, Add, At, Sweep, Profile, Make, Upholster, Append, Station | CurvedFurnitureAssets, HeldBuildingPreset, HeldHammer, HouseRoomConnectivity |

## Runtime/SpecialItems/FloatingProps/WalkIn

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [FloatSeat.cs](../../CoralBayNext/Runtime/SpecialItems/FloatingProps/WalkIn/FloatSeat.cs) | 64 | FloatSeat | ApplyPose, Approach, Initialize, AttractionForAge, OnBegin, ResidentInput, Advance, RouteToApproach | WalkFloatingProp |
| [WalkAvatar.FloatRing.cs](../../CoralBayNext/Runtime/SpecialItems/FloatingProps/WalkIn/WalkAvatar.FloatRing.cs) | 18 | WalkAvatar | PoseFloatRing | FloatSeat, IslandResident, IslandResident.Actions, IslandResident.ItemHandling |
| [WalkFloatingProp.cs](../../CoralBayNext/Runtime/SpecialItems/FloatingProps/WalkIn/WalkFloatingProp.cs) | 175 | Seating, WalkFloatingProp | Awake, Paddle, TryGetSeaContact, OnWater, SeaPlacement, FindBed, LateUpdate, AvoidPlayer, Restore, OnDisable | FloatSeat, GoodWaterContacts, PostcardConditions, WalkBeachBall |

## Runtime/SpecialItems/Hammer/WalkIn

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [HeldHammer.cs](../../CoralBayNext/Runtime/SpecialItems/Hammer/WalkIn/HeldHammer.cs) | 56 | HeldHammer | OnEnable, OnDisable, InterruptUse, UseFrame |  |

## Runtime/SpecialItems/Hammock

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [IslandBuildingEditor.Hammock.cs](../../CoralBayNext/Runtime/SpecialItems/Hammock/IslandBuildingEditor.Hammock.cs) | 168 | IslandBuildingEditor | IsHammock, SelectedHammock, DrawHammockHandles, BeginHammockHandle, CancelHammockAnchor, UpdateHammockAnchor, PickSurface, PickHammockEnd, DrawHammockPlacement, ClearHammockTool | ArrivalIslandWorld, ArrivalThought, BezierStairDefinition, BoardwalkPathEditor |

## Runtime/SpecialItems/Hammock/WalkIn

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [WalkHammock.cs](../../CoralBayNext/Runtime/SpecialItems/Hammock/WalkIn/WalkHammock.cs) | 156 | WalkHammock | Start, EndPoint, ResolvePoint, EnsureMesh, Bind, Preview, LateUpdate, RefreshShape, Draw, Local, Quad, Rope, OnDestroy | IslandBuildingEditor.Hammock |

## Runtime/SpecialItems/HangingChair

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [IslandBuildingEditor.HangingChair.cs](../../CoralBayNext/Runtime/SpecialItems/HangingChair/IslandBuildingEditor.HangingChair.cs) | 148 | IslandBuildingEditor | IsChair, SelectedChair, DrawChairHandles, BeginChairHandle, CancelChairAnchor, UpdateChairAnchor, SingleMountPose, TrySingleDrop, PlaceSingleMount, PreviewChair | ArrivalIslandWorld, ArrivalThought, BezierStairDefinition, BoardwalkPathEditor |

## Runtime/SpecialItems/HangingChair/WalkIn

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [HangingChair.cs](../../CoralBayNext/Runtime/SpecialItems/HangingChair/WalkIn/HangingChair.cs) | 73 | HangingChair | Start, ProjectPush, Bind, LateUpdate, RefreshShape, Draw | CurvedFurnitureAssets, IslandBuildingEditor.HangingChair, ReceptionBackdropAssets |

## Runtime/SpecialItems/House/Model

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [CoralBayNext.Model.asmref](../../CoralBayNext/Runtime/SpecialItems/House/Model/CoralBayNext.Model.asmref) | 3 |  |  |  |

## Runtime/SpecialItems/House/Structure

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [CoralBayNext.Runtime.asmref](../../CoralBayNext/Runtime/SpecialItems/House/Structure/CoralBayNext.Runtime.asmref) | 3 |  |  |  |

## Runtime/SpecialItems/House/Structure/Definitions

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [HouseDefinition.cs](../../CoralBayNext/Runtime/SpecialItems/House/Structure/Definitions/HouseDefinition.cs) | 22 | HouseDefinition |  | BuildingArchitectureTests, ConstructionListSetup, HouseAssembly, HouseBuildingHandler |

## Runtime/SpecialItems/House/Structure/Editor

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [HouseAdjustmentPanel.cs](../../CoralBayNext/Runtime/SpecialItems/House/Structure/Editor/HouseAdjustmentPanel.cs) | 31 | HouseAdjustmentPanel | Bind | HouseEaveAdjustmentPanel, HouseEditorUI |
| [HouseBuildingHandler.cs](../../CoralBayNext/Runtime/SpecialItems/House/Structure/Editor/HouseBuildingHandler.cs) | 347 | HouseBuildingHandler | PrepareInitialView, OnEnable, OnDisable, OnFixtureCut, Update, RefreshFloorCuts, Find, SupportsDefinition, AcceptsChild, CanAddChildren, IsContainer, CanOpenInventory, ShowProperties, AllowScale, ShowTransformHandles, RedirectSelection, RefreshActions, RefreshContext, PreparePlacement, TryResolvePlacement, TryGetDragPlane, ConstrainManipulation, CloseEditor, ValidateConfiguration, ApplyPose, Supports, CreateView, ChildParent, CoreDefinition, Build, Create, CanAttachToBoardwalk, TryResolveEntrance, DestinationEntrance, AttachBuildingToBoardwalk | ArrivalDockTests, ArrivalThought, BoardwalkPathEditor, HouseEditorUI |
| [HouseColorPicker.cs](../../CoralBayNext/Runtime/SpecialItems/House/Structure/Editor/HouseColorPicker.cs) | 123 | HouseColorPicker | Present, ReadColor, CancelDrag, OnDisable, Position, OnPointerDown, Pick, OnDrag, OnPointerUp, OnPopulateMesh, Vertex, Disc, Dot | BuildingPropertiesUI.Finishes, HouseEditorUI.Materials |
| [HouseEaveAdjustmentPanel.cs](../../CoralBayNext/Runtime/SpecialItems/House/Structure/Editor/HouseEaveAdjustmentPanel.cs) | 9 | HouseEaveAdjustmentPanel |  |  |
| [HouseEditorUI.cs](../../CoralBayNext/Runtime/SpecialItems/House/Structure/Editor/HouseEditorUI.cs) | 1341 | ActionTab, HighlightMode, HouseEditorUI | ShowFloorActions, ObserveFixtureState, ToggleCeilingShape, TurnOrientation, RememberFinishes, EditableStructures, PlatformFamily, IsHousePlatform, HighlightedStructures, CycleHighlight, IsEditingStructure, Bind, SetSelected, BeginBuildingMode, PrepareStructure, ReturnToWholeHouse, ResumeStructure, Definition, AvailableBlocks, Row, RefreshBuildingMode, Choice, BuildBuildingMode, string, DeleteSelectedBlock, ResolveAdjustment, UpperFloorBlock, UpperCaption, DefaultBlock, UpdateSnapLabel, SnapPosition, AddChildPlatform, AddUpperFloor, SelectAfterEdit, SelectNewStructure, CaptureFixtures, RestoreReplacementWhenReady, CacheClippedFixtures, ReleaseCustomAdjustment, HasShapeHandles, ToggleEaveControlPoints, CommitAdjustment, PlatformSize, ApplyPlatformEdit, EndBuildingMode, Update, PreviewPlatformFamily, CommitStructureTransform, RemoveCaption, StyleRemove, BuildSceneMenu, MenuAction, CloseSceneMenu, OpenSceneMenu, MenuCamera, PickStructure, SelectBlockAt, LateUpdate, IsWallRenderer, SetRoofHandle, RoofHandles, HandleAxis, IsDraggableEdge, IsGableEdge, EdgeSegment, BeginRoofHandle, ConsiderPoint, PreviewRoofHandle, FinishRoofHandle, OnGUI, OnDisable | BuildingPropertiesUI, BuildingPropertiesUI.Finishes, BuildingWorldData, HouseAdjustmentPanel |
| [HouseEditorUI.Materials.cs](../../CoralBayNext/Runtime/SpecialItems/House/Structure/Editor/HouseEditorUI.Materials.cs) | 336 | HouseEditorUI | UpdateWarmup, WarmPicker, Valid, when, readonly, Sample, BindMaterialPicker, CreateSampleButton, ChoosePaint, ApplyColor, PreviewColor, SetMaterialSlot, ToggleMaterialPage, BackFromMaterials, ChoiceName, SlotName, PresentMaterialPicker, DrawMaterialChoices, PresentSurfaceTabs, PresentSample, PresentPaints | BuildingPropertiesUI, BuildingPropertiesUI.Finishes, BuildingWorldData, HouseAdjustmentPanel |
| [HouseEditorUI.PlatformOutline.cs](../../CoralBayNext/Runtime/SpecialItems/House/Structure/Editor/HouseEditorUI.PlatformOutline.cs) | 127 | HouseEditorUI | DeleteOutlineSelection, BindOutlinePresets, ShowOutlinePresets, ToggleOutline, StopOutline, PreviewOutline, UpdateOutline, DrawOutline | BuildingPropertiesUI, BuildingPropertiesUI.Finishes, BuildingWorldData, HouseAdjustmentPanel |
| [HouseEditorUI.ScopeFinishes.cs](../../CoralBayNext/Runtime/SpecialItems/House/Structure/Editor/HouseEditorUI.ScopeFinishes.cs) | 159 | HouseEditorUI | EndCeilingView, BindScopeFinishes, Brush, RefreshScopeEntry, CloseScope, ToggleScope, RefreshScopePicker, ApplyScope | BuildingPropertiesUI, BuildingPropertiesUI.Finishes, BuildingWorldData, HouseAdjustmentPanel |
| [HouseFixtureEditCache.cs](../../CoralBayNext/Runtime/SpecialItems/House/Structure/Editor/HouseFixtureEditCache.cs) | 215 | Entry, HouseFixtureEditCache | Clear, Capture, Reframe, ReplaceBlock, RestoreFloor, Restore, RestoreBlocks, CollectRestorations, Fits | ArrivalVoyage, BuildingMeshBuilder, FinishPreviewCache, HouseEditorUI |
| [HouseFloorNavigation.cs](../../CoralBayNext/Runtime/SpecialItems/House/Structure/Editor/HouseFloorNavigation.cs) | 203 | HouseFloorNavigation | UpdateHeldItem, BindUI, Update, ToggleWalls, RefreshWallButton, RefreshContext, NextFloor, Switch, ResetContext, ApplyVisibility | HouseBuildingHandler, HouseEditorUI, HouseSetup |
| [HouseMaterialCard.cs](../../CoralBayNext/Runtime/SpecialItems/House/Structure/Editor/HouseMaterialCard.cs) | 20 | HouseMaterialCard | SetSample | HouseEditorUI.Materials, ItemCompositionTests |
| [HouseMaterialPalette.cs](../../CoralBayNext/Runtime/SpecialItems/House/Structure/Editor/HouseMaterialPalette.cs) | 14 | HouseMaterialPalette |  | HouseEditorUI.Materials, ItemCompositionTests |
| [HouseOutlinePresetIcon.cs](../../CoralBayNext/Runtime/SpecialItems/House/Structure/Editor/HouseOutlinePresetIcon.cs) | 85 | HouseOutlinePreset, HouseOutlinePresetIcon | Regular, BoundsOf, Fit, Matches, OnPopulateMesh | HouseEditorUI.PlatformOutline, HouseOutlineTool |
| [HouseOutlineTool.cs](../../CoralBayNext/Runtime/SpecialItems/House/Structure/Editor/HouseOutlineTool.cs) | 340 | HouseOutlineTool | HouseOutlineTool, Bind, World, Pointer, Pick, FittedRails, PreviewRails, EndRailPreview, Commit, Cancel, ApplyPreset, DeleteSelected, Update, HandlePointer, SnapCorner, Consider, Draw | HouseEditorUI.PlatformOutline |
| [HousePlacement.cs](../../CoralBayNext/Runtime/SpecialItems/House/Structure/Editor/HousePlacement.cs) | 71 | HousePlacement | SurfaceFloor, FloorForSupport, StructureBookFloor, CollectChangedRoomEdges | BuildingLayoutCommands, IslandBuildingEditor, IslandBuildingEditor.CurveEdges, IslandBuildingEditor.Handbook |
| [HouseStructureOperations.cs](../../CoralBayNext/Runtime/SpecialItems/House/Structure/Editor/HouseStructureOperations.cs) | 242 | HouseStructureOperations | PlanOutline, SnapRoom, InheritFinishes, FindUnsupportedWallFixtures, IsWall, UpperPosition, ExistingUpperFloor, AddUpperFloor, ApplyTransform | HouseEditorUI, HouseOutlineTool |
| [HouseWallFixtureClip.cs](../../CoralBayNext/Runtime/SpecialItems/House/Structure/Editor/HouseWallFixtureClip.cs) | 38 | HouseWallFixtureClip | Awake, StillCut, LateUpdate | HouseBuildingHandler |
| [HouseWallPlacement.cs](../../CoralBayNext/Runtime/SpecialItems/House/Structure/Editor/HouseWallPlacement.cs) | 165 | HouseWallPlacement | TryFindWall, Valid, ClampExisting, Include, FloorAtWall, TryResolve, FitAtClick | HouseBuildingHandler, HouseEditorUI, HousePlacement, IslandBuildingEditor |

## Runtime/SpecialItems/House/Structure/Geometry

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [BalconyEdgeProvider.cs](../../CoralBayNext/Runtime/SpecialItems/House/Structure/Geometry/BalconyEdgeProvider.cs) | 112 | BalconyEdgeProvider, Edge | Perimeter, Edges, Sides, RemapEdges, Edge, WorldPoint, CreateGuide, Local | BezierPath, BezierStairView, BoardwalkRailingCut, BoardwalkViewCurrent |
| [BuildingGeometryPipeline.cs](../../CoralBayNext/Runtime/SpecialItems/House/Structure/Geometry/BuildingGeometryPipeline.cs) | 177 | BuildingGeometryPipeline, PartCache | Update, CutStairHeadroom, Snapshot, SameVolumes, SameOpenings, SameInstances | BuildingArchitectureTests, HouseRoomConnectivity |

## Runtime/SpecialItems/House/Structure/Geometry/Core

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [BuildingCoreSolvers.cs](../../CoralBayNext/Runtime/SpecialItems/House/Structure/Geometry/Core/BuildingCoreSolvers.cs) | 78 | CoreSolver, InstanceResolver | Resolve, Solve | BuildingGeometryPipeline, HouseRoomConnectivity |
| [BuildingGeometryData.cs](../../CoralBayNext/Runtime/SpecialItems/House/Structure/Geometry/Core/BuildingGeometryData.cs) | 249 | BoundaryLoop, BuildingGeometryResult, BuildingInstance, BuildingPart, BuildingPartKind, BuildingPartParameters, BuildingPartResult, CeilingSurface, ClippedSegment, CoreOccupancyData, CoreVolume, CoreVolumeParameters, FloorCeilingResult, FloorOccupancyData, GeneratedObject, GeneratedSegment, Opening, PlanarSurface, PlaneData, PolygonSet2D, ResolvedBuildingData, SurfaceKind, WallGeometryResult | Corners, DrawJamb, CoreVolume, BuildingPart, SameParameters, SameExceptConeDimensions, ResolvedBuildingData, PolygonSet2D, CopyPaths, Copy, SameAs, PlaneData, Project, Unproject, Equals, GetHashCode, BoundaryLoop, FloorOccupancyData, Loops, RoofSection, CoreOccupancyData, PlanarSurface, ClippedSegment, GeneratedSegment, GeneratedObject, WallGeometryResult, FloorCeilingResult, BuildingPartResult, BuildingGeometryResult | AdjustableRidgeRoofSolver, BalconySolver, BezierWindow, BoardwalkRailingCut |
| [CoreOccupancyQuery.cs](../../CoralBayNext/Runtime/SpecialItems/House/Structure/Geometry/Core/CoreOccupancyQuery.cs) | 517 | BandEdge, Cell, CoreOccupancyQuery, GeometryMath, RoomInteriorSections | Point, Vector, Rectangle, Region, Triangulate, BandEdge, X, At, TriangulateBands, AddTriangle, Patch, BoxCorners, Section, Hull, Cross, Prism, RoomInteriorSections, AddRoof, VaultCell, AddCeilingReturns, Add, TrimSlab, StoreySection, LowerRoomSection, VaultSection, RoofSection, Slice, CoreOccupancyQuery, Wall, FrameSection, ForeignSection, Triangles, GetOuterRegionAtHeight, GetOuterPlaneSection, GetWallPlaneSection, ClipSegment, Clip, Keep | AdjustableRidgeRoofSolver, BalconySolver, BezierWindow, BuildingArchitectureTests |
| [HousePlanGeometry.cs](../../CoralBayNext/Runtime/SpecialItems/House/Structure/Geometry/Core/HousePlanGeometry.cs) | 112 | HousePlanGeometry | Walls, Scale, World, BalconyOutline, Expand, Offset, BoundsOf, CenterSpan, RidgeEaves, Tip, RidgeEnds | BalconyEdgeProvider, BalconySolver, BuildingPartSolver, ConeRoofSolver |

## Runtime/SpecialItems/House/Structure/Geometry/Mesh

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [BuildingMeshBuilder.cs](../../CoralBayNext/Runtime/SpecialItems/House/Structure/Geometry/Mesh/BuildingMeshBuilder.cs) | 630 | Buffers, BuildingMeshEntry, BuildingMeshResult, Cached, Edge, MeshAssembler, MeshBuilder, ObjectEntry, PlanarSurfaceMeshBuilder, RoofWallSeams | Key, StoreWall, DetachWall, Warm, DisplayMesh, ReleaseMeshes, BuildingMeshResult, Build, Upload, Prepare, Participates, Shared, Stitch, GroupSurfaces, Add, BuildInitialAsync, SegmentSurfaces, Dispose, Release, MeshAssembler, Apply, ApplyInitialAsync, ApplyGroups, SetVisibility, Owns, IsWall, DisableColliders, UpdatePreviewRoofs, TrackPreviewRoof, RoofPreviewMatrix, SetConePreviewScale | BalconyEdgeProvider, BezierPath, BezierStairView, BezierWindow |
| [CeilingTimber.cs](../../CoralBayNext/Runtime/SpecialItems/House/Structure/Geometry/Mesh/CeilingTimber.cs) | 455 | CeilingTimber, End, Frame, Layout, Line, Sweep | Layout, Add, Build, Plan, End, At, Cut, Weld, Edge, Trace, Connect, Angle, Butt, Miter, Sweep, Profile, Member, Along, Crown, Point, Cap, Vertex, Tri | BalconyEdgeProvider, BeachBallPlay, BezierStairPathTool, BezierStairView |
| [FinishPreviewCache.cs](../../CoralBayNext/Runtime/SpecialItems/House/Structure/Geometry/Mesh/FinishPreviewCache.cs) | 80 | Entry, FinishPreviewCache | FinishPreviewCache, Click, Rank, Size, Find, Has, Drop, Store, Clear | ArrivalVoyage, BuildingMeshBuilder, HouseEditorUI.Materials, HouseFixtureEditCache |
| [RoofPreviewQueue.cs](../../CoralBayNext/Runtime/SpecialItems/House/Structure/Geometry/Mesh/RoofPreviewQueue.cs) | 196 | Group, Roof, RoofPreviewQueue | Release, Key, Store, Retire, Warm, Wanted, Prepare, Matches, Update, DiscardPending, Dispose | AdjustableRidgeRoofSolver, BalconySolver, BuildingArchitectureTests, BuildingGeometryData |
| [WallCladding.cs](../../CoralBayNext/Runtime/SpecialItems/House/Structure/Geometry/Mesh/WallCladding.cs) | 500 | Part, WallCladding | Pattern, Schedule, Generate, Preview, Prepare, Project, Build, Seed, Panel, Trim, PreviewReturns, Join, PreviewCorners, CornerPosts, Return, Courses, Y, X, Block, P, Board, Piece, Convex, Draw, At, Depth, Vertex | BuildingArchitectureTests, BuildingMeshBuilder, CurvedPool, FurnishedBuildingPreset |

## Runtime/SpecialItems/House/Structure/Geometry/Parts/Balcony

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [BalconySolver.cs](../../CoralBayNext/Runtime/SpecialItems/House/Structure/Geometry/Parts/Balcony/BalconySolver.cs) | 26 | BuildingPartSolver | Balcony | AdjustableRidgeRoofSolver, BalconyEdgeProvider, BuildingGeometryPipeline, BuildingPartSolver |

## Runtime/SpecialItems/House/Structure/Geometry/Parts

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [BuildingPartSolver.cs](../../CoralBayNext/Runtime/SpecialItems/House/Structure/Geometry/Parts/BuildingPartSolver.cs) | 206 | BuildingPartSolver | Solve, SolveAll, Preview, UncutSlopes, AddRoofSurface, SealRoof, Edge, PavilionFrame, At, Extension, OuterBay, Post, Member, Face, Grain | AdjustableRidgeRoofSolver, BalconyEdgeProvider, BalconySolver, BuildingGeometryPipeline |

## Runtime/SpecialItems/House/Structure/Geometry/Parts/Roofs

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [AdjustableRidgeRoofSolver.cs](../../CoralBayNext/Runtime/SpecialItems/House/Structure/Geometry/Parts/Roofs/AdjustableRidgeRoofSolver.cs) | 41 | BuildingPartSolver | AdjustableRidge, World, Face | BalconyEdgeProvider, BalconySolver, BuildingGeometryPipeline, BuildingPartSolver |
| [ConeRoofSolver.cs](../../CoralBayNext/Runtime/SpecialItems/House/Structure/Geometry/Parts/Roofs/ConeRoofSolver.cs) | 116 | BuildingPartSolver | Cone, Lift, Slope, Side, Face, BaseConeEaves | AdjustableRidgeRoofSolver, BalconyEdgeProvider, BalconySolver, BuildingGeometryPipeline |
| [FrameRoomSolver.cs](../../CoralBayNext/Runtime/SpecialItems/House/Structure/Geometry/Parts/Roofs/FrameRoomSolver.cs) | 195 | BuildingPartSolver | FrameCorners, FrameRoom, Face, Panel | AdjustableRidgeRoofSolver, BalconyEdgeProvider, BalconySolver, BuildingGeometryPipeline |
| [LaidRoofCourses.cs](../../CoralBayNext/Runtime/SpecialItems/House/Structure/Geometry/Parts/Roofs/LaidRoofCourses.cs) | 447 | CourseEdgeSection, Finish, LaidRoofCourses, ProfileEdge | LaidRoofCourses, Generate, ProfileEdge, Contains, ExposedEdges, AddProfile, World, Grain, AddShingles, Joint, Corner, OnRoofBoundary, Include, Emit, Add, CloseCrown, Rim, AddSharedCaps, Panel | BuildingPartSolver, CoconutPalmImporter, ConstructionListPanel, GableWallShell |
| [PolygonRidgeRoof.cs](../../CoralBayNext/Runtime/SpecialItems/House/Structure/Geometry/Parts/Roofs/PolygonRidgeRoof.cs) | 95 | BuildingPartSolver | PolygonRidge, Value, World, Wing | AdjustableRidgeRoofSolver, BalconyEdgeProvider, BalconySolver, BuildingGeometryPipeline |
| [TimberEaves.cs](../../CoralBayNext/Runtime/SpecialItems/House/Structure/Geometry/Parts/Roofs/TimberEaves.cs) | 125 | TimberEaves | EdgeColor, Build, Lining, Offset, Station, Extrude, Beam, Edge | SurfaceMaterialPipeline |
| [VaultedCeiling.cs](../../CoralBayNext/Runtime/SpecialItems/House/Structure/Geometry/Parts/Roofs/VaultedCeiling.cs) | 203 | RoofFootprint, VaultedCeiling | RoofFootprint, OnEave, TrimFinish, VaultedCeiling, Map, Plan, Lift, OnSlope, Line, Finish, Inside | BuildingGeometryData, BuildingGeometryPipeline, BuildingPartSolver, CoreOccupancyQuery |

## Runtime/SpecialItems/House/Structure/Geometry/Parts

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [SurfaceMaterialPipeline.cs](../../CoralBayNext/Runtime/SpecialItems/House/Structure/Geometry/Parts/SurfaceMaterialPipeline.cs) | 343 | Entry, ISurfaceMaterialGenerator, RoofCover, SurfaceMaterialPipeline, ThatchSurfaceGenerator | SurfaceMaterialPipeline, Register, Resolve, Decorate, Apply, Plain, Build, Random01, GenerateCone, OnCone, Triangle, BladeColor, Hem, Ribbon, Noise, Generate, OnSegment, RoofEdge, P, ColorAt, A | ArrivalVoyage, BuildingMeshBuilder, FinishPreviewCache, HouseFixtureEditCache |

## Runtime/SpecialItems/House/Structure/Geometry

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [PlatformEdgeProvider.cs](../../CoralBayNext/Runtime/SpecialItems/House/Structure/Geometry/PlatformEdgeProvider.cs) | 217 | Edge, PlatformEdgeProvider | Edges, Local, World, House, Edge, RemapStation, SnapRanges, Point, Top, WorldPoint, CreateGuide, GuideHandle, VisibleRanges, Add, Cross, Inside | BalconyEdgeProvider, BezierPath, BezierStairView, BoardwalkRailingCut |

## Runtime/SpecialItems/House/Structure/Geometry/Surfaces

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [CoreFinishRegions.cs](../../CoralBayNext/Runtime/SpecialItems/House/Structure/Geometry/Surfaces/CoreFinishRegions.cs) | 89 | CoreFinishRegions | AssignInteriorReturns, Assign, Split, Expanded | BuildingGeometryPipeline, FrameRoomSolver, WallSolver |
| [FloorCeilingSolver.cs](../../CoralBayNext/Runtime/SpecialItems/House/Structure/Geometry/Surfaces/FloorCeilingSolver.cs) | 177 | FloorCeilingSolver | LiningPlane, Solve, FinishInteriorFace, Slab, Inside | BezierStairHandler, BuildingGeometryPipeline, CoreOccupancyQuery, FrameRoomSolver |
| [GableWallShell.cs](../../CoralBayNext/Runtime/SpecialItems/House/Structure/Geometry/Surfaces/GableWallShell.cs) | 151 | GableWallShell | GableWallShell, Profile, Distance, Emit, Walls | CoreOccupancyQuery, HouseBlockView |
| [WallSolver.cs](../../CoralBayNext/Runtime/SpecialItems/House/Structure/Geometry/Surfaces/WallSolver.cs) | 210 | WallSolver | Solve, RemoveWallCoverage, Collect, Cuts, TrimOverlaps, Faces | BuildingGeometryPipeline, CoreOccupancyQuery, FloorCeilingSolver, GableWallShell |

## Runtime/SpecialItems/House/Structure/Model

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [CoralBayNext.Model.asmref](../../CoralBayNext/Runtime/SpecialItems/House/Structure/Model/CoralBayNext.Model.asmref) | 3 |  |  |  |
| [HouseNode.cs](../../CoralBayNext/Runtime/SpecialItems/House/Structure/Model/HouseNode.cs) | 36 | HouseDocumentOperations, HouseFloorNode, HouseNode | Transform, CanAlignWith, Copy | ArrivalThought, BalconyLayoutTests, BezierStairHandler, BuildingArchitectureTests |
| [HouseNodeCodec.cs](../../CoralBayNext/Runtime/SpecialItems/House/Structure/Model/HouseNodeCodec.cs) | 75 | HouseFinishDefaultsCodec, HouseFloorNodeCodec, HouseNodeCodec | Write, Read, FindConflicts, Compatible, MovesChildren, ValidateIndividual, Create, AcceptsChild, MoveDescendantsWhenDuplicated, Validate, AcceptsReparentedChild, AllowsReparenting |  |

## Runtime/SpecialItems/House/Structure/Presentation

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [HouseAssembly.cs](../../CoralBayNext/Runtime/SpecialItems/House/Structure/Presentation/HouseAssembly.cs) | 78 | HouseAssembly, HouseAssemblyPart, HouseAssemblyStructure | PlaceLayout, Read | BuildingArchitectureTests, HouseBuildingHandler, HouseStructureSetup |
| [HouseRoomConnectivity.cs](../../CoralBayNext/Runtime/SpecialItems/House/Structure/Presentation/HouseRoomConnectivity.cs) | 953 | HouseRoomConnectivity, PreparedHouse, RoofGeometry, WallSupport | WarmFinish, SetStructure, RoofKey, SaveRoof, WarmHouse, Wanted, Release, OwnsGeneratedObject, IsGeneratedWall, SetInteractiveCone, PreviewCeiling, CeilingView, IsExteriorCutawayFloor, SetWallVisibility, SetStructureEditing, RefreshFixtureOccupancy, RefreshNow, BuildFinishedHouse, FinishBindingsChanged, OpeningsChanged, OnEnable, OnDisable, LateUpdate, SyncRoomWaterAndDecks, QueueSelectedRoof, DrawSelectedRoof, CacheRoofGeometry, ReleaseRoofGeometry, Collect, CaptureInstances, ToHouse, CaptureInstance, ShowLoadingBlock, ReleaseLoadingRoofs, BuildInitialViewAsync, Rebuild, RefreshRoofAsync, when, CaptureOpenings, BuildRoofPreviews, PreviewShell, MaterialFor, ObjectFor, SetPreviews, SupportsWallArea, WallSupport, FitsContour, Fits, FindPlacementWall, OnDestroy | BalconyLayoutTests, BezierStairView, BezierWindow, BuildingMeshBuilder |
| [HouseStructureBlock.cs](../../CoralBayNext/Runtime/SpecialItems/House/Structure/Presentation/HouseStructureBlock.cs) | 13 | HouseStructureBlock |  | HouseStructureSetup |
| [HouseView.cs](../../CoralBayNext/Runtime/SpecialItems/House/Structure/Presentation/HouseView.cs) | 133 | HouseView | CollectParts, ShowLevel, SetStructureEditing, LateUpdate, RefreshVisibility, RefreshFixtures, FacesCamera, FindFixtureWall | HouseBuildingHandler, HouseEditorUI, HouseFixtureEditCache, HouseFloorNavigation |
| [HouseVisualPart.cs](../../CoralBayNext/Runtime/SpecialItems/House/Structure/Presentation/HouseVisualPart.cs) | 17 | HouseVisualPart, HouseVisualPartKind |  | BuildingMeshBuilder, HouseBlockBuildingHandler, HouseBlockView, HouseBlockView.Frame |
| [RoomLamp.cs](../../CoralBayNext/Runtime/SpecialItems/House/Structure/Presentation/RoomLamp.cs) | 14 | RoomLamp | OnEnable, OnDisable | BuildingItemViewFactory, RoomLightField |
| [RoomLightField.cs](../../CoralBayNext/Runtime/SpecialItems/House/Structure/Presentation/RoomLightField.cs) | 319 | Grid, RoomLightField | Register, Remove, Clear, Tick, Publish, Barrier, Grid, Add, Spread | GoodWaterSetup, HouseRoomConnectivity, WalkBackpack.Grid, WalkDryVolume |

## Runtime/SpecialItems/House/WalkIn

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [ResidentHomeDeck.cs](../../CoralBayNext/Runtime/SpecialItems/House/WalkIn/ResidentHomeDeck.cs) | 75 | ResidentHomeDeck | AttractionForAge, Contains, Serves, Plan, Use, PoseFor, Cancel | IslandResident, IslandResidents |
| [WalkDoor.cs](../../CoralBayNext/Runtime/SpecialItems/House/WalkIn/WalkDoor.cs) | 68 | Motion, WalkDoor | Awake, CapturePanels, FitSlidingPanels, Slide, Update, ResetInteraction | FixedBuildingProfiles, FixedWalkSeat, FloatSeat, IslandResident |
| [WalkRoom.cs](../../CoralBayNext/Runtime/SpecialItems/House/WalkIn/WalkRoom.cs) | 57 | WalkRoom | Contains, TryEntrance, Foot | HouseBlockBuildingHandler, IslandResidents, ResidentHomeDeck |

## Runtime/SpecialItems/HouseBlock

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [HouseBlockBuildingHandler.cs](../../CoralBayNext/Runtime/SpecialItems/HouseBlock/HouseBlockBuildingHandler.cs) | 90 | HouseBlockBuildingHandler | Definition, SupportsDefinition, Supports, CloseEditor, RefreshSelection, ValidateConfiguration, Create, CreateBlock, CreateView, CreateReplacement, ReplacementRemovals, PrepareInitialView, SyncView | BalconyLayoutTests, HouseBlockEditorUI, HouseBuildingHandler, HouseEditorUI |
| [HouseBlockDefinition.cs](../../CoralBayNext/Runtime/SpecialItems/HouseBlock/HouseBlockDefinition.cs) | 154 | HouseBlockDefinition, HouseFrameRoof, HouseFrameSection, HouseMaterialSlot, RoofMaterialOption | ColorFor, Resolve, FollowsRoof, SectionBase, LevelGround, FinishDefaultKey, ApplyFinishDefaults, AddBlock, MaterialSlots, RoofMaterial | BalconyEdgeProvider, BalconyLayoutTests, BezierStairHandler, BuildingArchitectureTests |
| [HouseBlockEditorUI.cs](../../CoralBayNext/Runtime/SpecialItems/HouseBlock/HouseBlockEditorUI.cs) | 90 | HouseBlockEditorUI | Bind, SetSelected, Refresh, Present, Apply, End, OnDisable, Update, OnGUI | HouseBlockBuildingHandler |
| [HouseBlockView.cs](../../CoralBayNext/Runtime/SpecialItems/HouseBlock/HouseBlockView.cs) | 487 | HouseBlockView | DeckCutBoundary, SetFootprint, Finish, FinishKey, SyncFinishSlots, SyncFrameFinishes, SyncFinishes, OnDestroy, SetPavilionPicker, ShowCoreSurfaces, RoofParameters, BaseEaveOffset, HandleEdge, Handle, BuildCore, EnsureWalls, SyncGableWalls, Sync, Child, Wall, Box | BezierStairHandler, BuildingArchitectureTests, HouseBlockBuildingHandler, HouseBlockEditorUI |
| [HouseBlockView.Frame.cs](../../CoralBayNext/Runtime/SpecialItems/HouseBlock/HouseBlockView.Frame.cs) | 164 | HouseBlockView | SectionBase, SectionWidth, SyncFrameLevels, FitsFrame, FrameCover, FrameParts, RoofExtension, SyncFrameFloorThickness, BuildFrameSurfaces | BezierStairHandler, BuildingArchitectureTests, HouseBlockBuildingHandler, HouseBlockEditorUI |
| [HouseFinishCatalog.cs](../../CoralBayNext/Runtime/SpecialItems/HouseBlock/HouseFinishCatalog.cs) | 19 | HouseFinishCatalog, HouseFinishPattern | Slot | HouseBlockDefinition, HouseFinish, ItemFinishView |

## Runtime/SpecialItems/HouseBlock/Model

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [CoralBayNext.Model.asmref](../../CoralBayNext/Runtime/SpecialItems/HouseBlock/Model/CoralBayNext.Model.asmref) | 3 |  |  |  |
| [HouseBlockNode.cs](../../CoralBayNext/Runtime/SpecialItems/HouseBlock/Model/HouseBlockNode.cs) | 144 | HouseBlockNode, HouseBlockNodeCodec | CanAlignWith, MaterialId, SetMaterial, Copy, ValidateIndividual, Create, AcceptsChild, Validate, ValidateGeometry, Write, WriteMap, Read | BalconyEdgeProvider, BalconyLayoutTests, BezierStairHandler, BuildingArchitectureTests |
| [HouseFootprint.cs](../../CoralBayNext/Runtime/SpecialItems/HouseBlock/Model/HouseFootprint.cs) | 86 | HouseFootprint | Cross, OnEdge, Intersects, RoofCenter, Valid | BalconyEdgeProvider, HouseBlockNode, HouseBlockView, HouseEditorUI.PlatformOutline |

## Runtime/SpecialItems/InspirationCamera/WalkIn

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [HeldInspirationCamera.cs](../../CoralBayNext/Runtime/SpecialItems/InspirationCamera/WalkIn/HeldInspirationCamera.cs) | 44 | HeldInspirationCamera | Bind, Evaluate, LateUpdate, UseFrame | InspirationPanel, WalkBackpack.InspirationCamera |
| [WalkBackpack.InspirationCamera.cs](../../CoralBayNext/Runtime/SpecialItems/InspirationCamera/WalkIn/WalkBackpack.InspirationCamera.cs) | 50 | WalkBackpack | EquipCamera, ReleaseCamera | BackpackPrefabTests, HeldBeachBall, HeldBuildingPreset, HeldEmptyHand |

## Runtime/SpecialItems/Ladder

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [WalkLadder.cs](../../CoralBayNext/Runtime/SpecialItems/Ladder/WalkLadder.cs) | 101 | WalkLadder | Top, OnEnable, OnDisable, LateUpdate, ApplyItem, Apply, Beam, ReachFromDeck, Reach | IslandBuildingEditor.ItemShapes, IslandWalkPlayer.Climb |

## Runtime/SpecialItems/OverwaterHammock

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [OverwaterNet.cs](../../CoralBayNext/Runtime/SpecialItems/OverwaterHammock/OverwaterNet.cs) | 89 | OverwaterNet | Awake, LateUpdate, Build, Strands, OnDestroy |  |

## Runtime/SpecialItems/PrivatePool

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [CurvedPool.cs](../../CoralBayNext/Runtime/SpecialItems/PrivatePool/CurvedPool.cs) | 268 | CurvedPool | BindOcean, OnEnable, OnDisable, LateUpdate, CapPost, Corner, SetWaterLevel, Awake, EnsureParts, FinishTargets, Part, Apply, TrimEnd, PlanScale, ScalePaths, DeckOpening, OpeningWorld, Set, Contains, Constrain, Fits, ClearMeshes, OnDestroy | GroundedPosts, IslandBuildingEditor.ItemShapes, ItemFinishView, PlatformEdgeProvider |
| [PoolItemView.cs](../../CoralBayNext/Runtime/SpecialItems/PrivatePool/PoolItemView.cs) | 15 | PoolItemView | InitializeView, ApplyItem |  |

## Runtime/SpecialItems/Railing

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [IslandBuildingEditor.RailingPlacement.cs](../../CoralBayNext/Runtime/SpecialItems/Railing/IslandBuildingEditor.RailingPlacement.cs) | 177 | IslandBuildingEditor, RailingPlacement | BeginCatalogRailDrag, CatalogRailOverWorld, PreviewCatalogRailDrag, EndCatalogRailDrag, CancelCatalogRailDrag, ToggleRailingMode, TryOpenRailingRange, PlaceRailingOnEdge | ArrivalIslandWorld, ArrivalThought, BezierStairDefinition, BoardwalkPathEditor |

## Runtime/SpecialItems/RefreshmentTray/WalkIn

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [RefreshmentTray.cs](../../CoralBayNext/Runtime/SpecialItems/RefreshmentTray/WalkIn/RefreshmentTray.cs) | 137 | RefreshmentTray, Serving | Approach, Awake, OnBegin, Advance, Ease, LateUpdate, OnEnd | LabPlayerInput, TrayObservation, WalkInLab |
| [WalkAvatar.Refreshment.cs](../../CoralBayNext/Runtime/SpecialItems/RefreshmentTray/WalkIn/WalkAvatar.Refreshment.cs) | 19 | WalkAvatar | RefreshmentMouth | FloatSeat, IslandResident, IslandResident.Actions, IslandResident.ItemHandling |

## Runtime/SpecialItems/SeaPlatform

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [IslandBuildingEditor.PlatformAir.cs](../../CoralBayNext/Runtime/SpecialItems/SeaPlatform/IslandBuildingEditor.PlatformAir.cs) | 60 | IslandBuildingEditor | SelectedAir, CancelPlatformAir, EditPlatformAir, DrawPlatformAir | ArrivalIslandWorld, ArrivalThought, BezierStairDefinition, BoardwalkPathEditor |
| [PlatformAir.cs](../../CoralBayNext/Runtime/SpecialItems/SeaPlatform/PlatformAir.cs) | 69 | PlatformAir | ApplyItem, Apply, SetHeight, DrawBounds, Line, Floor | IslandBuildingEditor.ItemShapes, IslandBuildingEditor.PlatformAir, IslandBuildingEditor.Views, ItemCompositionTests |

## Runtime/SpecialItems/SunLounger/WalkIn

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [FixedWalkSeat.cs](../../CoralBayNext/Runtime/SpecialItems/SunLounger/WalkIn/FixedWalkSeat.cs) | 46 | FixedWalkSeat | Approach, RouteToApproach, Awake |  |

## Runtime/SpecialItems

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [SunriseWatchSpot.cs](../../CoralBayNext/Runtime/SpecialItems/SunriseWatchSpot.cs) | 95 | Place, SunriseWatchSpot | IsViewingHour, AttractionForAge, DiscoverableBy, ViewDirection, Plan, HasSpace, Use, StillVisiting, PoseFor, Cancel, ResetInteraction, OnDisable | BezierStairDefinition, BuildingArchitectureTests, BuildingLayoutCommands, CatchFarewell |

## Runtime/SpecialItems/UnderseaRestaurant

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [DiningChair.cs](../../CoralBayNext/Runtime/SpecialItems/UnderseaRestaurant/DiningChair.cs) | 10 | DiningChair |  |  |
| [IslandBuildingEditor.Passage.cs](../../CoralBayNext/Runtime/SpecialItems/UnderseaRestaurant/IslandBuildingEditor.Passage.cs) | 117 | IslandBuildingEditor | SelectedPassage, DrawPassageLandings, PickPassageLanding, IsPassageCurve, InstallPassageCurve, FitPassageWidth, AttachAtLanding | ArrivalIslandWorld, ArrivalThought, BezierStairDefinition, BoardwalkPathEditor |
| [PassageConnections.cs](../../CoralBayNext/Runtime/SpecialItems/UnderseaRestaurant/PassageConnections.cs) | 89 | PassageConnections | Resolve, LandingInlet, PoseChanged, DriveHosts, AlignEntrances | BuildingArchitectureTests, IslandBuildingEditor.CurveEdges |
| [PassageDefinition.cs](../../CoralBayNext/Runtime/SpecialItems/UnderseaRestaurant/PassageDefinition.cs) | 10 | PassageDefinition |  | IslandBuildingEditor.Passage |
| [PassageLandingFrame.cs](../../CoralBayNext/Runtime/SpecialItems/UnderseaRestaurant/PassageLandingFrame.cs) | 35 | PassageLandingFrame | ApplyItem, OnEnable, LateUpdate, Fit, ScaledSocketPoint | PathAnchorResolver |
| [PassageLandings.cs](../../CoralBayNext/Runtime/SpecialItems/UnderseaRestaurant/PassageLandings.cs) | 42 | Landing, PassageLandings | Position, Edges, AttachmentEdges, Landing, WorldPoint, CreateGuide | IslandBuildingEditor.CurveEdges, IslandBuildingEditor.ItemShapes, IslandBuildingEditor.Passage, IslandWalkPlayer.Climb |
| [PassageTransom.cs](../../CoralBayNext/Runtime/SpecialItems/UnderseaRestaurant/PassageTransom.cs) | 34 | PassageTransom | OnEnable, LateUpdate, Fit |  |
| [UnderwaterBuildingDefinition.cs](../../CoralBayNext/Runtime/SpecialItems/UnderseaRestaurant/UnderwaterBuildingDefinition.cs) | 10 | UnderwaterBuildingDefinition |  | IslandBuildingEditor.Passage, PassageConnections |

## Runtime/SpecialItems/VillaFacade

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [CurtainFixtureDefinition.cs](../../CoralBayNext/Runtime/SpecialItems/VillaFacade/CurtainFixtureDefinition.cs) | 15 | CurtainFixtureDefinition |  | BuildingLayoutCommands, CurtainPlacement, ItemCompositionTests |
| [CurtainPlacement.cs](../../CoralBayNext/Runtime/SpecialItems/VillaFacade/CurtainPlacement.cs) | 107 | CurtainPlacement | CurtainPlacement, IsCurtainHost, TryCurtainFit, RestoreCurtainFits, FitCurtain, ApplyCurtainFit, SnapCurtain, ResolveCurtains | BuildingLayoutCommands, IslandBuildingEditor |
| [LinenWindowCurtains.cs](../../CoralBayNext/Runtime/SpecialItems/VillaFacade/LinenWindowCurtains.cs) | 178 | LinenWindowCurtains | ApplyItem, ApplyTravel, ReleaseMovingMesh, ResizeCloth, Quad, Hem, Release, OnDestroy |  |
| [WalkCasementWindow.cs](../../CoralBayNext/Runtime/SpecialItems/VillaFacade/WalkCasementWindow.cs) | 19 | WalkCasementWindow | ApplyTravel | IslandWalkPlayer.Facilities |
| [WalkWindowOpening.cs](../../CoralBayNext/Runtime/SpecialItems/VillaFacade/WalkWindowOpening.cs) | 59 | WalkWindowOpening | OnEnable, OnDisable, AimAtOpening, ResetInteraction, MoveWhileHeld | IslandWalkPlayer.Facilities, LinenWindowCurtains, WalkCasementWindow |

## Runtime/SpecialItems/VillaWindow

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [BezierWindow.cs](../../CoralBayNext/Runtime/SpecialItems/VillaWindow/BezierWindow.cs) | 174 | BezierWindow | Awake, ApplyItem, Apply, LateUpdate, RefreshFrame, Add, CommitGeometry, HorizontalBands, X, OnDestroy | BuildingArchitectureTests, HouseFixtureEditCache, HouseRoomConnectivity, HouseWallPlacement |

## Runtime/SpecialItems/WallLantern

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [RattanPendant.cs](../../CoralBayNext/Runtime/SpecialItems/WallLantern/RattanPendant.cs) | 51 | IslandBuildingEditor, RattanPendant | Preview, Place, LateUpdate, PreviewPendant | ArrivalIslandWorld, ArrivalThought, BezierStairDefinition, BoardwalkPathEditor |

## Runtime/SpecialItems/WaterSlide/Model

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [CoralBayNext.Model.asmref](../../CoralBayNext/Runtime/SpecialItems/WaterSlide/Model/CoralBayNext.Model.asmref) | 3 |  |  |  |
| [SlideNode.cs](../../CoralBayNext/Runtime/SpecialItems/WaterSlide/Model/SlideNode.cs) | 14 | SlideNode | SlideNode, Copy | ArrivalDirector, ArrivalThought, BezierStairHandler, BezierStairPathTool |
| [SlideNodeCodec.cs](../../CoralBayNext/Runtime/SpecialItems/WaterSlide/Model/SlideNodeCodec.cs) | 27 | SlideNodeCodec | Create, Validate, Write, Read |  |

## Runtime/SpecialItems/WaterSlide

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [SlideBuildingHandler.cs](../../CoralBayNext/Runtime/SpecialItems/WaterSlide/SlideBuildingHandler.cs) | 36 | SlideBuildingHandler | Supports, SupportsDefinition, BindTool, ValidateConfiguration, NewPathNode, AddCompanions, CreateView, PreviewGeometry, SyncView | ArrivalThought, BoardwalkSetup, IslandBuildingSetup, WaterSlideSetup |
| [SlidePathOperations.cs](../../CoralBayNext/Runtime/SpecialItems/WaterSlide/SlidePathOperations.cs) | 27 | SlidePathOperations | AddLanding | SlideBuildingHandler |
| [SlideRecordingDefinition.cs](../../CoralBayNext/Runtime/SpecialItems/WaterSlide/SlideRecordingDefinition.cs) | 11 | SlideRecordingDefinition |  | ArrivalDirector, SlideTaskPanel |
| [SlideTaskPanel.cs](../../CoralBayNext/Runtime/SpecialItems/WaterSlide/SlideTaskPanel.cs) | 81 | SlideTaskPanel | BeginRecording, StopRecording, OnDestroy, StartRide, Progress, EndRide, Tick, Show |  |

## Runtime/SpecialItems/WaterSlide/WalkIn

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [IslandWalkPlayer.Slide.cs](../../CoralBayNext/Runtime/SpecialItems/WaterSlide/WalkIn/IslandWalkPlayer.Slide.cs) | 86 | IslandWalkPlayer | OnTriggerEnter, OnTriggerStay, OnTriggerExit, TrackSlideEntrance, TryStartSlide, UpdateSlide, ReleaseSlide, AdvanceSlide | ArrivalDirector, CatchFarewell, GardenCanopy, GoodWaterContacts |
| [WalkSlide.cs](../../CoralBayNext/Runtime/SpecialItems/WaterSlide/WalkIn/WalkSlide.cs) | 178 | Rider, WalkSlide | AvailableTo, Reserve, ReservedFor, UsedBy, Begin, Release, ResetInteraction, OnDisable, ProgressFor, PositionFor, DirectionFor, RotationFor, HipFor, Approach, Plan, Use, CanContinue, Step, Start, SetPath, SyncEntrance, IsEntrance, AtEntrance, SetStairFoot, Point, Tangent | ArrivalDirector, ArrivalThought, IslandWalkPlayer.Slide, LabPlayerInput |

## Runtime/SpecialItems/WaterSlide

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [WaterSlideDefinition.cs](../../CoralBayNext/Runtime/SpecialItems/WaterSlide/WaterSlideDefinition.cs) | 15 | WaterSlideDefinition |  | BezierStairHandler, ConstructionListSetup, IslandBuildingEditor.Passage, SlideBuildingHandler |
| [WaterSlideEditorUI.cs](../../CoralBayNext/Runtime/SpecialItems/WaterSlide/WaterSlideEditorUI.cs) | 4 | WaterSlideEditorUI |  |  |
| [WaterSlidePathEditor.cs](../../CoralBayNext/Runtime/SpecialItems/WaterSlide/WaterSlidePathEditor.cs) | 4 | WaterSlidePathEditor |  | SlideBuildingHandler |
| [WaterSlideView.cs](../../CoralBayNext/Runtime/SpecialItems/WaterSlide/WaterSlideView.cs) | 132 | WaterSlideView | SegmentSamples, Sync, Present, AddLip, Cap, Face, OnDestroy | BoardwalkSetup, LabGame, SlideBuildingHandler, WaterSlideDefinition |

## Runtime/SpecialItems/YachtMarina

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [ArrivalDockDefinition.cs](../../CoralBayNext/Runtime/SpecialItems/YachtMarina/ArrivalDockDefinition.cs) | 31 | ArrivalDockDefinition | IsDock, CheckSite | ArrivalDockTests, ArrivalVoyage, BuildingLayoutCommands, IslandBuildingEditor |

## Runtime/SpecialItems/YachtMarina/Model

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [CoralBayNext.Model.asmref](../../CoralBayNext/Runtime/SpecialItems/YachtMarina/Model/CoralBayNext.Model.asmref) | 3 |  |  |  |
| [YachtNode.cs](../../CoralBayNext/Runtime/SpecialItems/YachtMarina/Model/YachtNode.cs) | 36 | YachtNode, YachtNodeCodec | Copy, Create, Validate, Write, Read | YachtBuildingHandler, YachtDefinition, YachtRouteEditor, YachtView |

## Runtime/SpecialItems/YachtMarina/WalkIn

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [IslandWalkPlayer.Yacht.cs](../../CoralBayNext/Runtime/SpecialItems/YachtMarina/WalkIn/IslandWalkPlayer.Yacht.cs) | 25 | IslandWalkPlayer | CarryWithVessel | ArrivalDirector, CatchFarewell, GardenCanopy, GoodWaterContacts |

## Runtime/SpecialItems/YachtMarina

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [WorldTextDepth.cs](../../CoralBayNext/Runtime/SpecialItems/YachtMarina/WorldTextDepth.cs) | 21 | WorldTextDepth | Apply, OnEnable, RefreshFont, RefreshMaterial, OnDisable, OnDestroy | WorldTextDepth |
| [YachtBuildingHandler.cs](../../CoralBayNext/Runtime/SpecialItems/YachtMarina/YachtBuildingHandler.cs) | 36 | YachtBuildingHandler | Supports, ValidateConfiguration, Create, CreateView, SyncView, CloseEditor, RefreshSelection | YachtSetup |
| [YachtDefinition.cs](../../CoralBayNext/Runtime/SpecialItems/YachtMarina/YachtDefinition.cs) | 11 | YachtDefinition |  | ArrivalDockTests, ArrivalVoyage, YachtBuildingHandler, YachtSetup |
| [YachtEditorUI.cs](../../CoralBayNext/Runtime/SpecialItems/YachtMarina/YachtEditorUI.cs) | 30 | YachtEditorUI | Bind, SetSelected | YachtRouteEditor, YachtSetup, YachtUISetup |
| [YachtMarina.cs](../../CoralBayNext/Runtime/SpecialItems/YachtMarina/YachtMarina.cs) | 10 | YachtMarina |  | ArrivalDockTests, ArrivalVoyage, ItemCompositionTests, YachtBuildingHandler |
| [YachtRouteEditor.cs](../../CoralBayNext/Runtime/SpecialItems/YachtMarina/YachtRouteEditor.cs) | 106 | YachtRouteEditor | Awake, Bind, Begin, End, SelectionChanged, Run, Number, Apply, Insert, Remove, Refresh, Point, Update, OnGUI, DrawWorldLine | YachtBuildingHandler, YachtEditorUI, YachtSetup |
| [YachtView.cs](../../CoralBayNext/Runtime/SpecialItems/YachtMarina/YachtView.cs) | 97 | YachtView | Bind, ContinueApproach, AdvanceApproach, Configure, ResetInteraction, Target, PlaceAtBerth, Update | ArrivalDockTests, ArrivalVoyage, IslandWalkPlayer.Yacht, ItemCompositionTests |

## Runtime/UI

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [ActionTooltip.cs](../../CoralBayNext/Runtime/UI/ActionTooltip.cs) | 97 | ActionTooltip | For, Show, Dismiss, LateUpdate | IconButtonCaption |
| [ArrivalFlow.cs](../../CoralBayNext/Runtime/UI/ArrivalFlow.cs) | 166 | ArrivalFlow, ArrivalPolicy, Island | ShouldSail, WarmVoyage, Awake, SyncOwnership, TravelTo, Report, when, CollectSelected, OnDestroy | ArrivalDockTests, ArrivalEconomyTests, ArrivalIslandCatalog, ArrivalIslandDefinition |
| [ArrivalGuidance.cs](../../CoralBayNext/Runtime/UI/ArrivalGuidance.cs) | 32 | ArrivalGuidance | NewPreset, AllowPhotography | ArrivalDirector, IslandGameSession |
| [ArrivalIslandCatalog.cs](../../CoralBayNext/Runtime/UI/ArrivalIslandCatalog.cs) | 11 | ArrivalIslandCatalog |  | ArrivalEconomyTests, ArrivalFlow, ConstructionListPanel, GlobalEconomyManager |
| [ArrivalIslandDefinition.cs](../../CoralBayNext/Runtime/UI/ArrivalIslandDefinition.cs) | 46 | ArrivalIslandDefinition, NatureDiscoverySite |  | AnemoneFloorBaker, ArrivalDirector, ArrivalEconomyTests, ArrivalFlow |
| [ArrivalIslandWorld.cs](../../CoralBayNext/Runtime/UI/ArrivalIslandWorld.cs) | 92 | ArrivalIslandWorld | SetEnvironmentSettings, ApplyEnvironment, InitializeEnvironmentConsumers, Open, ResetInteractions, Close, ReleaseEnvironment, OnDestroy, SetLoadedNodeCount | ArrivalDockDefinition, ArrivalFlow, ArrivalVoyage, CurvedPool |
| [ArrivalStationery.cs](../../CoralBayNext/Runtime/UI/ArrivalStationery.cs) | 141 | ArrivalStationery | ShowPresetEntry, BindPresets, ClosePresets, OpenPresets, ShowMapTabs, Bind, Letter, Banner, HideBanner, Invite, Hud, Report, PaymentFailed, UpdatePublication, CloseReport | IslandGameSession |
| [ArrivalVoyage.cs](../../CoralBayNext/Runtime/UI/ArrivalVoyage.cs) | 413 | ArrivalVoyage | Warm, WarmWaterFrame, Prepare, ReleaseWarmWater, EnvironmentReady, PlanDock, Board, ClearRun, Report, CaptureMouse, SoftTurn, ReadDeckLook, LateUpdate, Pose, FindAnchorage, ResolveDock, TryDock, ReleaseCamera, HandOver, OnDestroy | ArrivalDockTests, ArrivalFlow, IslandWalkMode |
| [BuildActionIcon.cs](../../CoralBayNext/Runtime/UI/BuildActionIcon.cs) | 101 | Action, BuildActionIcon | SpriteFor, Stamp, Bind | ActionTooltip, ArrivalFlow, ArrivalStationery, BagGridDrag |
| [BuildingPropertiesUI.cs](../../CoralBayNext/Runtime/UI/BuildingPropertiesUI.cs) | 196 | BuildingPropertiesUI | PresentActions, CloseLayer, LateUpdate, Bind, ShowActions, SetDetails, Present | BuildingPropertiesUI.Finishes, InspirationLandmarkTests, IslandBuildingEditor, IslandBuildingSetup |
| [BuildingPropertiesUI.Finishes.cs](../../CoralBayNext/Runtime/UI/BuildingPropertiesUI.Finishes.cs) | 134 | BuildingPropertiesUI | BindFinishPanel, FinishPanelHeight, PresentFinishEntry, GetFinishButton, StyleFinishButton, ChangeFinish | BuildingPropertiesUI, InspirationLandmarkTests, IslandBuildingEditor, IslandBuildingSetup |
| [BuildingRightPanelStack.cs](../../CoralBayNext/Runtime/UI/BuildingRightPanelStack.cs) | 44 | BuildingPanelRow, BuildingRightPanelStack | Register, OnEnable, OnDisable, Arrange | BuildingArchitectureTests, BuildingPropertiesUI, CurvePathEditorUI, HouseEditorUI |
| [ConstructionListPanel.cs](../../CoralBayNext/Runtime/UI/ConstructionListPanel.cs) | 77 | ConstructionListPanel | Start, OnEnable, OnDisable, OnDestroy, Toggle, Close, OnChanged, TogglePause, UpdatePause, Refresh | ConstructionListSetup, IslandGameSession |
| [ConstructionListRow.cs](../../CoralBayNext/Runtime/UI/ConstructionListRow.cs) | 11 | ConstructionListRow |  | ConstructionListPanel, ConstructionListSetup |
| [CoralBayNext.Runtime.asmref](../../CoralBayNext/Runtime/UI/CoralBayNext.Runtime.asmref) | 3 |  |  |  |
| [FieldCommit.cs](../../CoralBayNext/Runtime/UI/FieldCommit.cs) | 21 | FieldCommit | Bind | BuildingPropertiesUI, YachtRouteEditor |
| [FishSchoolVisual.cs](../../CoralBayNext/Runtime/UI/FishSchoolVisual.cs) | 165 | FishSchoolVisual, MovementMode | Variation, Target, RouteKnot, Awake, OnEnable, Update, Draw, OnDisable | IslandNatureManager |
| [GameLabel.cs](../../CoralBayNext/Runtime/UI/GameLabel.cs) | 55 | GameLabel | Awake, Assign | BuildCategorySidebar, ConstructionListSetup, GameTextTests, HouseUpperFloorSetup |
| [GameText.cs](../../CoralBayNext/Runtime/UI/GameText.cs) | 43 | GameText | Reset, Contains, Get, Format | ArrivalChapter, ArrivalDirector, ArrivalDockDefinition, ArrivalIslandDefinition |
| [HierarchyNavigationButton.cs](../../CoralBayNext/Runtime/UI/HierarchyNavigationButton.cs) | 47 | HierarchyNavigationButton | HierarchyNavigationButton, SetSelected | HouseFloorNavigation, IslandBuildingEditor.AreaContext |
| [IconButtonCaption.cs](../../CoralBayNext/Runtime/UI/IconButtonCaption.cs) | 96 | IconButtonCaption | Bind, OnEnable, OnDisable, OnPointerEnter, OnPointerExit, OnSelect, OnDeselect, OnPointerClick, Refresh | ActionTooltip, BuildActionIcon, BuildingPropertiesUI.Finishes, HouseEditorUI.Materials |
| [IIslandDayNightController.cs](../../CoralBayNext/Runtime/UI/IIslandDayNightController.cs) | 29 | IIslandDayNightController, IIslandDayNightEnvironment, IslandClockPause |  | InspirationPanel, IslandController, IslandDayNightManager, IslandEnvironmentManager |
| [IIslandPreviewEnvironment.cs](../../CoralBayNext/Runtime/UI/IIslandPreviewEnvironment.cs) | 9 | IIslandPreviewEnvironment |  | GoodWaterDayNight |
| [InspirationBookView.cs](../../CoralBayNext/Runtime/UI/InspirationBookView.cs) | 130 | InspirationBookView | Bind, Open, Select, OnDisable, ReleasePreview | ArrivalStationery, ArrivalThought, IslandGameSession |
| [InspirationDefinition.cs](../../CoralBayNext/Runtime/UI/InspirationDefinition.cs) | 21 | Detection, InspirationDefinition |  | ArrivalDirector, ArrivalEconomyTests, ArrivalGuidance, ArrivalIslandDefinition |
| [InspirationItemCommit.cs](../../CoralBayNext/Runtime/UI/InspirationItemCommit.cs) | 14 | InspirationItemCommit | Confirm |  |
| [InspirationPanel.cs](../../CoralBayNext/Runtime/UI/InspirationPanel.cs) | 250 | InspirationPanel | BindSave, LoadPhotograph, Start, ReleaseClock, OnDisable, OnDestroy, ClearIsland, IsCompleted, ReleasePhotograph, BeginTask, SetCameraDrawn, CancelAssignment, UseShutter, PerformCaptureAction, Complete, Update, ToggleRecording, CapturePhotograph, CaptureRecordingFirstFrame, TrackWalker, EndWalkCapture, Unbind, Capture, CaptureReview, Retake, ConfirmPhoto, CloseReview, ClearChecker, ClearRecorder, ReleaseHands, Cancel, LateUpdate | HeldInspirationCamera, IslandGameSession, IslandInspirationStateManager, ManagerScopesSetup |
| [InspirationTile.cs](../../CoralBayNext/Runtime/UI/InspirationTile.cs) | 18 | InspirationTile | Show, Tint | InspirationBookView |
| [IslandBuildingStateManager.cs](../../CoralBayNext/Runtime/UI/IslandBuildingStateManager.cs) | 18 | IslandBuildingStateManager | ReadAsync, LoadAsync, Clear | IslandBuildingEditor, IslandScopeManager, ManagerScopesSetup |
| [IslandChartGraphic.cs](../../CoralBayNext/Runtime/UI/IslandChartGraphic.cs) | 39 | IslandChartGraphic | Center, Bind, Refresh | IslandChartView |
| [IslandChartView.cs](../../CoralBayNext/Runtime/UI/IslandChartView.cs) | 271 | Access, IslandChartView | Bind, Open, SetBusy, ShowError, Hide, OnEnable, OnDisable, OnDestroy, LateUpdate, UpdateCamera, PositionLabels, Select, Refresh, OpenPreview, ClosePreview, AccessFor, CanTravel, TryChartPoint, MoveFocus, OnMap, OnPointerDown, OnDrag, OnScroll, OnPointerClick | ArrivalStationery, IslandChartGraphic, IslandGameSession |
| [IslandClockView.cs](../../CoralBayNext/Runtime/UI/IslandClockView.cs) | 53 | IslandClockView | Awake, OnEnable, OnDisable, UpdateVisibility, LateUpdate, Seek | IslandBuildingSetup |
| [IslandController.cs](../../CoralBayNext/Runtime/UI/IslandController.cs) | 42 | IslandController | Awake, OnDestroy, OpenAsync, Close | ArrivalFlow, ArrivalVoyage, BoardwalkBuildingHandler, BoardwalkPathEditor |
| [IslandDayNightManager.cs](../../CoralBayNext/Runtime/UI/IslandDayNightManager.cs) | 1176 | IslandDayNightManager, LightState, WaterTarget | CloudClock, SetPaused, SunGradient, AmbientGradient, SmoothRange, CaptureLight, RestoreLight, Open, Update, SetHour, CalculateSunDirection, CalculateMoonDirection, ElevationOf, Apply, ApplySunLight, ApplyMoonLight, ApplyAmbient, ApplyWaterLighting, FindWater, WaterTintAtElevation, ApplyWaterTint, ApplySky, Clear, OnEnable, BeginCloudPreview, EndCloudPreview, OnDisable | IslandEnvironmentManager |
| [IslandEnvironmentManager.cs](../../CoralBayNext/Runtime/UI/IslandEnvironmentManager.cs) | 30 | IslandEnvironmentManager | ActivateLighting, DeactivateLighting, GetFishSchools, IsEnabledInEnvironment, FindFishSchool, FishSchoolsAt, FishSchoolsAlong | EnvironmentHierarchySetup, GoodWaterDayNight, IslandController, IslandNatureManager |
| [IslandEnvironmentSettings.cs](../../CoralBayNext/Runtime/UI/IslandEnvironmentSettings.cs) | 54 | IIslandEnvironmentConsumer, IslandEnvironmentSettings | Validated, FileName, Load, Save | ArrivalIslandDefinition, ArrivalIslandWorld, GoodWaterSurface, WalkWater |
| [IslandGameSession.cs](../../CoralBayNext/Runtime/UI/IslandGameSession.cs) | 422 | IslandGameSession | CurrentPage, PublicationReceipt, Published, PublishedAtHome, Pages, Start, ShowTitle, ResumeIsland, ChooseMapFromTitle, AcceptLetter, IslandUnlocked, ToggleConstruction, OpenAtlas, SwitchToLocalMap, CloseAtlas, Travel, Leaving, Departing, HideForVoyage, Entered, Update, HandleBrowsePathClick, LateUpdate, HandleShortcuts, CollectIncome, SectionChanged, RefreshHud, OpenPresets, ClosePresets, ToggleBook, OpenBook, CloseBook, OpenBuild, EnterWalk, OpenMap, CanPhotograph, StartPhoto, Pay, TryPay, Submitted, CloseReport, AnnounceExpansion, Notify, OnDestroy | ArrivalDirector, ArrivalGuidance, ArrivalThought |
| [IslandInspirationStateManager.cs](../../CoralBayNext/Runtime/UI/IslandInspirationStateManager.cs) | 11 | IslandInspirationStateManager | Load, Clear | IslandScopeManager, ManagerScopesSetup |
| [IslandMapInput.cs](../../CoralBayNext/Runtime/UI/IslandMapInput.cs) | 11 | IslandMapInput | OnDrag, OnScroll | IslandNatureSetup |
| [IslandMapPanel.cs](../../CoralBayNext/Runtime/UI/IslandMapPanel.cs) | 268 | IslandMapPanel | Start, OnDestroy, OnDisable, BindPlayer, ToggleFromPlayer, EnsureMap, CreateArtwork, ResetView, UpdateMapCrop, Open, Close, OnIslandClosed, OnNatureChanged, Rebuild, Update, LateUpdate, PositionMarkers, Place, SizeRange, Pan, Zoom | EnvironmentHierarchySetup, IslandGameSession, IslandMapInput, IslandNatureSetup |
| [IslandNatureManager.cs](../../CoralBayNext/Runtime/UI/IslandNatureManager.cs) | 87 | IslandNatureManager, Progress | Read, SavePath, Load, Clear, IsDiscovered, WorldPosition, Update, Save | IslandMapPanel, IslandNatureSetup, IslandScopeManager, SlideTaskPanel |
| [IslandNatureProfile.cs](../../CoralBayNext/Runtime/UI/IslandNatureProfile.cs) | 10 | IslandNatureProfile | GetSites | IslandNatureManager, NatureProfileSetup |
| [IslandPaper.cs](../../CoralBayNext/Runtime/UI/IslandPaper.cs) | 17 | IslandPaper |  | IslandHierarchyRow, IslandWalkMode |
| [IslandScopeManager.cs](../../CoralBayNext/Runtime/UI/IslandScopeManager.cs) | 78 | IslandScopeManager | OnLayoutRestored, OnSectionChanged, OpenAsync, Clear | ArrivalFlow, IslandController, LabGame, ManagerScopesSetup |
| [IslandTooltip.cs](../../CoralBayNext/Runtime/UI/IslandTooltip.cs) | 13 | IslandTooltip | OnPointerEnter, OnPointerExit, OnPointerClick, OnDisable |  |
| [IslandUIFont.cs](../../CoralBayNext/Runtime/UI/IslandUIFont.cs) | 11 | IslandUIFont |  | ArrivalFlow, ArrivalVoyage, IslandWalkPlayer.Facilities, ResidentCatchGame |
| [IslandUINavigation.cs](../../CoralBayNext/Runtime/UI/IslandUINavigation.cs) | 30 | IslandUINavigation, Section, SectionView | Configure, Register, OnEnable, RootFor, Show | BezierStairView, BuildingGeometryPipeline, CoreFinishRegions, CoreOccupancyQuery |
| [ItemFinishView.cs](../../CoralBayNext/Runtime/UI/ItemFinishView.cs) | 98 | ItemFinishView, Target | Bind, EnsureTargets, Source, Swatch, ApplyItem | BuildingPropertiesUI.Finishes, CurvedPool, FishSchoolVisual, GoodWaterFootprintAtlas |
| [MapRangeCircle.cs](../../CoralBayNext/Runtime/UI/MapRangeCircle.cs) | 5 | MapRangeCircle |  | EnvironmentHierarchySetup, IslandMapPanel, IslandNatureSetup |
| [NatureDiscoveryPoint.cs](../../CoralBayNext/Runtime/UI/NatureDiscoveryPoint.cs) | 38 | NatureDiscoveryPoint | Contains, IntersectsSegment, ClosestPoint, OnDrawGizmos, OnDrawGizmosSelected | IslandEnvironmentManager, IslandMapPanel, IslandNatureManager, IslandNatureProfile |
| [PathPointPanel.cs](../../CoralBayNext/Runtime/UI/PathPointPanel.cs) | 71 | PathPointPanel | Bind, Layout | YachtEditorUI |
| [PhotoOccluder.cs](../../CoralBayNext/Runtime/UI/PhotoOccluder.cs) | 6 | PhotoOccluder |  | PhotoSight |
| [PhotoSight.cs](../../CoralBayNext/Runtime/UI/PhotoSight.cs) | 19 | PhotoSight | Participates, IsOpaque, Blocks | PhotoSubjectChecker, PostcardConditions, SunrisePhotoChecker |
| [PhotoSubject.cs](../../CoralBayNext/Runtime/UI/PhotoSubject.cs) | 9 | Kind, PhotoSubject |  | AdjustableRidgeRoofSolver, BalconySolver, BezierPath, BoardwalkBuildingHandler |
| [PhotoSubjectChecker.cs](../../CoralBayNext/Runtime/UI/PhotoSubjectChecker.cs) | 52 | PhotoSubjectChecker | Evaluate, Matches |  |
| [PhotoTaskChecker.cs](../../CoralBayNext/Runtime/UI/PhotoTaskChecker.cs) | 10 | PhotoTaskChecker |  | HeldInspirationCamera, InspirationDefinition, InspirationPanel, PhotoSubjectChecker |
| [PostcardConditions.cs](../../CoralBayNext/Runtime/UI/PostcardConditions.cs) | 297 | PostcardConditions | Inspect, static, Live, OnExposedBeach, LandHeight, Shore, ShorePaths, Walkable, Deck, TouchesEntrance, PathInFrame, InFrame, Visible, ClearSight, SunInFrame, InsideRoom, SeaThroughWindow | ArrivalThought, PostcardPhotoChecker, SunrisePhotoChecker |
| [PostcardPhotoChecker.cs](../../CoralBayNext/Runtime/UI/PostcardPhotoChecker.cs) | 33 | PostcardPhotoChecker, PostcardResult, PostcardSubject | Evaluate, PostcardResult | ArrivalEconomyTests, PostcardConditions |
| [PresetBookView.cs](../../CoralBayNext/Runtime/UI/PresetBookView.cs) | 51 | PresetBookView | Open | ArrivalStationery |
| [RecordingTask.cs](../../CoralBayNext/Runtime/UI/RecordingTask.cs) | 18 | RecordingTask |  | InspirationDefinition, InspirationPanel, SlideTaskPanel |
| [ReusableRows.cs](../../CoralBayNext/Runtime/UI/ReusableRows.cs) | 27 | ReusableRows | Begin, Next, Finish | ConstructionListPanel, HouseEditorUI |
| [SunrisePhotoChecker.cs](../../CoralBayNext/Runtime/UI/SunrisePhotoChecker.cs) | 139 | SunrisePhotoChecker | CollectSubjects, Add, InShot, Blocked, BeachInShot, Evaluate, EvaluateView |  |
| [VoyageShade.cs](../../CoralBayNext/Runtime/UI/VoyageShade.cs) | 24 | VoyageShade | OnPopulateMesh |  |
| [WalkSpawnDrag.cs](../../CoralBayNext/Runtime/UI/WalkSpawnDrag.cs) | 49 | WalkSpawnDrag | OnBeginDrag, OnDrag, OnEndDrag, OnDisable | IslandGameSession |

## Settings/Input

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [InputSystem_Actions.inputactions](../../CoralBayNext/Settings/Input/InputSystem_Actions.inputactions) | 1057 |  |  |  |

## Shaders

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [ClearWindowGlass.shader](../../CoralBayNext/Shaders/ClearWindowGlass.shader) | 129 | Varyings | Vert, Resort/Clear Window Glass | CoconutPalm, ConicalPalmThatch, CurtainLinen, GardenCanopy |
| [CoconutPalm.shader](../../CoralBayNext/Shaders/CoconutPalm.shader) | 171 | Attributes, Varyings | PalmVertex, Depth, ShadowDepth, CoralBayNext/Coconut Palm, PalmForward, ShadowCaster, DepthOnly, DepthNormals | ClearWindowGlass, ConicalPalmThatch, CurtainLinen, GardenCanopy |
| [ConicalPalmThatch.shader](../../CoralBayNext/Shaders/ConicalPalmThatch.shader) | 87 | Varyings | Vert, Hash, Resort/Conical Palm Thatch | ClearWindowGlass, CoconutPalm, CurtainLinen, GardenCanopy |
| [CurtainLinen.shader](../../CoralBayNext/Shaders/CurtainLinen.shader) | 81 | Varyings | Vert, Coral Bay/Matte Curtain Linen, Linen | ClearWindowGlass, CoconutPalm, ConicalPalmThatch, GardenCanopy |
| [GardenCanopy.shader](../../CoralBayNext/Shaders/GardenCanopy.shader) | 258 | Attributes, Varyings | BrushFoliage, Vert, Sprig, Shadow, Depth, CoralBayNext/Garden Canopy, GardenForward, ShadowCaster, DepthOnly, DepthNormals | ClearWindowGlass, CoconutPalm, ConicalPalmThatch, CurtainLinen |
| [HouseFinish.shader](../../CoralBayNext/Shaders/HouseFinish.shader) | 275 | Varyings | Vert, Hash, Band, WoodEnd, Timber, Coral Bay/House Finish | ClearWindowGlass, CoconutPalm, ConicalPalmThatch, CurtainLinen |
| [IslandCumulus.cginc](../../CoralBayNext/Shaders/IslandCumulus.cginc) | 186 |  | CloudDeckDistance, CloudUVW, SampleCloudShape, LayeredCloudSky, BillowNoise, AccentWeight, CloudAccent, CloudDensity, SunwardDepth, RenderIslandClouds |  |
| [IslandExposure.shader](../../CoralBayNext/Shaders/IslandExposure.shader) | 81 |  | Shelter, Luma, Hidden/CoralBay/IslandExposure |  |
| [IslandSiding.shader](../../CoralBayNext/Shaders/IslandSiding.shader) | 229 | Varyings | Vert, Seed, Edge, Cut, Piece, Coral Bay/Island Siding | ClearWindowGlass, CoconutPalm, ConicalPalmThatch, CurtainLinen |
| [IslandWind.hlsl](../../CoralBayNext/Shaders/IslandWind.hlsl) | 11 |  | CoralWind |  |
| [LaminatedFloorGlass.shader](../../CoralBayNext/Shaders/LaminatedFloorGlass.shader) | 61 | Varyings | Vert, Coral Bay/Laminated Floor Glass, FloorGlass | ClearWindowGlass, CoconutPalm, ConicalPalmThatch, CurtainLinen |
| [MeadowColor.hlsl](../../CoralBayNext/Shaders/MeadowColor.hlsl) | 17 |  | MeadowPerlin, MeadowExclusionAt |  |
| [MetricTimber.shader](../../CoralBayNext/Shaders/MetricTimber.shader) | 184 | Varyings | Vert, TimberHash, TimberGrain, LitTimber, Resort/Stylized Timber | ClearWindowGlass, CoconutPalm, ConicalPalmThatch, CurtainLinen |
| [ProceduralTropicalSky.cginc](../../CoralBayNext/Shaders/ProceduralTropicalSky.cginc) | 851 | appdata, v2f | vert, ColorSaturation, EvaluateDaySky, EvaluateNightSky, EvaluateSunsetBands, EvaluateDaylightCoverage, EvaluateTwilightWeight, EvaluateSunDiscColor, GetMoonDirection, RenderMoon, TropicalSky | ProceduralTropicalSky |
| [ProceduralTropicalSky.shader](../../CoralBayNext/Shaders/ProceduralTropicalSky.shader) | 90 |  | _CloudsEnabled, _CloudSheets, frag, Coral Bay Next/Procedural Tropical Sky |  |
| [ReefCoral.shader](../../CoralBayNext/Shaders/ReefCoral.shader) | 163 | CoralVertex, ReefDepthPosition, Varyings | _UseReefDensityMap, ColonySeed, SwayPosition, Vert, DepthNormal, VertDepth, CoralBayNext/Reef Coral | ClearWindowGlass, CoconutPalm, ConicalPalmThatch, CurtainLinen |
| [ReefDensity.hlsl](../../CoralBayNext/Shaders/ReefDensity.hlsl) | 31 |  | ReefDensityLimit, ReefDensity |  |
| [ReefDepthNormals.hlsl](../../CoralBayNext/Shaders/ReefDepthNormals.hlsl) | 28 | ReefNormalVaryings | ReefNormalVertex | ReefCoral, ReefFishParticle, ReefFormation, SnorkelWildlife |
| [ReefFishParticle.shader](../../CoralBayNext/Shaders/ReefFishParticle.shader) | 101 | Input, Output | FishWorld, Vert, DepthNormal, Frag, CoralBayNext/Reef fish particles | BuildingGeometryPipeline, Clipper.Engine, ConstructionPlanning, HeldClock |
| [ReefFormation.shader](../../CoralBayNext/Shaders/ReefFormation.shader) | 174 | Attributes, ReefDepthPosition, Varyings | ReefPosition, Vert, Hash, Grain, DepthNormal, Depth, CoralBayNext/Living reef formation | ClearWindowGlass, CoconutPalm, ConicalPalmThatch, CurtainLinen |
| [ReefMeadowLighting.hlsl](../../CoralBayNext/Shaders/ReefMeadowLighting.hlsl) | 37 |  | ReefDaylight, ShadeMeadow |  |
| [RoomLight.hlsl](../../CoralBayNext/Shaders/RoomLight.hlsl) | 27 |  | RoomIndirect |  |
| [RoomLit.shader](../../CoralBayNext/Shaders/RoomLit.shader) | 54 |  | _BaseMap, RoomPBR, Resort/Room Lit, ForwardLit |  |
| [SnorkelWildlife.shader](../../CoralBayNext/Shaders/SnorkelWildlife.shader) | 126 | Attributes, Varyings | vert, WildlifeDepth, CoralBayNext/Snorkel wildlife | ClearWindowGlass, CoconutPalm, ConicalPalmThatch, CurtainLinen |
| [ThatchRoof.shader](../../CoralBayNext/Shaders/ThatchRoof.shader) | 350 | Attributes, Varyings | vert, MakeVertex, grass, CoralBayNext/ThatchRoof, ForwardLit, DepthOnly, DepthNormals, ShadowCaster | ClearWindowGlass, CoconutPalm, ConicalPalmThatch, CurtainLinen |
| [VillaCeiling.shader](../../CoralBayNext/Shaders/VillaCeiling.shader) | 145 | Varyings | Vert, hash12, Coral Bay/Villa Ceiling | ClearWindowGlass, CoconutPalm, ConicalPalmThatch, CurtainLinen |
| [WaterLightShafts.hlsl](../../CoralBayNext/Shaders/WaterLightShafts.hlsl) | 43 |  | WaterAmbientStrength, WaterLightShafts |  |
| [WeatheredRoofShingles.shader](../../CoralBayNext/Shaders/WeatheredRoofShingles.shader) | 94 | Varyings | Vert, Hash, Resort/Weathered Roof Shingles | ClearWindowGlass, CoconutPalm, ConicalPalmThatch, CurtainLinen |
| [WorldTextDepth.shader](../../CoralBayNext/Shaders/WorldTextDepth.shader) | 26 | A, V | vert, frag, Seaside/WorldTextDepth | ArrivalEconomyTests, ArrivalStationery, BeachBallPlay, BezierPathSlice |

## Tests/WalkInLab/Editor

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [CoralBayNext.WalkInLab.Editor.asmdef](../../CoralBayNext/Tests/WalkInLab/Editor/CoralBayNext.WalkInLab.Editor.asmdef) | 13 |  |  |  |
| [LabGame.cs](../../CoralBayNext/Tests/WalkInLab/Editor/LabGame.cs) | 127 | Clock, LabGame | Method, Property, Field, Activity, Suggest, Reservation, Crossing, Occupant, BallHolder, LastThrower, CaughtFrom, InFlight, Aim, AimingAt, ConfirmFacility, Primary, LookAt, HasPartner, WaitForInvitation, ResumeDecisions, SetHour, SetPaused, ActivateLighting, DeactivateLighting, Start | IslandDayNightManager, LabPlayerInput, ReefFishParticles, WalkInLab |
| [LabPlayerInput.cs](../../CoralBayNext/Tests/WalkInLab/Editor/LabPlayerInput.cs) | 62 | LabPlayerInput | LabPlayerInput, Tick | WalkInLab |
| [TrayObservation.cs](../../CoralBayNext/Tests/WalkInLab/Editor/TrayObservation.cs) | 49 | TrayObservation | TrayObservation, Sample | WalkInLab |
| [WalkInLab.cs](../../CoralBayNext/Tests/WalkInLab/Editor/WalkInLab.cs) | 391 | LabAge, LabCase, LabOptions, LabReport, WalkInLab | WalkInLab, Run, Status, Station, SetHour, Stop, NeedsPartner, IsNpc, Transition, Setup, Tick, CheckFacility, CheckBall, Event, OnLog, Save, Finish | CoralBayNext.WalkInLab.Editor, Run-WalkInLab, WalkInLabWindow |
| [WalkInLabWindow.cs](../../CoralBayNext/Tests/WalkInLab/Editor/WalkInLabWindow.cs) | 60 | WalkInLabWindow | Open, OnInspectorUpdate, OnGUI |  |

## Tests/WalkInLab/Tools

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [Run-WalkInLab.ps1](../../CoralBayNext/Tests/WalkInLab/Tools/Run-WalkInLab.ps1) | 73 |  | param |  |

## ThirdParty/Clipper2

| 文件 | 行 | 类型 | 操作与入口 | 关联例 |
|---|---:|---|---|---|
| [Clipper.Core.cs](../../CoralBayNext/ThirdParty/Clipper2/Clipper.Core.cs) | 889 | ClipType, FillRule, InternalClipper, Path64, PathD, PathType, Paths64, PathsD, Point64, PointD, Rect64, RectD, UInt128Struct | Point64, ToString, Equals, GetHashCode, PointD, Negate, Rect64, IsEmpty, IsValid, MidPoint, Contains, Intersects, AsPath, RectD, Path64, Paths64, PathD, PathsD, CrossProduct, CrossProductSign, SetZ, CheckPrecision, IsAlmostZero, ProductsAreEqual, IsCollinear, DotProduct, CheckCastInt64, GetLineIntersectPt, SegsIntersect, GetBounds, GetClosestPtOnSegment, PointInPolygon, Path2ContainsPath1 | BalconySolver, BezierWindow, BuildingCoreSolvers, BuildingGeometryData |
| [Clipper.cs](../../CoralBayNext/ThirdParty/Clipper2/Clipper.cs) | 1267 | Clipper | Intersect, Union, Difference, Xor, BooleanOp, InflatePaths, RectClip, RectClipLines, MinkowskiSum, MinkowskiDiff, Area, IsPositive, Path64ToString, Paths64ToString, PathDToString, PathsDToString, OffsetPath, ScalePoint64, ScalePointD, ScaleRect, ScalePath, ScalePaths, ScalePath64, ScalePaths64, ScalePathD, ScalePathsD, Path64, Paths64, PathsD, PathD, TranslatePath, TranslatePaths, ReversePath, ReversePaths, GetBounds, MakePath, MakePathZ, Sqr, DistanceSqr, MidPoint, InflateRect, PointsNearEqual, StripNearDuplicates, StripDuplicates, AddPolyNodeToPaths, PolyTreeToPaths64, AddPolyNodeToPathsD, PolyTreeToPathsD, PerpendicDistFromLineSqrd, RDP, RamerDouglasPeucker, GetNext, GetPrior, SimplifyPath, SimplifyPaths, TrimCollinear, PointInPolygon, Ellipse, ShowPolyPathStructure, ShowPolyTreeStructure, Triangulate | BalconySolver, BezierWindow, BuildingArchitectureTests, BuildingCoreSolvers |
| [Clipper.Engine.cs](../../CoralBayNext/ThirdParty/Clipper2/Clipper.Engine.cs) | 3657 | Active, Clipper64, ClipperBase, ClipperD, ClipperEngine, ClipperLibException, HorzJoin, HorzPosition, HorzSegment, IntersectListSort, IntersectNode, JoinWith, LocMinSorter, LocalMinima, NodeEnumerator, OutPt, OutRec, PointInPolygonResult, PolyPath64, PolyPathBase, PolyPathD, PolyTree64, PolyTreeD, ReuseableDataContainer64, Vertex, VertexFlags, public | Vertex, LocalMinima, Equals, GetHashCode, IntersectNode, Compare, OutPt, HorzSegment, HorzJoin, AddLocMin, EnsureCapacity, AddPathsToVertexList, ReuseableDataContainer64, Clear, AddPaths, ClipperBase, XYCoordsEqual, SetZ, IsOdd, IsHotEdge, IsOpen, IsOpenEnd, GetPrevHotEdge, IsFront, GetDx, TopX, IsHorizontal, IsHeadingRightHorz, IsHeadingLeftHorz, SwapActives, GetPolyType, IsSamePolyType, SetDx, NextVertex, PrevPrevVertex, IsMaxima, GetMaximaPair, GetCurrYMaximaVertex_Open, GetCurrYMaximaVertex, SetSides, SwapOutrecs, SetOwner, Area, AreaTriangle, GetRealOutRec, IsValidOwner, UncoupleOutRec, OutrecIsAscending, SwapFrontBackSides, EdgesAdjacentInAEL, ClearSolutionOnly, Reset, InsertScanline, PopScanline, HasLocMinAtY, PopLocalMinima, AddSubject, AddOpenSubject, AddClip, AddPath, AddReuseableData, IsContributingClosed, IsContributingOpen, SetWindCountForClosedPathEdge, SetWindCountForOpenPathEdge, IsValidAelOrder, InsertLeftEdge, InsertRightEdge, InsertLocalMinimaIntoAEL, PushHorz, PopHorz, AddLocalMinPoly, AddLocalMaxPoly, JoinOutrecPaths, AddOutPt, NewOutRec, StartOpenPath, UpdateEdgeIntoAEL, FindEdgeWithMatchingLocMin, IntersectEdges, DeleteFromAEL, PoolDeletedActive, NewActive, AdjustCurrXAndCopyToSEL, ExecuteInternal, DoIntersections, DisposeIntersectNodes, AddNewIntersectNode, ExtractFromSEL, Insert1Before2InSEL, BuildIntersectList, ProcessIntersectList, SwapPositionsInAEL, ResetHorzDirection, TrimHorz, AddToHorzSegList, GetLastOp, DoTopOfScanbeam, DoMaxima, IsJoined, Split, CheckJoinLeft, CheckJoinRight, FixOutRecPts, SetHorzSegHeadingForward, UpdateHorzSegment, DuplicateOp, HorzSegSort, ConvertHorzSegsToJoins, GetCleanPath, PointInOpPolygon, Path1InsidePath2, MoveSplits, ProcessHorzJoins, PtsReallyClose, IsVerySmallTriangle, IsValidClosedPath, DisposeOutPt, CleanCollinear, DoSplitOp, FixSelfIntersects, BuildPath, BuildPaths, CheckBounds, CheckSplitOwner, RecursiveCheckOwners, BuildTree, GetBounds, Execute, CheckZCallback, ClipperD, ZCB, GetEnumerator, NodeEnumerator, MoveNext, PolyPathBase, GetLevel, GetIsHole, ToStringInternal, ToString, PolyPath64, AddChild, Child, PolyPathD, ClipperLibException | ActionTooltip, AnchorReferenceValidation, AnemoneFloorBaker, AreaCeiling |
| [Clipper.Minkowski.cs](../../CoralBayNext/ThirdParty/Clipper2/Clipper.Minkowski.cs) | 94 | Minkowski | MinkowskiInternal, Sum, Diff | Clipper |
| [Clipper.Offset.cs](../../CoralBayNext/ThirdParty/Clipper2/Clipper.Offset.cs) | 755 | ClipperOffset, EndType, Group, JoinType | Group, ZCB, ClipperOffset, Clear, AddPath, AddPaths, CalcSolutionCapacity, CheckPathsReversed, ExecuteInternal, Execute, GetUnitNormal, GetLowestPathInfo, TranslatePoint, ReflectPoint, AlmostZero, Hypotenuse, NormalizeVector, GetAvgUnitVector, GetPerpendic, GetPerpendicD, DoBevel, DoSquare, DoMiter, DoRound, BuildNormals, OffsetPoint, OffsetPolygon, OffsetOpenJoined, OffsetOpenPath, DoGroupOffset | BezierWindow, BuildingCoreSolvers, BuildingSession, CeilingTimber |
| [Clipper.RectClip.cs](../../CoralBayNext/ThirdParty/Clipper2/Clipper.RectClip.cs) | 1072 | Location, OutPt2, RectClip64, RectClipLines64, public | OutPt2, RectClip64, Add, Path1ContainsPath2, IsClockwise, AreOpposites, HeadingClockwise, GetAdjacentLocation, UnlinkOp, UnlinkOpBack, GetEdgesForPt, IsHeadingClockwise, HasHorzOverlap, HasVertOverlap, AddToEdge, UncoupleEdge, SetNewOwner, AddCorner, GetLocation, IsHorizontal, GetSegmentIntersection, GetIntersection, GetNextLocation, StartLocsAreClockwise, ExecuteInternal, Execute, CheckEdges, TidyEdgePair, GetPath, RectClipLines64 | ActionTooltip, AnchorReferenceValidation, AnemoneFloorBaker, AreaCeiling |
| [Clipper.Triangulation.cs](../../CoralBayNext/ThirdParty/Clipper2/Clipper.Triangulation.cs) | 1171 | Delaunay, Edge, EdgeContainsResult, EdgeKind, IntersectKind, Triangle, TriangulateResult, Vertex2, declaration | Vertex2, Triangle, Delaunay, AddPath, AddPaths, CleanUp, FixupEdgeIntersects, MergeDupOrCollinearVertices, SplitEdge, RemoveIntersection, CreateEdge, CreateTriangle, ForceLegal, CreateInnerLocMinLooseEdge, HorizontalBetween, DoTriangulateLeft, DoTriangulateRight, AddEdgeToActives, RemoveEdgeFromActives, Execute, IsLooseEdge, IsLeftEdge, IsRightEdge, IsHorizontal, LeftTurning, RightTurning, EdgeCompleted, EdgeContains, GetAngle, GetLocMinAngle, RemoveEdgeFromVertex, FindLocMinIdx, Prev, Next, FindLinkingEdge, PathFromTriangle, InCircleTest, ShortestDistFromSegment, SegsIntersect, DistSqr, Sqr, DistanceSqr | BalconyEdgeProvider, BezierPath, BezierStairView, BezierWindow |
| [Clipper2.asmdef](../../CoralBayNext/ThirdParty/Clipper2/Clipper2.asmdef) | 1 |  |  |  |
| [HashCode.cs](../../CoralBayNext/ThirdParty/Clipper2/HashCode.cs) | 131 | HashCode, and | GenerateGlobalSeed, Combine, QueueRound, MixEmptyState, MixFinal, RotateLeft, GetHashCode, Equals | AnemoneContact, AnemoneFloorBaker, ArrivalDirector, ArrivalFlow |
| [PooledList.cs](../../CoralBayNext/ThirdParty/Clipper2/PooledList.cs) | 317 | HorzJoinPoolList, ListEnumerator, OutPtPoolList, OutRecPoolList, PooledList, VertexPoolList | Add, Clear, PooledList, RoundUpToPowerOf2, EnsureCapacity, TryGrow, GetEnumerator, ListEnumerator, Dispose, MoveNext, MoveNextRare, Reset | Clipper.Engine |
