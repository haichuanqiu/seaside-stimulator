# Tidelight 开发约定

修改前先读同目录的 [ARCHITECTURE.md](ARCHITECTURE.md)。代码与资产更改留在 Tidelight 内，共用美术资源按只读处理。

- 场景常驻功能使用独立的 MonoBehaviour。脚本与组件同名，放在 Runtime 下对应功能目录，在 MoonIsland 场景或所属 prefab 上配置。不要给 IslandPlay 加总 Update、LateUpdate 或统一派发 Tick 的管理器。不要新增 IslandPlay 的 partial 文件。
- 动作锁只管理角色输入和交互。不要通过停止场景组件、关闭渲染、修改全局时间或跳过其他系统来实现。新增暂停规则时更新文档里的状态表。
- 固定界面在 UIDocument 引用的 UXML 和 USS 中编辑。可复用的世界物体用 prefab。动态列表按数据绑定，避免反复生成固定控件。新文案进 Words.json。
- 变更序列化字段、物品 ID、脚本路径或场景组件时保留原有存档和 .meta 引用。场景生成入口在 Editor/MakeIsland.cs。重建场景会覆盖手工配置，未经需要不要运行。
- 交付前按 ARCHITECTURE.md 选择相关核对项。遵循用户对测试范围的要求，明确区分编译、运行和未验证的部分。
