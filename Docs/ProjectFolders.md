# Unity 目录整理

正式内容按类型存放：

| 文件夹 | 内容 |
| --- | --- |
| `Assets/Script/` | 游戏脚本按功能放在 `Runtime/`；编辑器检查在 `Editor/Checks/`、工具在 `Editor/Tools/`；Clipper2 及许可证在 `ThirdParty/Clipper2/` |
| `Assets/Material/` | 独立 `.mat` 材质 |
| `Assets/Prefab/` | 场景物品、建筑、环境及船和码头 Prefab |
| `Assets/Mesh/` | 独立网格 |
| `Assets/Texture/` | 纹理 |
| `Assets/Shader/` | 着色器 |
| `Assets/Data/Presets/` | 每个预设一份 JSON |
| `Assets/Data/Scenes/` | 初始场景 JSON |
| `Assets/Data/Routes/` | 航线 JSON |
| `Assets/Resources/Resort/` | 运行时加载的内容索引、游艇配置；两者引用上述文件 |
| `Assets/Scenes/` | Unity 场景 |
| `Assets/Settings/` | 渲染配置 |
| `Assets/Input/` | 输入配置 |
| `Assets/Documentation/` | 与资产关联的说明 |

277 个原来内嵌在资源包中的材质、网格、纹理已复制为独立资产，并更新所有正式资产引用。移动保留原有 GUID 和 meta；没有删除任何资源或脚本。旧的空目录也移入归档。

## 待人工确认的归档

`Assets/Remove/` 保留候选清理内容：

- `AssetBundles/`：拆分之前的 35 个资源包，保留原内嵌资源。
- `LegacyPalace/`：已被独立预设替代的旧行宫 Prefab 及其旧网格、材质、纹理。
- `Template/`：未使用的模板示例场景、Readme 及说明脚本 / 图标。
- `Screenshots/`：开发过程截图，当前游戏不引用。
- `Script/ResortVisualAssets.cs`：仅用于识别归档资源包的旧类型；与资源包一起保留，方便人工检查。
- `OldFolders/`：搬空后的原目录及目录 meta。

归档仍位于 Assets 内，因此说明脚本和旧资源包类型仍可被 Unity 导入或编译。它们没有被移除或禁用；正式内容对归档资源的依赖检查为零。请验证后再决定删除。

兼容旧存档的迁移脚本、编辑器检查工具、按 Shader 名称加载的着色器仍有用途，保留在正式目录。`SampleSceneProfile.asset` 虽然名称像示例，但仍有正式引用，保留在 Settings。

完整逐文件移动清单（含 GUID）见 [AssetMoves.tsv](AssetMoves.tsv)，资源包拆分清单见 [AssetExtractions.tsv](AssetExtractions.tsv)。这两份清单记录本次整理，今后新资源不自动加入。

## 验证

重新编译通过；正式内容没有指向 Remove 的依赖；全部移动文件 GUID 保持不变；正式 Prefab 没有缺失脚本或断开的序列化引用。运行场景后验证了 36 份独立预设、1417 处持久化网格引用、六次组合建筑实例、目录分类、布局保存读取、船舶保存 / 旧存档迁移，以及码头移动 / 旋转 / 缩放与泊位联动。

## 材质去重补充

材质已从 228 份归并为 36 份，192 份重复文件保留在 `Assets/Remove/Material/Duplicates/`。公共材质在 `Assets/Material/Shared/`，详细说明见 [MaterialCleanup.md](MaterialCleanup.md)。
