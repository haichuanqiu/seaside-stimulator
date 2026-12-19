# 珊瑚湾程序架构复查与修改指南

对照稿为 [珊瑚湾游戏程序架构.md](../Assets/珊瑚湾游戏程序架构.md)。下文路径以 `Assets/CoralBayNext` 为起点。表里的“保留”表示保留现有职责或实现，不代表该系统的所有玩法都通过了回归。

## 一座水屋由谁负责

从栈道放出一栋房子时，工作台负责指针、预览、确认和历史。房屋模块决定内部结构、楼层、立面和入口如何构建。确认编辑后，`BuildingSession.Document` 仍是可撤销的草案。保存以后的布局由 `BuildingWorldData` 提供，是否完工还要查询施工状态。漫游可达性、住客能否使用和拍摄条件在各自现场判定。

最容易混淆的是“存在于保存布局”和“已经可用”。有些子物件为了避开父物体的非均匀缩放，在 Unity 层级里与父物体平级。现在显示控制和设施收益都通过 `CompletedLayout.Includes` 按文档父链检查待建状态。这样父级还没完工时，子项不会提前显示或计入收益。这个查询不负责判断通道是否可走、镜头是否遮挡或座位是否有人。

## 逐项对照

| 原稿职责 | 项目实际入口 | 处理和取舍 |
| --- | --- | --- |
| 开局、成长和旅行 | `ArrivalDirector`、`ArrivalFlow`、`IslandGameSession`、`IslandScopeManager` | 保留跨岛会话与本岛装配的分工。起始岛由岛屿目录引用，切换顺序继续由现有流程控制。 |
| 输入、相机和界面 | `IslandUINavigation`、`IslandGameSession`、工具栏和侧栏预制体 | 漫游、地图、时钟、预算标题改用场景或预制体引用。现有模式和输入行为保留，尚未统一成原稿的输入分发器。 |
| 物品目录与预设 | `Runtime/BuildingContent`、`BuildingItemDefinition`、`CurtainFixtureDefinition` | 公共定义保存共性，窗帘配对和专用配置归专用定义。物件资源选择所需的初始部件。 |
| 建造工作台 | `Runtime/IslandConstruction/IslandBuildingEditor.cs`、`BuildingSession`、`BuildingEditorFactory` | 保留按需加载编辑器、单项与组合操作历史和局部视图更新。预览与正式视图复用创建和定位逻辑。工作台仍承担部分楼层和房屋选中范围切换。 |
| 布局关系 | `Runtime/BuildingDataSystem/Core`、`ItemParts`、各模块的节点编解码器 | 把专用字段、校验、复制、依赖重映射和解绑分回节点与部件。栏杆挂接查询宿主能否接受该节点。 |
| 房屋与表面 | `Runtime/SpecialItems/House/Structure`、`HouseBlock`、`VillaFacade` | 房屋构建、体块形状、材料和窗帘放置分别处理。房屋内容和连通性使用配置好的预制体。固定型材保存轴、枢轴、网格和引用。 |
| 路径与设施 | 栈道、曲线楼梯的节点编解码器，`PoolPart`、`PoolAssembly`、`PlatformAir` | 路径引用随各自节点复制。改变池体尺寸与轮廓走同一个形状编辑入口，保留手工调整过的梯子。干区组件随预制体配置。 |
| 经营与施工 | `EconomyManager`、`ConstructionJournal`、`CompletedLayout` | 保留施工日志和当前版本的失败重试。集中经济提交与失败回滚，完工按受影响岛屿刷新。尚未将所有业务改成全局单写入口。 |
| 现场、人物、设施和背包 | `BuildingItemViewFactory`、`BuildingMounts`、`WalkBackpack` | 放置工具、吊挂绑定、垂直拖动各自提供能力。游艇、泊位和干区采用预制体引用。保留背包、手持工具和使用时的现场判断。 |
| 住客与互动 | `Runtime/Presentation/WalkIn/NPC/API/ResidentBuildingBindings.cs` | 住客对建筑与居住条件的解释归住客模块。保留原有行为与移动决策。 |
| 手记、摄影与录像 | `IslandInspirationStateManager`、`InspirationSave`、`PhotoTaskChecker`、`HeldInspirationCamera` | 保留拍摄证据、作品和历史权益各自的判断。清理旧回执读取，保留当版重复提交保护。 |
| 生态、地图、环境与时间 | `NatureDiscoveryPoint`、`IslandMapPanel`、`IslandNatureProfile`、`IslandClockView` | 保留分岛配置、观察与渲染行为，仅整理相关装配引用。此次没有重调植被、画质或昼夜表现。 |
| 存储 | `Runtime/Persistence`、`BuildingNodeConverter`、`ItemNodeCodec` | 按本次要求取消旧档迁移。当前格式校验、受损记录恢复、原子写入和施工中断恢复仍然保留。 |

## 新功能从哪里开始

### 加一件普通家具

在资源目录创建 `BuildingItemDefinition`，配置模型预制体、图标、价格和目录归属。没有专用状态时让 Initial Parts 保持为空。通过 `CreateNode()` 创建实例。已有节点骨架需要套用定义时使用 `Initialize` 一次。普通椅子不会写出水位、梯子端点或窗帘引用。

### 给一类物件增加可编辑且需要存档的能力

1. 在模型程序集里定义 `ItemPart` 子类，标记 `[Preserve]` 和唯一、稳定的 `[ItemPartKey]`。可参考 `Runtime/BuildingDataSystem/ItemParts/WaterParts.cs`。新目录如果采用独立功能目录布局，按现有模型目录配置程序集引用。
2. 在部件本身实现读写和校验。可变数组和形状需要深复制。引用其他节点时同时考虑 `References`、`Remap` 和 `Detach`。互斥的变体用同一个 `Family`。
3. 在对应定义的 Inspector 勾选初始部件。放置后才建立的实例关系在实际连接时写入。预制体上的视图通过 `IBuildingItemViewPart.ApplyItem` 读取状态。仅依赖资源的常量无需重复存进每个实例。
4. 如果形状变化会牵动附件，实现 `IShapeAssembly`，调用方统一走 `ItemNode.EditShape`。只依赖尺寸的普通物件直接执行编辑。
5. 最低验证范围包括新建、保存重载、撤销重做、复制后引用是否指向副本、删除宿主后如何解绑、无关物件是否保持原样。

部件表只发现模型程序集内声明的类型，不接受存档里的任意 CLR 类型名。增加程序集或修改键名时需要显式处理注册范围与随包布局。反射注册减少中央列表维护，也需要在目标平台验证代码裁剪。

### 加一种有自己操作方式的建筑或编辑器

仅改变指针放置方式时，从 `IBuildingPlacementTool` 开始。只改变模型表现时，从预制体视图开始。需要独立的文档关系、选中上下文、专用面板时，再增加节点和 `SpecialNodeCodec`，在功能目录实现 `SpecialBuildingHandler`，按现有注册方式接入 `BuildingEditorFactory`。处理宿主与子级初始化顺序可参考 `HouseBuildingHandler`。不要把专用滑杆和字段塞进所有物件共用的属性面板。

### 查保存和施工问题

先确认当前会话、岛屿与槽位，再分别核对草案、已保存布局、待建列表、现场视图。当前存档根目录为 `Application.persistentDataPath/CoralBayNext/world-v2/<槽位>`，偏好键采用同一命名空间。旧档不读取、不迁移、不自动删除。随包的八份起始布局已经更新。若延续旧版测试进度，旧目录中的内容不会自动出现。

## 验证与范围

- 修改前的编辑器测试中，阳台栏杆与屋角对齐、矩形窗框缩放有两项失败。修正屋檐缩放和窗框宽度计算，保留原断言。这两处可见几何会有变化。
- 新增 `Director/Tests/ItemCompositionTests.cs`，覆盖随包资源和布局、部件隔离、撤销、引用、预制体绑定、完工依赖与旧格式拒绝等。最终 EditMode 结果为 59 项全部通过。
- 在临时槽里通过正式开局流程进入邮戳岛，调用正式建造处理器放置水屋。节点数依次为放置后 21、撤销后 0、重做后 21、重载后 21。保存和重载的节点 ID 序列一致。之后又整理了材质卡、缩放、拖动和栏杆逻辑，这些后续修改走了编辑器回归。
- 未做全部岛屿逐个游玩、所有拖拽手势、逐帧画面对比、真机性能或 IL2CPP 出包验证。工作台部分房屋范围处理、旧面板的运行时创建、临时手柄和程序化网格仍存在。后续应按具体功能逐个拆分，优先处理反复创建和依赖名称的固定控件。

## 设计依据

- [Unity 项目扩展与职责拆分](https://unity.com/how-to/how-architect-code-your-project-scales) 支持按修改原因隔离模块。本项目保留可直接调用的局部接口和现有按需编辑器。
- [Unity 的 ScriptableObject 数据分离实践](https://unity.com/how-to/separate-game-data-logic-scriptable-objects) 用于区分资源默认值和每个实例的运行状态，防止编辑草案改到公共资源。
- [Unity 的 GameObject.Find 说明](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/GameObject.Find.html) 用于评估固定对象的查找成本。固定依赖优先配置引用，动态实例使用已知根对象或节点 ID。
- [Martin Fowler 的渐进式替换方法](https://martinfowler.com/bliki/BranchByAbstraction.html) 用于分步接入现有调用链。此次保留已有会话和历史机制，替换具体的状态与装配边界。
