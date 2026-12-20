# Arrival 场景入口

当前开篇从家长来信、买岛和水屋灵感开始。流程与内容配置见 [开篇维护说明](../Director/Opening.md)。

## 接驳码头与航行

- 建造手册的码头与道路分类包含 `arrival-dock`。独立栈桥使用 `ArrivalPier.prefab`，不生成可驾驶帆船。带船的 `yacht-marina` 仍保留原来的路线和驾驶功能。
- `ArrivalDockDefinition.minimumDepth` 默认 2 米。栈桥、泊位和进港水域都要测到有效海床。泊位在本地 X 正方向，船从 Z 负方向驶入。改造栈桥轮廓时一起核对 `DockClearance`、泊位锚点、靠泊航道与下船点。
- 每个存档槽的 `IslandMetadata/<islandId>.json` 独立于建筑文件，`IslandController.Metadata` 提供当前岛的数据。默认码头和放置顺序只保存节点 ID，移动后按当前场景解析位置。建筑保存后更新引用，读档时再核对。删除首个码头后顺延。未完工、泊位被阻挡或水深不足的码头临时跳过，没有可用码头时寻找近岸深水区，找不到则停留在外海。
- `ArrivalFlow` 在菜单阶段预备帆船，并用岛屿的 GoodWater 海面预渲染一帧。预备海面只在菜单背后使用。点击后先绑定目标岛屿的真实海面和天空，再渲染首帧航行画面。全程不叠加截图。菜单仍显示时异步读取一次布局，用码头存档和预制体泊位确定实际航线。航行期间复用布局生成建筑，碰撞体就绪后复核泊位。加载期间从右舷甲板斜看右前方海面，岛屿位于左侧。移动鼠标即可环视，靠近边界逐渐减速，反向移动立即响应。左转余量随画面宽高比收紧。进度条只表示基础加载进度。岛屿作用域打开后立即在右舷启用行走和自由视角，保留当前视线。YachtView 在玩家移动前推进剩余航程，靠泊时只停止船体。房屋几何继续分帧生成。离岛时随环境释放帆船。

## 原有独立沙盒入口

场景：`Assets/CoralBayNext/Scenes/CoralBayNext_Arrival.unity`

菜单：`Tools > Coral Bay Next > Open Arrival Flow`。这是独立场景，不修改 Build Settings 或全局 Play 入口。打开哪个场景，就运行哪个场景。

## 页面

1. 首页：继续编辑、选择岛屿、设置、退出和收入占位区。
2. 选岛：三座已拥有岛、三座未解锁岛，集团资金与收取区。
3. 选中岛屿：右侧详情、进入岛屿、收取和管理方案入口。
4. 岛内：顶部返回与状态栏、真实 IslandEnvironment 岛屿环境、底部建造 / Walk In / 灵感 / 方案工具栏。

“继续编辑”进入本次会话最后进入的岛，首次为蓝湾岛。已拥有岛可以进入，未解锁岛只显示价格。岛内返回选岛，再返回首页。设置与管理方案目前只弹出静态占位窗口；底部四个工具按钮和相机按钮无功能绑定。

## 编辑方式

所有页面、Image、文字和 Button 都保存在 `Arrival Canvas / Layout 1600x900` 下，按 `01 Home`、`02 Island selection`、`03 Selected island detail`、`04 Inside island` 命名。详情位于选岛页面内。编辑时可直接切换各页 Active 并调整 RectTransform，页面不在运行时生成。

按钮导航事件已序列化在 Inspector 的 On Click 中。`ArrivalFlow` 只处理显示状态、文本与本次会话的占位数字，并为已有 Text 指定中文系统字体。`ArrivalFlowSetup` 只在编辑器中生成场景，不参与运行时 UI 创建。

资金、收益、灵感数量和岛屿信息是按参考图填写的演示数据，暂未连接阶段 6 经营存档。收取按钮只改变当前会话数字；退出 Play 后恢复。首页与选岛界面仍用纯色 Image 占位，岛内改为真正的 3D 岛屿。没有进行截图检查。

## 岛屿环境与布局存档

场景只保留一台 `Main Camera`，以及不含岛屿模型的 `Island Content - loaded on entry` 容器。没有预放环境 prefab，也没有第二台背景或岛屿相机。UI 的位置不变。

每个岛通过 `ArrivalFlow / Islands / Definition` 引用各自的 `ArrivalIslandDefinition` 资产，配置独立的环境 prefab、布局 JSON、视角目标、距离和角度。配置位于 `Data/ArrivalIslands`，六座岛各有独立配置和空 JSON，互不共用存档。当前环境默认都引用用户提供的 `IslandEnvironment.prefab`，以后可逐岛替换成不同模型。

点击进入岛屿时才实例化选中配置的环境，并用 `LayoutStore` 解析该岛 JSON、由 `LayoutSceneView` 恢复建筑。返回时销毁环境和布局实例，不保留隐藏的岛屿模型。当前各岛 `nodes` 均为空，不生成建筑。提供的环境 prefab 未检查、剥离或改写。

不读取或覆盖已有经营存档，也不自动生成测试房屋。右键拖动可以旋转视角，滚轮缩放；底部工具仍无功能。此变更不修改全局 Play 启动场景或 Build Settings。

已完成一次页面跳转核对：首页 → 选岛 → 蓝湾岛详情 → 岛内 → 返回；继续编辑可直达上次岛屿，未解锁岛无法进入。四个底部工具按钮的持久事件数量均为 0。

不要重复调用 `ArrivalFlowSetup.Create()`，以免覆盖此场景 Canvas 的手工排版；日常使用 Open 菜单即可。新场景不得设置全局 Play 启动覆盖，也不得自动更改项目构建场景列表。
