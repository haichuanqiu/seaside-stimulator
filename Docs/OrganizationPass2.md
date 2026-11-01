# 第二轮项目整理

已完成以下整理，所有资源移动通过 Unity 编辑器执行，保留 GUID 和 meta，没有删除文件。

- 100 个游戏脚本和编辑器脚本按功能分组。游戏代码在 `Assets/Script/Runtime/`，分为 Core、Content、Persistence、Buildings、Geometry、Curves、Editing、Walk、Yacht、Presentation；编辑器检查在 `Assets/Script/Editor/Checks/`，工具在 `Assets/Script/Editor/Tools/`。ThirdParty 及许可证保留原有独立目录。
- 61 份独立网格中发现 28 份完全重复，合并后保留 33 份。共享模型放在 `Assets/Mesh/Shared/`；多余文件保留于 `Assets/Remove/Mesh/Duplicates/`。已核对 120 处资产网格绑定，更新了 56 处重复引用。
- 17 个材质、网格、纹理目录去掉已不适用的 `-data` 后缀；5 个搬空的网格目录移入 `Assets/Remove/Mesh/EmptyFolders/` 保留。
- `.gitignore` 增加 Unity / Visual Studio 自动生成的 `.slnx` 解决方案文件，保留本机文件，避免作为源内容提交。

逐文件移动清单见 [OrganizationPass2.tsv](OrganizationPass2.tsv)，重复网格与替代关系见 [MeshCleanup.tsv](MeshCleanup.tsv)。之前轮次的移动清单作为历史记录保留；当前路径以最新整理记录及 Unity 中显示为准。

检查范围包括正式内容索引、Unity 场景、渲染配置、输入配置、着色器及其递归依赖。没有发现其他明确闲置的正式内容资源；没有重复 GUID、缺失 meta 或孤立 meta；正式内容不依赖 Remove。网格与纹理的完整序列化数据签名在整理前后保持一致。

旧存档兼容规则、编辑器工具和检查代码继续保留。Library、Temp、Logs、UserSettings 等 Unity 自动生成目录保持原位并由版本控制忽略，不当作可随意搬移的源资源。
