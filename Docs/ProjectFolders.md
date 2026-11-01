# 项目目录与资源维护

Assets 按资源类型组织：Script、Material、Mesh、Texture、Shader、Prefab、Data、Resources、Scenes、Settings、Input、Documentation 和 Remove。不要为一次功能添加平行的资源根目录。

Script 分为 Runtime（按功能）、Editor（Checks/Tools）、ThirdParty（依赖与许可证）。Docs 存放项目级开发约定；Assets/Documentation 存放与资产功能紧密相关的说明。

Resources/Resort 只保留需要按路径加载的内容索引和配置，其他资产通过索引引用。预设、初始场景、航线分别放 Data/Presets、Scenes、Routes，一份预设一个文件。

公共材质和网格放 Material/Shared、Mesh/Shared。合并重复资源前比较完整参数或网格内容并更新引用；不能只看名字和颜色。移动 Unity 资源需要保留 GUID 与 meta，优先使用 AssetDatabase 工具。

Remove 是用户待确认的资源归档，不自动删除。其脚本仍可能编译，资源仍可导入。未来清理前须确认正式内容、项目设置、动态加载和编辑器工具不依赖它。

保留以下清单，供追查原资源及人工确认归档是否可删：

- AssetMoves.tsv：原目录与现目录映射。
- AssetExtractions.tsv：内嵌资源拆分映射。
- MaterialCleanup.tsv、MeshCleanup.tsv：重复资源与保留资源映射。
- OrganizationPass2.tsv：第二次归档整理映射。

这些清单是追溯数据，不是当前资源总数或运行验证报告。Library、Temp、Logs、生成的 csproj/slnx 不手工维护，也不搬入 Assets。
