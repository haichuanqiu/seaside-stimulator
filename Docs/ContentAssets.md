# 预设与场景内容

| 内容 | 文件位置 |
| --- | --- |
| 物品定义（稳定 ID 0–35） | Assets/Data/Presets/*.json |
| 物品外形 | Assets/Prefab/Resort、Assets/Prefab/Yacht |
| 初始实例、层级及视角配置 | Assets/Data/Scenes/InitialScene.json |
| 海面、岛、岩石及太阳 | Assets/Prefab/Resort/Environment.prefab |
| 默认航线 | Assets/Data/Routes/OffshoreLoop.json |
| 定义与外形索引 | Assets/Resources/Resort/ContentLibrary.asset |

每份 JSON 定义一个预设。template 管理默认参数，composition.items 管理组合建筑局部数据，exteriorItemUids 指定组合中的初始室外物品；hierarchyInteraction 指定专用交互，rootVisualId 指定主体外形。放置组合时重新生成 UID 并绑定归属，不修改预设源数据。

修改初始内容需同时维护 layout.items 与 layout.hierarchy。当前初始场景包含默认区、沙滩和港口；19 棵椰子树已作为独立场景物品保存。环境预制体中的旧树装饰在加载时隐藏，避免重复显示；暂未从源预制体移除。

修改外形使用 Unity Prefab 编辑；重建墙体、曲线和负空间仍由代码算法执行。材质、网格与纹理保存为独立资产，由索引和预制体引用。

游戏内保存布局写入 Application.persistentDataPath 下的 seaside-layout.json，不修改项目初始场景；只有明确要求同步时才把存档内容导入项目。当前布局版本为 4，旧版本迁移逻辑保留。

新物品追加稳定 ID，不重排或复用旧 ID。在内容索引关联定义与外形，特殊行为通过 SceneInteractionRegistry 注册。
