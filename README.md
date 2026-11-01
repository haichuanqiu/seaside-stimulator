# 珊瑚湾 / Coral Atelier

Unity 海岛场景编辑与漫游项目。正式场景：`Assets/Scenes/CoralAtelier.unity`。

## 内容与目录

- `Assets/Script/Runtime`：按功能组织的游戏代码；`Editor`：检查与工具；`ThirdParty`：第三方源码及许可证。
- `Assets/Data`：独立预设 JSON、初始场景和默认航线。
- `Assets/Prefab`、`Material`、`Mesh`、`Texture`、`Shader`：按资源类型保存。
- `Assets/Resources/Resort`：运行时加载的内容索引与配置。
- `Assets/Scenes`、`Settings`、`Input`：场景、渲染和输入配置。
- `Assets/Remove`：待人工确认的归档，不是已删除内容；其中脚本仍可能参与 Unity 编译。
- `Docs`：开发文档。

初始场景从 `Assets/Data/Scenes/InitialScene.json` 加载。默认区放栈道和别墅，沙滩区放椅子、伞和椰子树，港口区放码头及船。游戏内“保存布局”写入用户目录，不自动覆盖项目初始场景。

## 开发说明

- [当前架构](Docs/Architecture.md)
- [场景层级](Docs/SceneHierarchy.md)
- [房屋室外与楼层](Docs/HouseExterior.md)
- [界面职责](Docs/EditorUI.md)
- [预设和场景内容](Docs/ContentAssets.md)
- [目录与资源维护](Docs/ProjectFolders.md)
- [资源检查记录](Docs/ResourceAudit.md)

文档说明不能替代编译或运行验证。自动生成的工程文件、Library、Temp 和 Logs 不作为手工维护内容。
