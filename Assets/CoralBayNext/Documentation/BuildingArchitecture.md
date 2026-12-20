# 建造系统开发入口

按物品中文名查定义，或按开发任务查参考实现和接口，见 [CoralBayNext 开发导航](README.md)。

## 从一个相似物品开始

| 想添加的内容 | 可以复制的例子 | 需要配置的内容 |
| --- | --- | --- |
| 普通家具、同种物品的新外观 | `Runtime/SpecialItems/Bed/bed.asset` | 复制定义，填写唯一 ID、名称、价格、模型 prefab、分类标签和快捷栏标签，注册到建造目录。 |
| 带模型行为的普通物品 | `Runtime/SpecialItems/Ladder` | 在模型 prefab 上组合组件。需要随布局同步外观的组件实现 `IBuildingItemViewPart`。一次性布置子组件可以实现 `IBuildingItemSetup`。 |
| 带专用数据和交互的物品 | `Runtime/SpecialItems/BezierStairs` | 同目录查看 Definition、Model、EditorFactory 和 BezierStairPathTool。定义引用工厂 prefab 和选中面板 prefab，共享同一节点类型的款式引用同一工厂。 |
| 可沿边缘绘制的另一种栏杆 | `Runtime/SpecialItems/Railing/railing.asset`、`TimberRailing/timber-railing.asset` | 复用 Boardwalk 工厂和共享曲线模型，配置 Offset 类型、样式、吸附规则和快捷栏标签。 |

物品定义位于 `Runtime/SpecialItems/<物品目录>/<物品ID>.asset`。普通建造目录是 `Data/BuildingItemCatalog.asset`；房屋体块目录是 `Data/HouseBlockCatalog.asset`。共享模型和编辑面板由 Inspector 引用，移动 Unity 资源时一并保留其 `.meta`。物品 ID 和存档节点类型是两种标识，同一种节点类型可服务很多个物品 ID。

贝塞尔楼梯使用共享的 [RibbonBezierPath](../Runtime/Shared/Curves/Model/BezierPath.cs)。修改踏步或楼板开口时从 [BezierStairView](../Runtime/SpecialItems/BezierStairs/BezierStairView.cs) 进入，修改插点、删点和端点吸附操作时从 [BezierStairPathTool](../Runtime/SpecialItems/BezierStairs/BezierStairPathTool.cs) 进入。存档中每段保存起点、两个切线手柄和终点，相邻段共用一个端点。

楼梯和栈道共用[路径工具栏](../Runtime/Shared/Curves/CurvePathEditorUI.cs)。两者引用同一个 [路径编辑面板](../Prefabs/UI/boardwalkEditorUI.prefab)。[CurvePathBuildingHandler](../Runtime/Shared/Curves/CurvePathBuildingHandler.cs) 负责选中即编辑、返回布置和重新进入，[CurvePathTool](../Runtime/Shared/Curves/CurvePathTool.cs) 负责工具模式、节点操作入口、拆除、快捷键及手册返回。楼梯的踏步和端点吸附分别由 BezierStairView 和 BezierStairHandler 解析。选整段可调宽度、拆除；按住曲线拖动可加节点，松手提交，Esc 取消。选中节点时，Delete 删除该节点；只剩两点时删除整段楼梯。吸附端点可单独解除绑定。

## 职责与程序集

| 目录 | 职责 |
| --- | --- |
| `Runtime/Simulation` | 纯 C#，不引用 Unity 或其他项目程序集。负责建造父子索引、子树遍历、深度和循环校验、施工队列与收支。 |
| `Runtime/Persistence` | 独立程序集 `CoralBayNext.Persistence`。负责存档槽、布局文件、施工事务、经济存档和后台写入。项目内依赖 Model 和 Simulation。 |
| `Runtime/BuildingDataSystem` | `CoralBayNext.Model` 持有文档、空间变换、会话和历史。它通过 `IBuildingLink` 将节点交给 `BuildingHierarchy`，注入每类物品的父子规则。各类节点的格式由对应物品 Model 目录中的 codec 处理。模型不引用界面、场景控制器或存档程序集。 |
| `Runtime/EditorSystem` | `CoralBayNext.BuildingEditor` 程序集。根据节点类型调用视图工厂，在选区及其祖先变化时绑定、释放编辑器。其项目程序集引用只有 Model。 |
| `Runtime/BuildingContent` | 物品目录、模型 prefab 的组件组合、读档所需的内容校验。游戏可通过 `BuildingWorldData` 读取尚未进入的岛屿。 |
| `Runtime/IslandConstruction` | 岛屿游戏的建造入口、输入、视角、手册、建造与漫游之间的协调。 |
| `Runtime/SpecialItems`、`Runtime/Shared` | 各物品的行为、定义和视图；跨物品使用的曲线、地面支撑、挂点逻辑。 |
| `Runtime/Economy` | 游戏经济和施工协调，通过内容服务读取布局与价格。 |

存档中新增一种独立的节点，应在物品自己的 `Model` 目录添加指向 `CoralBayNext.Model` 的 asmref。节点给出 `Type` 和 `AssetId`，codec 负责读写、校验和复制引用。此程序集单向被编辑器引用。需要核对 prefab、插槽等内容条件时，在对应定义的 `AcceptsSavedNode` 中完成。运行时 UI 和场景对象都不进入存档。

## 面板与交互

固定布局放在 prefab 中，由 Inspector 连接控件。例如 `WalkBackpack.prefab` 保存库存格和快捷格，`BindGrid` 在 Awake 绑定一次拖放和点击，换页只改格子内容。调整库存格数量时同步检查预制体测试。

房屋结构、替换选项和待建清单按内容数量增长。使用 `ReusableRows` 时，一个列表只用一个模板和父对象。每次刷新用 Begin、Next、Finish 分配当前可见行，绑定时重置颜色、选中状态和事件。岛屿树按节点 ID 复用，折叠后另存最多 64 个空闲行。

## 编辑、场景同步与保存

1. 修改节点时使用 [BuildingSession](../Runtime/BuildingDataSystem/Core/BuildingSession.cs) 的编辑接口。事务内只改传入的候选文档。提交时先处理节点依赖和连接，再用同一份层级索引校验和提交，最后发布变更。已提交的文档供查询，直接改列表或父节点会使索引失效。
2. 整体修改由 [BuildingHistory](../Runtime/BuildingDataSystem/Core/BuildingHistory.cs) 保存操作另一侧的快照。独立叶节点和完整组合只记录增删内容。自动裁切通过起始修订号合并，撤销和重做使用状态编号判断是否回到保存点。等待保存的漫游放置必须先确认或回滚。
3. [场景同步](../Runtime/IslandConstruction/IslandBuildingEditor.Views.cs) 负责场景对象、帧时序、挂点和平台开孔。房屋局部更新用 `WithUpdateScope` 限定范围。屋外栈道依赖屋内插槽时走完整更新。新增跨房屋关系时，也要检查局部更新能否覆盖全部依赖。
4. 保存基线必须与编辑文档分开。完整保存交接独立文档，单件保存只更新相应节点。[后台队列](../Runtime/Persistence/LayoutWriteQueue.cs) 在首次使用时复制基线，工作线程独占副本。同岛连续更改按序应用，切岛前等待上一岛写完。同步写入若会改变基线，先等待后台写完并调用 `InvalidateReplica`。
5. [布局读取](../Runtime/Persistence/SavedLayoutReader.cs) 只接受当前版本。内置布局严格解析，玩家存档可在当前版本内隔离损坏节点及其依赖。可选字段需与写出条件配对，不能把旧版字段缺失当作默认值。新增节点要同时测写出、读回、复制、删除和撤销。

回归测试入口见 [BuildingSessionTests](../Director/Tests/BuildingSessionTests.cs) 和 [BuildingArchitectureTests](../Director/Tests/BuildingArchitectureTests.cs)。运行 Unity 编辑模式测试时按程序集筛选 `CoralBayNext.Director.Tests`。

## 区域、预设与连接

- 区域拥有三个固定层：硬装、室内、室外。`AreaLayerKind` 同时用于预设零件的归属和编辑器的布置目标。复制、选取和整体移动沿所有权层级处理。
- `FurnishedBuildingPreset.rootKind` 指定区域根或廊道根。环湾餐座的甲板、实心栏杆和入口木板在室外，桌椅在室内。廊道拥有内部通行面，餐厅区域与廊道共享放置父级。
- 餐厅入口以 `PassageLandingLink` 保存廊道 ID 和端点键。栈道端点、楼梯和贴边栏杆使用各自的曲线锚点。单独复制区域会解除通往原廊道的连接；删除廊道也会解除入口连接。拖动预览和提交在候选文档中解析跟随关系。
- 当前布局直接读取已保存的节点、手柄和连接。随项目发布的初始布局也必须符合当前格式。

## 选择与面板

右侧建造面板在 Bind 时通过 `RegisterRightPanel(view, row, order)` 登记。Canvas 按命令、导航、详情、操作的顺序排列可见行，同类按 order 从小到大。面板负责自己的高度与显示周期，布局器负责右对齐和纵向位置。

新专用工厂在该节点类型首次需要时创建一次；生成场景物品视图本身不会打开面板。选中子节点时，其祖先可以保留上下文面板。切到无关节点或退出建造时释放相应面板。当前仍有若干既有的房屋、栈道等处理器由 Arrival 场景提供，它们沿用同一套选择与面板分派。

固定控件用 prefab 配置 RectTransform、锚点和组件引用，在 Bind 中连接事件。房屋材质选择器可直接编辑 `Prefabs/UI/HouseBuilding/HouseEditPanel.prefab`，快捷分类按钮可编辑 `Prefabs/UI/HandbookShortcut.prefab`。手册条目使用已有卡片 prefab，根据可见行复用实例。调整列数、边距和格子尺寸的位置是 `Prefabs/UI/BuildInventory.prefab` 中的 GridLayoutGroup。

## 回归入口

Unity Test Runner 的 EditMode 中运行 `BuildingArchitectureTests` 可检查父子选区切换、一万种注册类型的按需创建、七个内置布局的往返读写，以及坏节点和依赖节点的恢复。经济、阳台和灵感的既有用例在同目录。
