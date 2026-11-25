# 首岛的环境参数

邮戳小岛使用 `Data/ArrivalIslands/postmark.asset` 和 `Prefabs/Environments/PostmarkEnvironment.prefab`。默认建筑布局为空，运行时还会加载玩家已建造的物品。

| 使用方 | 读取的环境 | 各自保留的数据 |
|---|---|---|
| 草叶（GoodWater/Island Meadow） | 岛屿风向、强度、速度，URP 主光 | 每簇朝向、摆幅、密度、高度和染色遮罩 |
| 草地底色（GoodWater/Meadow Ground） | 岛屿风驱动上层草纹轻摆，URP 光照 | 地表遮罩和颜色 |
| 后建茅草屋顶（ThatchRoof） | 与草叶相同的世界空间风，URP 光照 | 材质控制摆幅和响应速度；顶点权重控制根部固定、叶尖摆动 |
| 天空积云（ProceduralTropicalSky 的积云变体） | 岛屿风向、强度、速度，昼夜系统的云时钟和日照 | 云层移动基速、覆盖率、形状和演化周期 |
| 海面（GoodWater/Physical Lagoon） | 岛屿浪高、浪速倍率，昼夜照明和天空反射 | 海平面、浪型、海岸地形和接触波；渲染与 CPU 浮力采样使用相同的倍率 |
| 湿沙（GoodWater/Sandy Seabed） | 海平面、天空反射、光照、岸边湿度与泡沫历史 | 沙色、湿沙响应和足迹纹理 |
| 水下焦散（Seaside/Underwater Sand Caustics） | 主光方向、阴影和材质水位 | 浅水衰减、纹理尺度和动画；GoodWater 的动态焦散另从海面取得波形参数 |
| 岛上的普通 URP/Lit 物品 | URP 灯光、阴影和环境光 | 物品材质自身的颜色、纹理和粗糙度 |

## 调参和保存

在各岛的 `ArrivalIslandDefinition → Environment Settings` 设置初始值。风向是世界 X/Z 的二维方向。强度、速度和海浪两项均为倍率，1 表示沿用材质或海面组件的基准值。风强为 0 时草和屋顶停止风致摆动，积云停止平移。浪高为 0 时基础海浪归零，玩家仍可激起接触波。

运行时读取 `ArrivalIslandWorld.EnvironmentSettings`。修改副本后调用 `world.SetEnvironmentSettings(settings)`，保存成功后在当前岛上立即生效。覆盖值保存在当前存档槽的 `Environment/<islandId>.json`，首次进入取岛屿资源里的默认值。完成建筑编辑只复位临时交互，保留岛屿配置。

## 接入新物品

- Shader 引入 `Assets/CoralBayNext/Shaders/IslandWind.hlsl`，调用 `CoralWind(previewDirectionXZ)`。返回值的 XY 为风向，Z 为强度，W 为速度。将岛屿倍率乘上材质自身的响应。全局变量放在材质属性和 `UnityPerMaterial` 常量缓冲区之外。
- 需要 CPU 参数的物品可在预制体组件上实现 `IIslandEnvironmentConsumer.ApplyEnvironment`。建筑节点创建时会收到当前值；更改岛屿配置时，已有组件也收到新值。回调应能处理未激活的物品。
- 时间、太阳、月亮和天空照明继续由岛屿昼夜系统发布。湿痕、泡沫和接触波属于模拟历史，按已有世界生命周期复位。旧岛的 Coastal Water 使用浪高倍率控制视觉波纹，漫游的简化波高采样读取同一组倍率。
