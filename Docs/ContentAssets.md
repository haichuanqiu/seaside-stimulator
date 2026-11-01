# 预设与初始场景文件

内容现在从项目内的文件加载。代码负责实例化、编辑、几何计算、交互和存档，不再通过目录里的生成分支或 Demo 函数定义初始场景。

## 文件位置

| 内容 | 位置 |
| --- | --- |
| 每个物品 / 建筑预设的独立定义，共 36 份 | `Assets/Data/Presets/` |
| 对应的外形 Prefab | `Assets/Prefab/Resort/` |
| 初始场景布局、初始视角、环境参数、快捷栏 | `Assets/Data/Scenes/InitialScene.json` |
| 海岛、海面、植被、岩石和太阳 | `Assets/Prefab/Resort/Environment.prefab` |
| 远海环游航线预设 | `Assets/Data/Routes/OffshoreLoop.json` |
| 船与码头外形 | `Assets/Prefab/Yacht/` |
| 连接定义文件与外形资产的目录索引 | `Assets/Resources/Resort/ContentLibrary.asset` |

一份 JSON 只定义一个预设。文件名前的数字是永久物品 ID，例如 `00-水上别墅.json`、`17-双翼海景行宫（预设）.json`、`32-水屋·私人泳池与网床（预设）.json`。Prefab 负责外形，JSON 负责可编辑数据，两者由目录索引关联；网格、材质和纹理现已拆成独立文件，分别在 `Assets/Mesh/`、`Assets/Material/`、`Assets/Texture/`。旧 `-data.asset` 资源包已移入 `Assets/Remove/AssetBundles/` 保留。

## 如何修改

- 修改物品外形：在 Unity 中打开目录索引指向的 Prefab。墙体和曲线重建使用资产内的材质。
- 修改名称、分类、顺序、替换范围、默认尺寸和默认控制点：修改对应 JSON 的元数据与 `template`。
- 修改组合建筑：修改该预设 JSON 的 `composition.items`。其中的坐标是相对预设原点的坐标；放置时会为实例重新生成 ID 并重绑定归属关系。
- `rootVisualId` 指定组合建筑主体使用的外形。三套现有组合预设均使用文件中的组成列表加载。
- 修改初始场景：修改 `InitialScene.json` 的 `layout.items`；环境外形在 `Environment.prefab` 中编辑。初始视角、相机、海雾和漫游视角在 `settings` 中保存。
- 修改默认航线：编辑 `OffshoreLoop.json`。泊位、驾驶位和安全点分别是船 / 码头 Prefab 中的 `Berth`、`HelmStand`、`SafeSpawn`。

修改文件后重新运行游戏以读取最新内容。新增预设时复制一份定义文件，使用新的连续 ID，并在 `ContentLibrary.asset` 中关联该定义和对应 Prefab；不要重排或复用已有 ID。

## 与游戏存档的区别

项目中的预设和初始场景是源内容，可随项目一起备份。游戏内的「保存布局」仍将当前场景保存到用户目录的 `seaside-layout.json`，不会反过来改写预设文件。读取布局时恢复的是用户保存的场景。

存档版本 2 已区分正常文件加载和旧版布局迁移。旧版几何、栈道连接和入口坐标的兼容规则只作用于旧存档，不再作为初始内容的生成来源。墙体并集、负空间裁切、滑梯 / 栈道网格、拖动和角色移动等仍由通用算法根据数据计算。

## 验证

已验证 36 份独立定义、持久化外形资源、初始场景 53 个对象的恢复、三套组合建筑分别实例化两次时的 ID 独立性、预设源数据不被实例修改、保存读取不重复，以及建筑几何、目录、层级、行宫室内剖切、船舶存档、泊位绑定和驾驶位 / 落水返回。
