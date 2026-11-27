# Walk In 互动开发入口

## 从要改的行为开始

| 要改什么 | 从这里读 |
| --- | --- |
| 沙滩球的拾取、投掷和归还 | [BeachBall/WalkIn](../../SpecialItems/BeachBall/WalkIn)。`WalkBeachBall` 管场景中的球，`HeldBeachBall` 管手持操作，`BeachBallPlay` 管 NPC 玩法，`ResidentCatchGame` 管玩家任务。 |
| 滑梯的触发、攀爬和滑行 | [Slide/WalkIn](../../SpecialItems/Slide/WalkIn)。`WalkSlide` 定义路径与乘坐行为，`IslandWalkPlayer.Slide` 处理玩家触发与退出。 |
| 吊床、秋千、躺椅 | [Hammock](../../SpecialItems/Hammock/WalkIn)、[HangingChair](../../SpecialItems/HangingChair/WalkIn)、[LoungeChair](../../SpecialItems/LoungeChair/WalkIn)。悬挂设施共用的摆动逻辑在 [SuspendedSeat.cs](Core/Facilities/SuspendedSeat.cs)。 |
| 游泳圈、浮床和浮力 | [FloatingProps/WalkIn](../../SpecialItems/FloatingProps/WalkIn)。这两件物品共用浮力和座位实现，座位配置决定姿势和划水方式。 |
| 房门、房间、游艇甲板 | [House/WalkIn](../../SpecialItems/House/WalkIn)、[Yacht/WalkIn](../../SpecialItems/Yacht/WalkIn)。 |
| 时钟、锤子、相机、手持建造预设 | [Clock](../../SpecialItems/Clock/WalkIn)、[Hammer](../../SpecialItems/Hammer/WalkIn)、[InspirationCamera](../../SpecialItems/InspirationCamera/WalkIn)、[BuildingPreset](../../SpecialItems/BuildingPreset/WalkIn)。 |
| NPC 看海、玩水、聊天 | [NPC/Activities](NPC/Activities)。这些组件挂在居民身上，使用与物品相同的活动生命周期。 |
| NPC 能执行什么动作、怎样选择活动 | [NPC/API](NPC/API) 提供活动、吸引力、设施契约及 [居民动作](NPC/API/IslandResident.Actions.cs)。决策、生成和导航在 [NPC/Core](NPC/Core)。 |
| 通用摄像机、交互提示、背包或角色动画 | [Core/Player](Core/Player)、[Core/Inventory](Core/Inventory)、[Core/Animation](Core/Animation)。 |

水上果盘、饮料盘的取用和归位在 [RefreshmentTray/WalkIn](../../SpecialItems/RefreshmentTray/WalkIn)。预制体的 `servings` 数组指定可拿的物品、嘴部接触点和倾斜角度。

## 让居民拿取物品

物品需要居民拿起或放回一个实体时，先由物品确认归属，再调用 `resident.PickUpItem` 或 `resident.PlaceItem`。传入实体、世界坐标、`ItemGrip` 和一个检查物品仍由该居民持有的函数。动作被取消或物品换手时，这个函数应返回 false，旧动作就会停止移动物品。

持握期间用 `resident.Hands.GripPoint(grip)` 读取实时握点。目标持续移动时（例如随波浪起伏的盘位），可在基础姿势更新后调用 `resident.Hands.ReachFor`，用它返回的实际手腕位置对齐物品。左右手、前臂方向和手臂长度由角色处理。物品负责接触点、刚体、动作节奏和归还位置。[IItemHands.cs](NPC/API/IItemHands.cs)

## 设施失效和结伴中断

设施在接近和爬梯期间持续检查预约，禁用或移除设施会终止原路线。新增双人活动时，用 `TryPairWith` 检查同伴并接管接近路线，用 `EndPair` 释放双方、恢复步速并设置社交冷却。物品在取消回调里处理它持有的实体，例如放下同伴手里的球。

需要定制身体姿势的活动可以覆盖 `ResidentActivity.ApplyPose`，它在基础动画求值后、姿势混合前执行。手持物用 `GripRadius` 和 `FaceAimWhileHeld` 描述持握和朝向。景点和栈道标记启用后参与下一次目标选择，住宅人口和岛屿导航几何在进入漫游时建立。

## 修改 NPC 自身的算法

- 单个居民怎样挑活动、在附近走停、决定进屋或结束活动，见 [IslandResident.cs](NPC/Core/IslandResident.cs) 的 `Live` 和 `ChooseActivity`。
- 全岛候选目的地如何加权、居民在哪里出生、导航网格如何生成，见 [IslandResidents.cs](NPC/Core/IslandResidents.cs)。自然地表的可用范围在 [ResidentGround.cs](NPC/Core/ResidentGround.cs) 中计算。
- 路径是否可达、途中停滞如何判定、沿设施路径怎样移动，见 [IslandResident.Navigation.cs](NPC/Core/IslandResident.Navigation.cs)。物品通过 [IslandResident.Actions.cs](NPC/API/IslandResident.Actions.cs) 的 `Route`、`Travel` 和 `FollowInteractionPath` 调用这些能力。

## 新增物品

1. 在 `Runtime/SpecialItems/<物品名>/WalkIn/` 创建脚本。物品已有建造或模型目录时，在同一物品目录下增加 `WalkIn`。玩家和 NPC 共用的姿势、锚点、占用与释放规则放在物品组件里。
2. **普通座位**可照着 [FixedWalkSeat.cs](../../SpecialItems/LoungeChair/WalkIn/FixedWalkSeat.cs) 实现。继承 [WalkSeat](NPC/API/WalkSeat.cs)，指定座位名称、坐点和朝向，把组件挂到物品预制体上。让可瞄准的碰撞体位于该组件自身或子物体上，并在座位旁留出可达的导航区域。玩家的 F 提示、NPC 接近和双方互斥占座由 [WalkFacility](NPC/API/WalkFacility.cs) 提供。
3. **独特的 NPC 玩法**可继承 [ResidentItem](NPC/API/ResidentItem.cs)，定义活动标签和 `Plan / Use / Cancel`。通过 [居民动作](NPC/API/IslandResident.Actions.cs) 寻路、等待、结伴，取消时释放活动占用的对象。组件启用时会登记到候选物品中，实例放在当前岛屿的世界根节点下即可参与选择。各年龄段的基础吸引力在物品的 [ResidentAttraction](NPC/API/ResidentAttraction.cs) 上配置。
4. **可拾取物品**在场景组件上实现 [IWalkPickup](Core/Inventory/IWalkPickup.cs)，由空手瞄准调用。手持状态继承 [WalkHeldItem](Core/Inventory/WalkHeldItem.cs)，定义输入、图标与动作。实体物品占用快捷栏，可参照沙滩球实现 `IWalkInventoryInstance`。

普通设施只需在物品目录和对应预制体中修改。对于需要专用摄像机、快捷栏槽位或任务 UI 的物品，可以像滑梯和相机一样，将玩家侧适配代码放在物品目录里的分部类中。主组件文件保留在 Core，预制体继续引用主组件。

## 配置区域的时段吸引力

勾选 `ResidentAttractionArea.additive` 可为区域添加限时加成。系统分别选择一个常规区域和一个加成区域，分别按优先级和距离选取。月牙岛「沙滩日出」的观景点使用加成曲线，天亮前提高附近物品的吸引力，其余时段加成为零。

NPC 用物品的年龄基础吸引力乘以时段倍率。物品优先继承场景层级中最近的有效配置。标记为 `residence` 的住宅节点默认上午低、晚上高。没有有效层级配置时匹配岛上的空间区域，区域外采用户外作息。

要按层级配置，在父物体添加 [ResidentTimeScope](NPC/API/ResidentTimeScope.cs)。例如，把住宅露台设为 `Outdoors`，下面的躺椅就固定使用户外作息。选择 `Inherit` 或留空自定义曲线会继续向上查找；明确设置的零倍率有效。

要在沙滩等地点画出独立区域，在岛屿环境 prefab 下建空物体，加上 [ResidentAttractionArea](NPC/API/ResidentAttractionArea.cs)，把它放在圆心。选中时可看到水平半径（世界米）。曲线横轴是岛上小时，纵轴是替代户外作息的倍率。默认白天 2 倍、深夜 0.15 倍。空曲线会跳过该区域。重叠时取 Priority 较高的区域，同优先级取水平距离最近的圆心，完全相同时按层级遍历顺序。以后新增形状可继承这个组件并覆盖 `Contains` 和选中时的 Gizmo。

布局加载完毕时绑定现有物品，运行时新生成的物品按落位位置绑定。球被抛出、物品随水漂动和游戏时间推进都不会重新搜索区域。结束建造或重载布局会重新绑定。脚本主动迁移单件物品时可在落位后调用 `item.RefreshAttraction()`；添加区域或批量调整后调用岛屿根节点的 [ResidentAttractionMap.Refresh()](NPC/API/ResidentAttractionMap.cs)，也可在组件菜单选择 **Refresh island attractions**。区域只影响场景物品和地标，居民随身的交谈、海边活动及全岛闲逛继续使用原作息。
