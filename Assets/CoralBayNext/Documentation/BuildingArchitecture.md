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
| `Runtime/Persistence` | 存档槽、布局仓库、逐节点恢复、施工事务及经济存档。编入 `CoralBayNext.Model`。 |
| `Runtime/BuildingDataSystem` | 文档、会话及编辑历史。节点特有的格式由该物品 Model 目录中的 codec 处理。 |
| `Runtime/EditorSystem` | `CoralBayNext.BuildingEditor` 程序集。根据节点类型调用视图工厂，在选区及其祖先变化时绑定、释放编辑器。其项目程序集引用只有 Model。 |
| `Runtime/BuildingContent` | 物品目录、模型 prefab 的组件组合、读档所需的内容校验。游戏可通过 `BuildingWorldData` 读取尚未进入的岛屿。 |
| `Runtime/IslandConstruction` | 岛屿游戏的建造入口、输入、视角、手册、建造与漫游之间的协调。 |
| `Runtime/SpecialItems`、`Runtime/Shared` | 各物品的行为、定义和视图；跨物品使用的曲线、地面支撑、挂点逻辑。 |
| `Runtime/Economy` | 游戏经济和施工协调，通过内容服务读取布局与价格。 |

存档中新增一种独立的节点，应在物品自己的 `Model` 目录添加指向 `CoralBayNext.Model` 的 asmref。节点给出 `Type` 和 `AssetId`，codec 负责读写、校验和复制引用。此程序集单向被编辑器引用。需要核对 prefab、插槽等内容条件时，在对应定义的 `AcceptsSavedNode` 中完成。运行时 UI 和场景对象都不进入存档。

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
