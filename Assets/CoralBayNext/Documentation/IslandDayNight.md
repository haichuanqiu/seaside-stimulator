# 岛屿昼夜

`CoralBayNext_Arrival` 场景的 `Island Managers/Day Night Manager` 控制当前岛屿昼夜。`Hour` 是当前时间（0–24），`Real Minutes Per Day` 是现实中经过多少分钟算游戏一天，`Advance Time` 控制时间是否自动前进，`Sun Direction` 控制太阳运行方向。运行时可以调用 `SetHour(float)` 调整时间。默认从 9 点开始，一天持续 20 分钟。

`IslandScopeManager` 在岛屿载入时把环境交给管理器；关闭岛屿时恢复之前的天空、环境光、雾、太阳和水面全局参数。切换岛屿时保留当前时间，退出游戏后时间暂不保存。购买预览不启动昼夜系统。

沿用岛屿环境中已有的方向光，使用 `Assets/CoralBayNext/Shaders/ProceduralTropicalSky.shader` 根据太阳方向计算天空渐变、日落、太阳和星点，不使用天空贴图。默认天空参数可在 `Assets/CoralBayNext/Resources/CoralBayNext/IslandProceduralSky.mat` 中调整，也可在 `Day Night Manager` 的 `Sky Material` 字段指定其他材质；`Sky Exposure` 控制天空亮度。天空与光照使用相同的时间，太阳位置与白天方向光一致。环境光使用渐变色，无需每帧重新生成环境反射。

天空的暮色采用随视线高度变化的红、橙、金、青和蓝色带，并按朝向太阳的方向调节强度；`Sunset Full Angle` 和 `Sunset Fade Angle` 分别控制完整暖色范围和消失角度，默认 35° 和 100°。`Sunset Strength`、`Sunset Band Height` 和 `Twilight Persistence` 也可在天空材质中调整。`Night Brightness` 保留旧版参数尺度，默认 0.12。

夜晚用同一盏方向光提供蓝色月光，并用蓝色环境光保留建筑轮廓。`Daylight Intensity`、`Moonlight Intensity`、`Moonlight Color` 和 `Night Ambient Multiplier` 可在管理器中调整。海水在黄昏增加暖色反光，夜间保留青色；这是风格化近似，不是实时天空反射。

太阳沿连续的倾斜轨道运行，`Noon Sun Elevation` 控制中午太阳的最大高度，默认 48°；`Sun Direction` 控制中午太阳的水平朝向。天空、太阳光和水面高光共享方向，并用实际高度计算光照。两项目的 Volume 后处理设置相同，无需另外覆盖。

太阳直射强度随太阳高度平滑衰减，`Sun Color Gradient` 从左到右对应高太阳到低太阳。`Ambient Intensity By Elevation` 的横轴直接使用太阳高度角（-90° 到 90°）；三个环境光渐变的左端对应 -90°、右端对应 90°，可独立调节暮光和夜间环境色。
`Warm Light Start Elevation` 控制太阳从多高开始变暖，增大数值可让下午更早出现金色阳光。夜间环境倍率会在日出前淡出，避免放大地平线附近的暖色。

`Water Tint By Time` 中可分别调整清晨、正午和夜晚的水色倍率；白色为保持水材质的原色。下午到夜晚的水色按清晨到正午的过渡反向变化。管理器按岛内时间平滑插值，使用 MaterialPropertyBlock 只修改当前环境里的 Coastal Water 渲染器，不改共享材质或其他岛屿的配置。水体的深浅颜色和透明度依旧由原材质控制。

配合修改的 Shader：`Assets/scenePreview/IslandEnvironment/Shaders/CoastalWater.shader`、`Assets/scenePreview/IslandEnvironment/Shaders/SeaHorizonMist.shader`、`Assets/scenePreview/IslandEnvironment/Shaders/ShorelineFoam.shader`、`Assets/scenePreview/IslandEnvironment/Shaders/WaterContactFoam.shader`、`Assets/CoralBayNext/Shaders/ConicalPalmThatch.shader`、`Assets/CoralBayNext/Shaders/WeatheredRoofShingles.shader`。它们只在岛屿昼夜系统启用时读取 `_CoralBayDaylight`；关闭时恢复原有表现。
