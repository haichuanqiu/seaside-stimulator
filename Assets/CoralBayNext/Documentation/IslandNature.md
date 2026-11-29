# 岛屿地图与鱼群

每座岛屿的 `ArrivalIslandDefinition` 配置 `terrainFeatures`、`mapHalfSize` 和 `environmentPrefab`。Environment 包含海水、海底、岛屿和鱼群配置：其中 `Fish Schools` 的子物体带 `NatureDiscoveryPoint`，位置是鱼群中心；组件可设置稳定 ID、名称、鱼模型、数量、大小、鱼群范围和发现距离。不要随意修改已经发布的发现点 ID，否则旧发现记录无法对应。鱼群当前由固定排列的模型组成，不移动。

棕榈岛、礁石岛、海风岛和落日岛暂用邮戳小岛的 `PostmarkEnvironment.prefab`，各岛的布局和发现记录按岛屿 ID 独立保存。蓝湾岛和月牙岛使用各自的环境。旧岛的基础环境与变体存放在 `Assets/scenePreview/IslandEnvironment/`。在 Project 窗口双击它进入 Prefab 编辑模式，展开 `Fish Schools`，选择鱼群子物体后拖动位置，在 Inspector 的 `Nature Discovery Point` 里修改 `Radius`；Scene 窗口的绿色圆圈和地图上的圆圈表示同一个水平范围（Scene 窗口需开启 Gizmos），选中时黄色球表示观察距离。添加子物体并添加该组件可增加发现点，ID 在同一 Environment 内必须唯一。要让某座岛不同，复制整个 Environment Prefab，然后在 `Assets/CoralBayNext/Data/ArrivalIslands` 中选中对应岛屿，把其 `Environment Prefab` 改为新副本；也可以把同一 Environment 分配给多个岛屿。

Environment 根节点上的 `IslandEnvironmentManager` 汇总该环境中启用的鱼群。其他系统可通过 `IslandController.EnvironmentManager` 获取它，使用 `GetFishSchools()`、`FishSchoolsAt(worldPosition)` 或 `FishSchoolsAlong(start, end)` 查找全部鱼群、某点所在鱼群或与一段航线相交的鱼群；坐标均为世界坐标，航线检测使用水平圆形范围。

玩家在 Walk In 游泳时靠近鱼群，并让鱼群位于视野中、视线没有被碰撞体遮挡，持续观察约 1.2 秒即可发现。状态按岛屿 ID 保存在 `Application.persistentDataPath/CoralBayNext/Nature`，与建筑方案无关。存档读取失败时不会覆盖原文件。

游泳时右上角自动显示小地图，上岸后自动收起；小地图不会锁定玩家操作。俯视相机跟随玩家的位置，小地图保持北向上，玩家始终位于中央；可在场景的 `Island Map Controller` 的 `Island Map Panel` 组件中调整 `Mini Map Half Size`（画面覆盖高度的一半，世界单位）。Walk In 中按 Tab 切换大地图，岛内浏览模式可点击地图按钮。大地图由 `IslandUINavigation` 管理，支持拖动、滚轮缩放和点击标记。大小地图共用场景中的正交俯视相机及输出到 UI 的 RenderTexture，相机只在显示地图时启用；鱼模型放在 `NatureFish` 图层，地图相机不渲染该图层，避免从图像上暴露未知资源。未知点显示问号，发现后显示圆点。选岛详情的缩略图使用另一台俯视相机，不加载鱼群。

大小地图、按钮、玩家标记和 32 个发现点标记均在 Arrival 场景中配置；运行时只更新位置、文字和显示状态，不创建 UI 对象。若一座岛需要超过 32 个发现点，请在场景的地图组件中扩充对应标记数组。界面安装工具为 `Tools/Coral Bay Next/Configure Island Nature`。

自然资源按岛屿作用域管理：切岛时读取目标岛发现记录，从当前 Environment 中读取鱼群配置并创建鱼群；离岛时清理状态并销毁岛屿对象。Environment Prefab 只保存配置，不保存任何岛屿的发现状态；即使多个岛使用同一 Environment，发现进度也仍各自独立。
