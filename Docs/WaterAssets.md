# Water asset layout

- `Assets/Prefab/Resort/Environment.prefab`: island, ocean, shore rocks, foam and caustics manager.
- `Assets/Prefab/Resort/01-私人泳池.prefab`: standalone pool geometry and pool water volume.
- `Assets/scenePreview/IslandEnvironment/Shaders/CoastalWater.shader`: active sea/pool water shader.
- `Assets/scenePreview/IslandEnvironment/Shaders/ShorelineFoam.shader`: authored shoreline surf.
- `Assets/scenePreview/IslandEnvironment/Shaders/WaterContactFoam.shader`: object intersection foam.
- `Assets/scenePreview/IslandEnvironment/Shaders/UnderwaterSand.shader`: additive caustics overlay, not a replacement base material.
- `Assets/Material/Environment/Seaside_SimpleWater.mat`: sea material (historical name; now uses Coastal Water).
- `Assets/Material/Environment/PrivatePoolWater.mat`: independent pool tuning.
- `Assets/Script/Runtime/Content`: water queries, floating and caustics components.

## Archived assets

`Assets/Remove/LegacyWater` contains the replaced Lagoon shader/material. No external GUID references were found before archiving. `Assets/Remove/WaterScreenshots` contains visual iteration captures formerly in Assets/Temp. These are recoverable archives, not production authoring assets.

## Reference safety

ContentLibrary and YachtConfiguration are loaded through Resources. Prefabs, meshes and materials are also reached indirectly through these libraries and catalog definitions. A missing direct scene reference does not imply an unused asset. Editor tools may load assets by literal paths; preserve these paths unless updating their consumers together. Move Unity assets through AssetDatabase to preserve GUIDs.

Third-party Simple Water assets remain under IgniteCoders: the active material still uses a supplied normal texture. Keep the vendor package together rather than moving its internal files individually.
