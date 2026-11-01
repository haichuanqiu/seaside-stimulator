# 项目架构

当前运行时编辑器由 ResortEditor 的多个 partial 文件协作实现，没有额外的依赖注入或事件总线。

| 部分 | 位置与职责 |
| --- | --- |
| 内容定义 | Assets/Data/Presets：每个预设独立 JSON；Prefab、材质、网格分别按类型保存 |
| 初始场景 | Assets/Data/Scenes/InitialScene.json：实例、层级、航线与初始视角配置 |
| 运行时内容索引 | Assets/Resources/Resort：连接定义与外形资源 |
| 层级数据 | SceneHierarchy：ID、父子关系、节点类型及合法性 |
| 房屋范围 | ResortHouseScopes：实际室外/楼层节点，以及旧数据导入 |
| 编辑导航 | ResortHierarchyNavigation：选择、返回、面包屑与专用编辑器衔接 |
| 层级界面 | ResortHierarchyTree、ResortSceneHierarchyUI、ResortRegionNaming |
| 房屋几何 | Buildings：体块、楼层、门窗与结构编辑 |
| 保存读取 | ResortPersistence：布局快照、撤销、用户存档 |

场景归属以节点 parent 为准。Item.owner、storey 和旧室外标记仍用于几何和老存档兼容，不应单独作为跨房屋成员判断。交互中的重新分配统一调用 ReparentGraphNode。

物品 ID 0–35 保持稳定，新定义只能追加。初始内容由文件管理，几何算法和交互仍由代码实现。用户保存布局写入 persistentDataPath，不直接修改项目预设。

编辑器共享选择和工具状态的耦合仍然存在；当前不强行拆成多个组件。后续按具体需求拆分，避免为了抽象改变运行效果。

仍被编辑器检查或扩展机制使用的原始组合接口保留。旧数据兼容和动态加载接口不能仅凭场景未直接引用就删除。文档描述当前代码设计，不作为编译或运行验证结果。
