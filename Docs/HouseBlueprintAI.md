# 房屋 AI 平面关系方案（version 2）

在已有房屋层级的「体块与屋顶 AI」或「隔墙 / 门窗 / 楼梯 / 洞口 AI」中，默认使用「平面关系方案」。保留原来的「零件坐标方案」和 version 1 JSON 导入；本层内饰继续沿用原协议。没有连接任何模型或新增常规手动编辑工具。

流程：选择允许修改的零件 → 描述需求并复制提示词 → 外部 AI 返回当前步骤完整 JSON → 粘贴 → 平面预览 / 校验 → 应用。也可使用「填入本地示例」检查流程，不调用 AI；示例只演示协议，不会分析玩家需求。预览不修改场景，应用继续使用已有撤销和布局恢复事务。

## 体块与屋顶

```json
{
  "version": 2,
  "stage": "shell",
  "floors": [{"id": 1, "roomHeight": 3.3}],
  "spaces": [
    {"id": "living", "name": "起居室", "floor": 1, "rect": [-5, -4, 6, 8]},
    {"id": "bedroom", "name": "卧室", "floor": 1, "rect": [1, -4, 4, 8]}
  ],
  "roofs": [{"id": "main", "covers": ["living", "bedroom"], "height": 1.8, "overhang": 0.4}]
}
```

二维数组是房屋局部 `[x,z]`；rect 是 `[最小x,最小z,宽,深]`。游戏计算体块中心、楼层高度和原生 Storey ID。每个 space 在此步骤对应一个 RoomBlock。屋顶 covers 引用体块 ID，使用其外包矩形和最高顶面生成原生坡屋顶；L 形建议拆组。当前没有多边形轮廓或任意屋脊求解。

只选屋顶时，只返回 version、stage、roofs；只选体块时，只返回 version、stage、floors、spaces。保留稳定 ID 能让后续门窗关联继续使用。未勾选零件保留原样；删除有内容楼层的保护仍然有效。

## 硬装

```json
{
  "version": 2,
  "stage": "fixtures",
  "connections": [{"a": "living", "b": "bedroom", "kind": "door", "at": 0.5, "width": 1.1, "height": 2.2}],
  "openings": [
    {"id": "entry", "wall": "living:south", "kind": "door", "at": 0.5, "width": 1.1, "height": 2.2},
    {"id": "view", "wall": "bedroom:east", "kind": "window", "at": 0.5, "width": 2, "height": 1.4, "sill": 0.8}
  ],
  "stairs": [],
  "voids": []
}
```

可选 spaces 使用同样二维格式，仅划分功能区，不改房体；省略则沿用已有空间。房间体块本身是并集，不自带分隔墙。本方案在同层空间共享直边上生成独立实体隔墙：默认实墙，connections.kind=door 开门、open 移除整段、wall 保持实墙。重叠/分离空间没有共享边，不会凭空生成连接；提示并跳过。可切换坐标方案补充任意隔墙。

提示词提供只读 wallCatalog，外墙先按房体并集裁去消失的边。墙 ID 为 `体块id:west/east/south/north`，分裂墙段追加编号；内墙为 `shared:较小空间id~较大空间id`（字符排序）。门窗通过 wall ID 和 at=0~1 依附墙面，游戏计算三维位置、门洞和窗台，自动适配尺寸及边距。west/east 从南向北，south/north 从西向东。不存在的墙引用会报错；无需 AI 计算世界坐标或朝向。

楼梯格式：`{"id":"stairs-1","from":1,"to":2,"bottom":[0,-3],"top":[0,3],"width":1.2}`。落脚点为平台中心；游戏预留前后平台距离、计算朝向、层高、踏步、扶手和上层洞口。当前仅支持相邻层直梯。额外地板洞口使用 `{"id":"void-1","floor":2,"rect":[-1,-1,2,2]}`，普通地面不写入 voids。

沿用数量、有限数值、正尺寸、ID 和楼层引用等基础检查；不检查承重、穿模、悬空、碰撞、支持关系、最小坡度或全屋路径连通。自动适配和失效连接会显示可复制提示。错误修正包还包含当前空间和墙段目录。

## 原生数据和后续修改

HouseBlueprintProtocol 是关系方案到 HouseAiPlan 的转换器，复用 HouseAiProtocol 的数字/列表校验和现有编译应用流程。没有新建平行的场景系统、工具注册框架或 AI 服务层。生成物仍为 RoomBlock / Storey / InteriorWallData / WindowOpening 和原有楼梯、负空间、屋顶资产，能继续在已有编辑器里手动编辑。

逻辑空间、屋顶覆盖组、硬装关系方案和已应用硬装指纹随 Item 保存。后续用关系方案修改体块时，未手动修改的关系硬装会按新墙面和层高重新计算；消失的引用提示并跳过。如果原生硬装已有手动修改，则保留现状并解除旧关系方案，避免覆盖玩家的手工结果。旧坐标体块方案清除过期关联；只修改屋顶不会重新绑定硬装。家具保持原有随楼层平移的行为。

## 本地验证

在 Play 模式运行 `Tests/HouseBlueprintSmoke.cs`：验证二维转换、共享隔墙、开门/开放连接、墙面适配、引用错误、原生楼层/屋顶/楼梯、存档恢复、关联更新和手工结果保护；测试结束恢复原场景。旧版回归使用 HouseAiPartsSmoke、HouseAiSmoke、InteriorWallSmoke、HouseAiFeedbackSmoke。

`Tests/HouseBlueprintPreview.cs` 临时应用示例并打开平面预览，用于截图；停止 Play 模式恢复测试前场景，不保存布局。本次未进行真实模型质量评测。
