# Tidelight 月牙岛原型 ｜ 玩法与实现说明

适用于独立原型 Assets/Tidelight。打开 MoonIsland.unity，选 Moon Island 查看场景配置。对照 [原工程说明](../../Tidelight/ARCHITECTURE.md)、[程序与界面索引](Tidelight-Code.md)、[美术和配置清单](Tidelight-Art.md)。后两份按实际文件列出相对路径、类型等信息，方便从下文的符号反查。这里描述原型现状。合并版进度见 [复验记录](复验记录.md)。

## 一次入住从哪里开始

玩家带着海岛账户、收集物和种子来到一座海岛。Island 的初值包括第 1 天、6500 资金、3 枚椰子、5 枚种子，续玩以存档为准。玩家捡贝、下海、捕捞、种植、放置设施、经营客房、接待住客。达成条件留有首枚贝壳、首次捕获、首次开花等记录。接待和造景有交集。设计一片能吃饭的地方后，还能亲自邀请住客来这里消费时间。

| 玩家眼下想做什么 | 应看哪里 | 结果和容易漏掉的条件 |
|---|---|---|
| 知道先做什么 | IslandGuide、OpeningQuest、IslandDesk | 首次目标可追踪，开业有提出、已接、可交和完成四态。资源缺口与交付资格分开。开业、等级和入住条件应分别检查 |
| 看到能操作的对象 | PickupRange、NearbyInteractions、IslandControls | 进入范围加入候选。屏幕最多显示 4 个，实际候选继续保留。滚轮切换后跟住对象。F 只执行当前高亮项，再检距离和可用性 |
| 选工具、用库存 | Backpack、Hotbar、PlayerInputFrame、PickupFeed | 9 个快捷位，27 个背包格。数字选工具，左键使用。候选多时普通滚轮给交互，Ctrl 加滚轮调视距。近时同物拾取合并显示，珊瑚按种和颜色分开 |
| 走到海边、下潜、返回 | Swimmer、SwimAnimator、Dive、Footpath、ResortView | 水上、水下和岸上按情境显示距离、水深和准星。海底落点和可操作生物需在角色视域再判断。角色移动、相机表现、工具命中分层 |
| 度过一天 | IslandClock、IslandSimulation、Island.AdvanceDay | 自然跨夜更新日期，床上睡觉转次日 7 时。雨天算已浇水。珊瑚日界在晨间 6 时。默认每现实秒推进 0.04 游戏小时，可在 Inspector 调整 |
| 养植物 | Island.Plot、ShoreWorld、Meadow | 花和棕榈带生长、浇水、采收状态，growth 到 4 成熟。Plot 用本地偏移求世界坐标。Meadow 还生成地表装饰，草地外观与可收获作物分别核对 |
| 准备营业 | FacilityCatalog、Facilities、IslandDesk | 码头、大堂、客房、居室家具各有用途。检查 RoomReady、Ready、可用床、空房和归属。单纯数建筑容易误判 |
| 招待客人 | GuestStay、GuestController、FacilityRoutes、Island.FinishRequest | 住客有预订、抵达、休息、邀请、就座、完成、离岛阶段。能接取、邀请、等待、使用具体设施、结算。状态与角色位置同时维护 |
| 观察、育苗和移栽 | OceanJournal、CoralIndicators、ReefGarden、ReefNotebook | 碎枝按种与色入袋。可放架、在具体格位培育、除藻、收幼株、拼群落和巨型礁、移植、查看已知配方 |

## 房间怎样从一个格子变成住客的房间

1. 玩家在建造卡里选物，PlacementGrid 与 Grid 把指向点转为可用位置。FacilityGhosts 显示预览。种植、陆地设施、海底操作和手持移植采用不同的落点条件。
2. Plot 记录类型、朝向、位置、生长和归属等。Facilities 维护稳定身份、所属房间、结构与家具的父子、已放置集合。移动、删除或装载时通过 Moved、Removed、Repair 再建立关系。FacilityStore 处理设施数据。
3. 带模板的摆放有示例、部件相对位置和朝向。餐桌、座位、烛光组合能教玩家具体怎样搭配。PlacePlan、Plan、Example、Complete 和 Seat 分别处理落地、参考、完成检查与使用位置。改动后要再检查桌椅可用性。
4. Booking 保存房间、班次、抵离日、行程段、等待、睡眠、休闲、心愿和使用目标。GuestStay 处理 Empty、Sailing、Arriving、InRoom、Invited、Relaxing、Finished、Leaving。登船时间未到会等候。抵达时码头或接待条件失效会等待，空房与床位有独立检查。
5. 客人分别走到接待点、住处、休闲处和晚餐位。FacilityRoutes、Footpath 和 ActorRecovery 处理路径、阻挡及异常恢复。玩家重排家具时，Reconcile 重新判断目标是否仍成立。邀请中挪掉座位可回到在房状态，避免对着空气播放吃饭。
6. 请求达成、领取晚餐奖励、住客离开是不同事件。DinnerReward.confirmed 和 ClaimDinner 处理奖励状态。验证时应在邀请前、入座中和领奖后各存读一次，避免二次发放。

## 珊瑚有哪些实际操作

| 阶段 | 操作单位 | 具体区别 |
|---|---|---|
| Loose | 碎枝 | 六个种类和四种色素共 24 个值，编号为种类乘四加颜色。pieces 存碎枝，young 存幼株 |
| Nursery | 八格架上的一个 Plug | 可挑空位 PlantAt，也可 Insert 找首个空位。检查数量、库存、空位。每株有 cell、value、days、cleaned。两天成熟后可逐株 Harvest |
| Base | 一块礁石的四个位置 | 使用幼株。stock 保留摆放次序，四株配方按种类计数。满载后逐株清理，成长中的底座不能随意续填 |
| Colony | 一片成景群落 | 一般分三处清理表面，部分冠形分四处。移植以整礁为单位。Recipe 输出形体，发现后由笔记保留 |
| Giant | 一对亲本形成的大礁 | Pair 和 PairId 按亲本形态判定。年龄控制显示比例和成熟度。落点使用较大的占地检验，冠层允许相邻交叠 |

配方实例按内部种类编号计，1 与 3 各两株得到 Terrace，4 与 3 各两株得到 Bouquet，0 与 5 各两株得到 Crown。配方识别与株位顺序、颜色布局分开。巨型组合另用一组配对键。ReefGarden 的 discoveries 和 onDiscovery 保留发现结果，储藏与场景中的礁体分开。ReefStack、ReefView、ColonyLayout、ColonyPalette 和 AlgaePatch 负责堆叠、几何、布局、颜色与藻层。美术构建见 Editor 下 CoralSculpt、ReefFramework、ColonySculpt、ReefArt。

清洗时，CoralCleaning 持有目标礁和具体 Plug，BrushAction 推进一次约 1.25 秒的动作，CoralIndicators 在目标上投影，界面显示进度环。刷洗中角色不能移动或打开别的工具，世界继续走。跨过 6 点重建视图后重新绑定相同逻辑目标，中途停用要复原表面。此处最值得保留的体验是玩家能指出刚才清洁的是哪一株、哪一片。

## 谁在何时更新

| 角色状态 | 时间与客人 | 画面和输入 |
|---|---|---|
| 步行、游泳、潜水 | 正常 | 海浪与环境继续，按情境切换工具 |
| 刷洗 | 正常 | 锁当前角色动作，进度环跟随目标 |
| 光标菜单 | 可继续 | 显示菜单入口，隐藏不必要的快捷提示 |
| 背包、手册等模态 | 暂停 | playLayer 隐藏，菜单处理输入 |
| 陆地或海底建造 | 暂停 | 编辑输入生效，退出后恢复 |
| 手持种子或礁体 | 继续 | 预览落点，在世界中使用 |

Moon Island 上的 IslandPlay 与 PlayLoop 负责会话装配和读写。部分功能由同一个 IslandPlay 的 partial 文件实现。时钟先于住客与输入，刷洗在输入后推进。GuestController 在 LateUpdate 同步接驳船和模型。IslandEnvironment 驱动昼夜，Lagoon 向水面和水下渲染传递一致的波参数。LagoonRenderer 使用独立的表现时间。日期变化、行为忙碌和冻结模拟要分开处理。

## 界面与美术定位

UI Toolkit 的 Shore.uxml 预置静态层级，Shore.uss 定义尺寸和状态，UIDocument 引用面板设置。IslandHud、ShoreUI、IslandInk 更新已有元素。常驻区留给时间、低频菜单、追踪和快捷栏。距离、深度、目标清单、进度环按需要出现。IslandDesk 管开业、旅宿、任务与接待，ReefUI 和 ReefNotebook 管架位和配方，普通获得物由 PickupFeed 汇总。建造卡每页复用八张。Editor/MakeIsland 和 MakeFacilities 是场景重建入口，改原型时也需要同步现有场景。

## 合并时特别容易损失的内容

- 给一个按钮减秒会丢掉目标、动作和成景。玩家要能选一株、在现场看到变化、做完以后自由离开。
- 单纯轮播四段需求会丢掉预约、坐下、离开及设施失效后的恢复。用“随便保存一次”代替晚餐会让蓝图失去教学意义。
- 房间引用与可用性由原型的设施系统直接维护。合并版约束更严，生活模块不能照搬这种读建筑的路径。应只向建造发显式玩家请求，在场景交互点取得使用结果。
- Tidelight 的日历、天气、种植、手册、客人和繁殖深度要分别评估。不能以合并版新增岛屿或编辑功能推论这些环节全部齐平。
