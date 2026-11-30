# CoralBayNext 开发导航

从游戏里看见的东西出发，先定位定义或场景实例，再沿 Inspector 引用找到模型、交互和 UI。本文的路径以 `Assets/CoralBayNext/` 为起点。下表里的物品名称可以直接打开定义文件。

## 找到一个已经存在的物品

| 手头的线索 | 在 Unity 里怎么找 |
| --- | --- |
| 知道中文名或物品 ID | 打开[建筑物品总目录](../Data/BuildingItemCatalog.asset)或[房屋体块目录](../Data/HouseBlockCatalog.asset)。在 Project 里也可按 ID 查找，例如 `boardwalk-open`。同名物品靠 ID 区分，例如两款“椰子树”。 |
| 已选中场景里的一个模型 | 在 Play Mode 的 Hierarchy 沿父级找 [NodeView](../Runtime/BuildingContent/NodeView.cs)。代码中的 `Id` 对应本次摆放的节点，`AssetId` 对应目录里的款式，`Definition` 给出定义对象。普通物品从定义的 `prefab` 打开原模型，特殊物品查看具体 Definition 的模型或组合字段。 |
| 想找一座岛上已经摆好的建筑 | 打开[岛屿目录](../Data/ArrivalIslands/IslandCatalog.asset)，找到岛屿定义。Inspector 中 `environmentPrefab` 通向地形与环境，`layoutSave` 通向初始建筑布局，`inspirations` 通向这座岛的灵感列表。已有玩家存档由布局仓库优先读取。 |
| 点了某个建造按钮，想找它调用的代码 | 先在 [UI prefab](../Prefabs/UI/) 确认控件及其组件，再查对应组件的 `Bind` 或按钮的 `onClick.AddListener`。公共工具栏从 [IslandBuildingEditor.Tools](../Runtime/IslandConstruction/IslandBuildingEditor.Tools.cs) 查，单件物品的选中面板从定义的 `editorUIPrefab` 查。 |

### 当前可查的物品定义

| 类别 | 定义 |
| --- | --- |
| 家具与绿化 | [双人床](../Runtime/SpecialItems/Bed/bed.asset)、[蓝色双人床](../Runtime/SpecialItems/BedBlue/bed-blue.asset)、[海岛木桌](../Runtime/SpecialItems/SlattedWoodTable/slatted-wood-table.asset)、[室内绿植](../Runtime/SpecialItems/IndoorPlant/indoor-plant.asset)、[遮阳伞](../Runtime/SpecialItems/SunUmbrella/sun-umbrella.asset)、[暖光壁灯](../Runtime/SpecialItems/WallLantern/wall-lantern.asset)、[椰子树](../Runtime/SpecialItems/PalmTree/palm-tree.asset)、[椰子树（另一款）](../Runtime/SpecialItems/CrescentPalm/crescent-palm.asset) |
| 房屋预设 | [栈桥小屋](../Runtime/SpecialItems/StarterCottage/starter-cottage.asset)、[水上别墅](../Runtime/SpecialItems/SeaHouse/sea-house.asset)、[海上平台·无顶房屋](../Runtime/SpecialItems/SeaHouseOpen/sea-house-open.asset) |
| 房屋体块 | [普通平顶](../Runtime/SpecialItems/HouseBlockPlain/house-block-plain.asset)、[十二面锥顶](../Runtime/SpecialItems/HouseBlockCone/house-block-cone.asset)、[可调屋脊](../Runtime/SpecialItems/HouseBlockRidge/house-block-ridge.asset)、[阳台屋顶](../Runtime/SpecialItems/HouseBlockBalcony/house-block-balcony.asset) |
| 平台与门窗 | [海上平台](../Runtime/SpecialItems/SeaPlatform/sea-platform.asset)、[房屋入口](../Runtime/SpecialItems/HouseEntrance/house-entrance.asset)、[入口木门](../Runtime/SpecialItems/VillaEntryDoor/villa-entry-door.asset)、[玻璃推拉门](../Runtime/SpecialItems/VillaGlassDoor/villa-glass-door.asset)、[全景窗](../Runtime/SpecialItems/VillaWindow/villa-window.asset)、[地板空间](../Runtime/SpecialItems/FloorSpace/floor-space.asset)、[玻璃地板](../Runtime/SpecialItems/GlassFloor/glass-floor.asset) |
| 道路与通行 | [木栈道](../Runtime/SpecialItems/Boardwalk/boardwalk.asset)、[无栏杆木栈道](../Runtime/SpecialItems/BoardwalkOpen/boardwalk-open.asset)、[海岛石板路](../Runtime/SpecialItems/FlagstonePath/flagstone-path.asset)、[绳索栏杆](../Runtime/SpecialItems/Railing/railing.asset)、[木扶手栏杆](../Runtime/SpecialItems/TimberRailing/timber-railing.asset)、[曲线楼梯](../Runtime/SpecialItems/BezierStairs/bezier-stairs.asset)、[木梯](../Runtime/SpecialItems/Ladder/ladder.asset) |
| 休闲设施与支撑 | [吊床](../Runtime/SpecialItems/Hammock/hammock.asset)、[吊篮秋千](../Runtime/SpecialItems/HangingChair/hanging-chair.asset)、[悬空网床](../Runtime/SpecialItems/OverwaterHammock/overwater-hammock.asset)、[木棍](../Runtime/SpecialItems/WoodPole/wood-pole.asset)、[日光躺椅](../Runtime/SpecialItems/SunLounger/sun-lounger.asset)、[私人泳池](../Runtime/SpecialItems/PrivatePool/private-pool.asset) |
| 水上活动与道具 | [水滑梯](../Runtime/SpecialItems/WaterSlide/water-slide.asset)、[帆船码头](../Runtime/SpecialItems/YachtMarina/yacht-marina.asset)、[沙滩球](../Runtime/SpecialItems/BeachBall/beach-ball.asset)、[蓝色泳圈](../Runtime/SpecialItems/BlueSwimRing/blue-swim-ring.asset)、[珊瑚色泳圈](../Runtime/SpecialItems/CoralSwimRing/coral-swim-ring.asset)、[双人浮床](../Runtime/SpecialItems/DoubleFloat/double-float.asset)、[饮品托盘](../Runtime/SpecialItems/DrinkTray/drink-tray.asset)、[水果托盘](../Runtime/SpecialItems/FruitTray/fruit-tray.asset)、[沙滩日出](../Runtime/SpecialItems/SunriseLandmark/sunrise-landmark.asset) |

名称接近时，先看定义类型和引用。**海上平台**是可编辑轮廓的普通物品；**海上平台·无顶房屋**是带楼层和体块的房屋预设。吊床的自由挂点、悬空网床的模型、日光躺椅的坐躺行为，也分别有自己的入口。

## 新增或修改建筑物品

| 要做的事 | 参照哪里 | 怎样接入 |
| --- | --- | --- |
| 加一件普通摆设，或为现有家具换外观 | [双人床定义](../Runtime/SpecialItems/Bed/bed.asset)、[蓝色款](../Runtime/SpecialItems/BedBlue/bed-blue.asset) | 复制定义到新款自己的目录，设置唯一 `id`、显示名、价格、图标和模型 prefab，登记到总目录。普通家具使用 `BuildingItemDefinition` 和现有 `ItemNode`，只换外观即可完成的物品无需写脚本。 |
| 调整分类、快捷栏、替换关系或解锁 | [BuildingDefinition](../Runtime/BuildingContent/BuildingDefinition.cs)、[分类侧栏](../Runtime/IslandConstruction/Handbook/BuildCategorySidebar.cs)、[开场导演](../Director/ArrivalDirector.cs) | `tags` 参与分类及功能判断，`shortcutTags` 对应侧栏的快捷分类规则，`itemType` 用于同类替换，具体兼容性由 `CanReplaceWith` 判断。检查手册资格 `CanPlaceFromHandbook` 和当前章节的 `AllowItem`，两者都会影响玩家能否摆放。 |
| 为 prefab 加一次性初始化或随布局变化的外观 | [PoolItemView](../Runtime/SpecialItems/PrivatePool/PoolItemView.cs)、[WalkLadder](../Runtime/SpecialItems/Ladder/WalkLadder.cs)、[普通物品视图工厂](../Runtime/BuildingContent/BuildingItemViewFactory.cs) | 在模型 prefab 上挂组件。建好实例时的初始化实现 `IBuildingItemSetup.InitializeView(NodeView)`；轮廓、尺寸或端点变化后的更新实现 `IBuildingItemViewPart.ApplyItem(ItemNode)`。泳池两者都用，梯子只用后者。 |
| 制作要点选挂点才能摆放的物品 | [吊篮秋千](../Runtime/SpecialItems/HangingChair/)、[双挂点吊床](../Runtime/SpecialItems/Hammock/)、[放置接口](../Runtime/BuildingContent/IBuildingPlacementTool.cs) | prefab 组件通过 `Hint`、`RequiredSupports`、`Preview`、`Place` 接入建造模式。当前步行放置支持一个或两个挂点，入口在 [WalkPlacement](../Runtime/IslandConstruction/IslandBuildingEditor.WalkPlacement.cs)。用 [BuildingMounts](../Runtime/Shared/Suspension/BuildingMounts.cs) 描述和解析支撑点。新增其他交互方式时需单独检查步行入口。 |
| 做栈道、石板路、栏杆或可吸附的新边缘 | [BoardwalkDefinition](../Runtime/SpecialItems/Boardwalk/BoardwalkDefinition.cs)、[路径数据](../Runtime/Shared/Curves/Model/BezierPath.cs)、[栏杆放置](../Runtime/SpecialItems/Railing/IslandBuildingEditor.RailingPlacement.cs) | 道路用 `RibbonBezierPath` 控制宽度，栏杆用 `OffsetBezierPath` 控制偏移并支持从已有柱子分支。定义的 `heightMode` 选择固定高度或贴岛面。让别的物品暴露边缘时，实现 [CurveEdgeProvider.Edges](../Runtime/Shared/Curves/Anchors/CurveEdgeProvider.cs)，提供稳定的边缘 `Key`，将资源赋给宿主定义的 `edgeProvider`。[锚点与分支说明](PathAnchors.md) |
| 加一种需要独立存档数据和专用编辑面板的物品 | [曲线楼梯完整实现](../Runtime/SpecialItems/BezierStairs/)，含定义、节点、工厂 prefab、视图和 UI | 定义的 `NodeKind`、节点的 `Type`、codec 的 `Type`、处理器的 `NodeKind` 保持一致。`AssetId` 指向具体定义。节点实现 `Copy()`，会变化的数组按值复制。参照 [SpecialNodeCodec](../Runtime/BuildingDataSystem/Core/SpecialNodeCodec.cs) 声明字段、读写和校验；复制后需要更新引用时实现 `RemapCopiedReferences`。codec 在 Model 程序集中自动发现，沿用楼梯 Model 的 asmref 和 `[Preserve]`。 |
| 给专用物品增加创建逻辑、选中面板或编辑动作 | [BezierStairHandler](../Runtime/SpecialItems/BezierStairs/BezierStairHandler.cs)、[BezierStairPathTool](../Runtime/SpecialItems/BezierStairs/BezierStairPathTool.cs) | 派生 [SpecialBuildingHandler](../Runtime/IslandConstruction/Interaction/SpecialBuildingHandler.cs)，用 `Create` 写入节点、`CreateView` 创建表现、`SyncView` 同步表现；面板派生 [SpecialEditorUIView](../Runtime/IslandConstruction/Interaction/SpecialEditorUIView.cs)，在 `Bind` 接 UI 事件。曲线路径复用 [CurvePathEditorUI](../Runtime/Shared/Curves/CurvePathEditorUI.cs) 和 [CurvePathTool](../Runtime/Shared/Curves/CurvePathTool.cs)。定义引用 `editorFactoryPrefab` 和 `editorUIPrefab`。同一节点类型的款式共用工厂；房屋、栈道等既有处理器还由 Arrival 场景提供。 |
| 做整栋房屋预设、屋顶体块或墙上门窗 | [小屋组合清单](../Data/StarterCottageAssembly.json)、[房屋结构](../Runtime/SpecialItems/House/Structure/)、[体块定义](../Runtime/SpecialItems/HouseBlock/HouseBlockDefinition.cs) | 整栋预设从 `HouseDefinition.assembly` 打开组合清单。体块款式登记到体块目录，形状生成看 `House/Structure/Geometry/Parts/`，编辑操作看 `House/Structure/Editor/`。挂墙、门窗所属楼层及墙面定位参照 [HouseWallPlacement](../Runtime/SpecialItems/House/Structure/Editor/HouseWallPlacement.cs)，开洞看 [NegativeSpace](../Runtime/Presentation/NegativeSpace/)。 |
| 改所有物品共用的选中框、中心点、拖拽、轨道镜头 | [变换手柄](../Runtime/IslandConstruction/Interaction/SelectionTransformHandles.cs)、[曲线屏幕手柄](../Runtime/Shared/Curves/Anchors/CurveScreenHandles.cs)、[建造镜头](../Runtime/GodView/IslandOrbitCamera.cs) | 变换手柄负责场景中的选择操作，曲线工具负责节点和高度手柄；镜头从 `TryGetOrbitPivot` 取得选区旋转中心。需要改面板随选区的显示与释放时，查 [BuildingEditorFactory](../Runtime/EditorSystem/BuildingEditorFactory.cs)。 |

### 会写入存档的改动

- **编辑布局**走 [BuildingSession](../Runtime/BuildingDataSystem/Core/BuildingSession.cs)。参照 [BuildingLayoutCommands](../Runtime/IslandConstruction/Interaction/BuildingLayoutCommands.cs) 的放置与删除；多个应一起撤销的修改用一次事务。建造和步行共用布局命令，步行背包通过 [IWalkConstruction](../Runtime/IslandConstruction/Interaction/IWalkConstruction.cs) 调用。
- **从玩法写入一个有稳定身份的普通物品**，参照 [InspirationItemCommit](../Runtime/UI/InspirationItemCommit.cs) 调用 [IIslandItemWriter.SaveItem](../Runtime/IslandConstruction/Interaction/IIslandItemWriter.cs)。传入稳定的实例 ID、已注册的普通物品定义和世界姿态，这样下次可以更新同一件物品。
- **扩充格式**时保留已有定义 ID 和节点类型。新增可选字段列入 codec 的 `OptionalFields` 并给旧记录默认值。数据本身的校验放在 codec；需要查询 prefab、挂点或插槽的恢复校验放在定义的 `AcceptsSavedNode`。移动 Unity 资源时连同原 `.meta` 一起移动，保住场景和 prefab 已引用的 GUID。

## 步行玩法、灵感与岛屿

| 要做的事 | 参照哪里 | 接口或入口 |
| --- | --- | --- |
| 加可手持的工具、相机或拾取物 | [时钟](../Runtime/SpecialItems/Clock/WalkIn/HeldClock.cs)、[灵感相机](../Runtime/SpecialItems/InspirationCamera/WalkIn/HeldInspirationCamera.cs)、[沙滩球](../Runtime/SpecialItems/BeachBall/WalkIn/) | 派生 [WalkHeldItem](../Runtime/Presentation/WalkIn/Core/Inventory/WalkHeldItem.cs)，声明 `Actions`，在 `UseFrame` 返回实际占用的动作。空手瞄准可拾取物使用 `IWalkPickup.TryPickup`，持有唯一场景实例时参考 `IWalkInventoryInstance`。双手冲突由 [WalkBackpack.Dispatch](../Runtime/Presentation/WalkIn/Core/Inventory/WalkBackpack.cs) 统一裁决，当前代码先派发右手，再把余下动作交给左手。 |
| 做可躺、可坐、可乘坐的设施或 NPC 活动 | [躺椅](../Runtime/SpecialItems/SunLounger/WalkIn/FixedWalkSeat.cs)、[水滑梯](../Runtime/SpecialItems/WaterSlide/WalkIn/WalkSlide.cs)、[居民交互 API](../Runtime/Presentation/WalkIn/NPC/API/) | 座椅参照 `WalkSeat`，独占设施参照 `ExclusiveWalkFacility`；设施的占用、使用、释放由 `WalkFacility` 协调。离开步行模式或恢复布局时，从 `IIslandInteraction.ResetInteraction` 清理占用与临时状态。居民行为从 `ResidentActivity` 查起。 |
| 加拍照灵感、录制任务或修改开场解锁 | [灵感资源](../Data/Inspiration/)、[条件 prefab](../Prefabs/Inspiration/)、[开场导演](../Director/ArrivalDirector.cs) | 拍照配置 `InspirationDefinition.photoCheckerPrefab`，判定实现 [PhotoTaskChecker.Evaluate(Camera)](../Runtime/UI/PhotoTaskChecker.cs)。录制配置 `recordingPrefab`，参照 [RecordingTask](../Runtime/UI/RecordingTask.cs) 与 [SlideTaskPanel](../Runtime/SpecialItems/WaterSlide/SlideTaskPanel.cs) 的开始、采样、停止和完成判定。把灵感加入对应岛的 `inspirations`；章节可见性和解锁看 `ArrivalGuidance` 与导演。 |
| 加一座可购买的岛，或改初始布局、环境、出生点 | [邮票岛定义](../Data/ArrivalIslands/postmark.asset)、[初始布局](../Data/ArrivalIslands/postmark-layout.json)、[环境 prefab](../Prefabs/Environments/PostmarkEnvironment.prefab) | 参照 [ArrivalIslandDefinition](../Runtime/UI/ArrivalIslandDefinition.cs) 填写唯一 `islandId`、价格、环境、布局、相机及步行出生设置，登记到岛屿目录。只做静态预览时可参考项目的 [LongtailCay 场景](../../scenePreview/LongtailCay.unity)。 |
| 改昼夜、水面、自然生态或岛屿预览 | [昼夜说明](IslandDayNight.md)、[生态说明](IslandNature.md)、[环境 prefab](../Prefabs/Environments/)、[Shaders](../Shaders/) | 从岛屿定义找到实际环境与材质，再跟踪 shader。响应岛屿环境参数的组件看 `IIslandEnvironmentConsumer.ApplyEnvironment`；昼夜控制与灯光启停看 [昼夜接口](../Runtime/UI/IIslandDayNightController.cs)，预览相机设置看 [IIslandPreviewEnvironment](../Runtime/UI/IIslandPreviewEnvironment.cs)。 |
| 改施工造价、收入或跨岛读档 | [经济说明](Economy.md)、[EconomyManager](../Runtime/Economy/EconomyManager.cs)、[BuildingWorldData](../Runtime/BuildingContent/BuildingWorldData.cs) | 物品建造费用查 `constructionPrice`，是否需要施工查 `requiresConstruction`，设施收益查定义的 `IncomePerMinute`。结算与施工交给经济管理器；读取未进入岛屿的布局走 `BuildingWorldData` 与 [IslandLayoutRepository](../Runtime/Persistence/IslandLayoutRepository.cs)。 |

## 目录速查

| 位置 | 适合在这里找 |
| --- | --- |
| [Scenes](../Scenes/)、[Data](../Data/)、[Prefabs](../Prefabs/) | Arrival 主场景、目录与初始数据、场景和 UI 引用的 prefab。 |
| [Art](../Art/)、[Shaders](../Shaders/)、[Resources](../Resources/) | 角色与 UI 美术、岛屿渲染代码、运行时加载的材质和 shader。 |
| [Art/SourcePrefabs](../Art/SourcePrefabs/)、[Prefabs/Yacht](../Prefabs/Yacht/) | 房屋生成工具读取 `Houses`，漂浮物生成工具读取 `WaterProps`。游艇码头和帆船由物品定义直接引用。 |
| [Art/Materials](../Art/Materials/)、[Art/Meshes](../Art/Meshes/)、[Art/Textures](../Art/Textures/) | 查找建筑与道具的材质、网格，以及环境贴图。按名称从代码加载的资源在 [Resources](../Resources/)；加载名从 `Resources/` 后开始，不带扩展名。 |
| [Settings/Rendering](../Settings/Rendering/)、[Settings/Input](../Settings/Input/) | URP 管线、Renderer、Volume Profile，以及项目的 Input Actions。 |
| [Art/AssetStore](../Art/AssetStore/) | 按原包名找外购美术。鱼群在 `Fish - PolyPack`，居民和泳装人物在 `CityPeople`、`PolyPeople_Swimwear_Lite`，人物动画在 `Human Animations`，植被与礁石在 `Pandazole Nature Environment Pack`，水面网格和纹理在 `Simple Water Shader`。 |
| [Runtime/BuildingContent](../Runtime/BuildingContent/)、[BuildingDataSystem](../Runtime/BuildingDataSystem/)、[Persistence](../Runtime/Persistence/) | 分别查“这是什么款式”“岛上放了哪些实例、怎样撤销”“磁盘怎样读写与恢复”。 |
| [Runtime/IslandConstruction](../Runtime/IslandConstruction/)、[EditorSystem](../Runtime/EditorSystem/)、[GodView](../Runtime/GodView/) | 分别查玩家建造操作、选中面板分派、俯视镜头。手册与快捷栏在 `IslandConstruction/Handbook/`。 |
| [Runtime/SpecialItems](../Runtime/SpecialItems/)、[Shared](../Runtime/Shared/) | 一个物品或家族的专用实现；多类物品共用的曲线、支柱贴地和悬挂点。 |
| [Runtime/Presentation](../Runtime/Presentation/)、[UI](../Runtime/UI/)、[Economy](../Runtime/Economy/) | 步行、NPC、开洞等场景行为；游戏界面及岛屿流程管理器；经济与施工结算。 |
| [Director](../Director/)、[Editor/Setup](../Editor/Setup/)、[Documentation](./) | 开场与进度、开发者在 Unity 编辑器里运行的配置工具、各系统专题文档。管理器的生命周期见[管理器职责](ManagerScopes.md)，进入游戏的事件顺序见[抵达流程](ArrivalFlow.md)。 |
| [Director/Tests](../Director/Tests/)、[Tests/WalkInLab](../Tests/WalkInLab/) | 前者是建筑、灵感、经济等 EditMode 测试；后者是第一人称步行和交互实验场。 |
| [Runtime/GoodWater](../Runtime/GoodWater/) 与 [Editor/GoodWater](../Editor/GoodWater/) | 海面、焦散、湿沙脚印和草地的运行时代码，以及生成频谱、绘制草地的编辑工具。独立预览场景和材质在 [scenePreview/new water](../../scenePreview/new%20water/)。 |
| [Runtime/IslandEnvironment](../Runtime/IslandEnvironment/) | 岛屿环境预制体使用的基础天空盒与环境光组件。 |
| [ThirdParty/Clipper2](../ThirdParty/Clipper2/) | 建筑轮廓的布尔运算、偏移和三角剖分库，许可证随源码存放。 |

## 改完去哪里验证

| 改动 | 最有针对性的验证 |
| --- | --- |
| 定义、节点、挂点、选中面板 | 在 Unity Test Runner 的 EditMode 运行 [BuildingArchitectureTests](../Director/Tests/BuildingArchitectureTests.cs)。覆盖真实物品目录、内置岛屿布局往返、单／双挂点款式、父子选区和缺失节点恢复。 |
| 房屋、阳台、栏杆 | 运行 [BalconyLayoutTests](../Director/Tests/BalconyLayoutTests.cs)。改动涉及几何时，再在 Arrival 中改体块、替换或移除栏杆，核对可见边缘与保存后的结果。 |
| 解锁、灵感、施工与钱包 | 对照 [InspirationLandmarkTests](../Director/Tests/InspirationLandmarkTests.cs) 和 [ArrivalEconomyTests](../Director/Tests/ArrivalEconomyTests.cs)；涉及章节顺序时再走对应开场步骤。 |
| 新交互或放置方式 | 玩家通过哪种入口使用，就从哪种入口验证。可在两种模式摆放的物品分别从建造手册、步行背包试放，检查预览、实际结果和重进后的状态。手持及设施交互参照 [WalkInLab 用法](../Tests/WalkInLab/README.md)。 |
