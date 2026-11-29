# IslandEnvironment goodwater

直接打开同目录的 `IslandEnvironment goodwater.unity`，按 Play 查看动态水面。
`IslandEnvironment goodwater.prefab` 是原环境的独立副本，可拖进其他测试场景。预览场景没有加入 Build Settings，也没有替换游戏里原环境的引用。

## 本版内容

- 近岸用八组有各自来向、长度和周期的短涌浪。各段沿局部海岸斜向入射，着色器直接计算波面位移，外海逐渐过渡为轻微起伏。水面细节使用 320 个随机相位/波长成分预烘焙的宽频谱，三层不同尺度和方向叠加。
- RGBAHalf 波纹纹理储存斜率和二阶矩，10 级浮点 mip 链及各向异性采样过滤远景；未能分辨的波纹能量转入高光粗糙度，避免规则正弦细波造成的干涉条纹与摩尔纹。
- 水深吸收、浅水透底、屏幕空间折射和 Fresnel 反射。太阳高光由细浪上的碎闪和微弱的 GGX 底光组成。
- 此场景的全景天空按水面法线和观察方向取样，跟随天空材质的旋转、染色与曝光。露出水面的物体通过独立的 768px HDR 平面反射叠加到天空倒影上。
- 岸边碎泡沫、浅水焦散；近处密集、远处稀疏的单网格海面。
- 独立浅沙色海底材质替代副本中原先预涂的蓝色海底。保留陆地顶点色；水下有轻微沉积色变化，水体颜色来自实际世界空间光程吸收。
- `GoodWaterSurface.SampleHeight(worldPosition)` 提供近场波面高度采样，可供后续浮力接入。
- 角色和带刚体物品移动时留下衰减的尾波，细波法线与泡沫在像素着色器中计算。局部 GPU 水线图让浪拍到静止礁石或新放入的封闭、不透明网格时也能起沫；物体沿水线受浪无需碰撞体或专用脚本。

这版使用解析波形和局部交互涟漪。自动浮力和水下视角尚未接入。露出水面的物体倒影使用平均海平面近似。

## 调整

选中环境里的 `GoodWater Ocean`：

| 参数 | 作用 |
| --- | --- |
| Wave Scale | 浪高，默认 0.25，总振幅上限约 0.083 米 |
| Wave Speed | 波浪速度，默认 0.6 |
| Planar Reflection | 平面反射开关；关闭后使用环境反射探针，场景需提供有效探针 |
| Reflection Resolution | 反射清晰度与额外渲染成本，默认 768 |
| Follow Camera | 使密集网格跟随当前相机 |

调整 `GoodWater Lagoon.mat` 的 RGB absorption、Deep water scattering、Surface roughness、Wind ripple strength、Shore foam 可改变通透度、颜色、反光和泡沫。RGB absorption 是每米吸收系数，值越大，对应颜色衰减越快。Sky reflection saturation 控制天空倒影的饱和度；Sun glint strength 控制阳光高光。`GoodWater Pale Sand.mat` 调整水下沙底色，原地形材质完全保留。

`GoodWaterSpectrum.cs` 可通过 Tools / Good Water / Rebuild filtered wave spectrum 重建纹理。它是用于表面法线的预烘焙随机波谱，不是逐帧 FFT 波浪模拟。

远海调整参考原 `CoastalWater.shader` 的分距离处理思路，在新 Shader 中独立实现：35–220 米淡出细纹，最细两层更早淡出；规则几何波浪的着色在 60–320 米淡出。远景主要使用约 100–250 米尺度的连续噪声斜率和微弱反射明暗变化。消失的细纹能量转入高光粗糙度，避免淡出后突然变成镜面。近岸水色、透底和焦散不变。

材质 `Distant Ocean` 区域：`Fine ripple fade start/end` 控制细纹淡出距离；`Distant fine ripple remainder` 控制远处残留细纹（默认 0.025）；`Broad irregular wave slope` / `Broad wave scale` 控制宽缓波动；`Broad reflection variation` 控制大块反射明暗。`Far-ocean-before.png` 与 `Far-ocean-after.png` 为同一 Scene 视角的本轮前后对照。

约 10.3 万顶点 / 20.5 万三角形；开启反射会增加一次场景渲染。默认目标为桌面 URP；尚未验证移动设备、XR、多相机叠加或自定义 Renderer。正式帧率需要在实际游戏内容及目标显卡上测量。

## 隔离方式

新增运行时代码在 `GoodWater` 命名空间和独立程序集内，不引用原游戏程序集。只在挂载组件的场景启用，不设置全局 Shader 参数，不修改 URP 管线资产。相机深度/颜色纹理选项仅在渲染期间临时开启并恢复。辅助反射相机、纹理在禁用时释放。

副本删除原 Water 组，并关闭旧 Caustics Overlay；地形网格等资源保持只读引用，天空和沙底材质使用本文件夹的独立版本。`GoodWaterSeabed.shader` 由原地形 Shader 复制后独立修改，不会修改原 Shader。需要继续修改地形网格等共享资源时，应先另存副本。

水面对象应保持世界 Y 向上、缩放为 1，使用专用的 Water 层（默认第 4 层）；波浪计算采用世界米制。渲染相机需要 URP Additional Camera Data，预览场景已经配置。海面只支持从上方观看。

## 验证

在 Unity 6000.3.13f1 / URP 17.3.0 中编译并进入 Play Mode，检查俯视、斜视和接近水面的视角。Shader 无编译消息，Prefab 无缺失脚本；波面高度采样有限且在设定振幅内；组件禁用后没有遗留反射相机，原相机设置恢复。既有项目文件不作修改。

第二版验证：与第一版相同机位、相同逆光条件下截图对比，低视角移动相机检查；纹理最远 mip 平均斜率为零、斜率 RMS 约 0.12，有限数值检查通过。重新编译为 0 error / 0 warning，随后 Play Mode 无新增错误。截图 `GoodWater-before.png` / `GoodWater-after-same-angle.png` 是同机位对照；`GoodWater-preview.png` 是当前默认浅海视角。

原理参考：NVIDIA GPU Gems, [Effective Water Simulation from Physical Models](https://developer.nvidia.com/gpugems/gpugems/part-i-natural-effects/chapter-1-effective-water-simulation-physical-models)。代码为项目独立实现，没有引入第三方水体包。

过滤参考：[Olano & Baker, LEAN Mapping](https://userpages.cs.umbc.edu/olano/papers/lean/)。这里使用斜率二阶矩驱动 GGX 粗糙度的近似，并非完整 LEAN 各向异性 BRDF。
