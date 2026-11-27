# Walk In 互动测试场

在 Unity 菜单打开 **Coral Bay Next → Tests → Walk In Lab**，选择用例并启动。也可以直接打开 `WalkInLab.unity`，按 Play 进入自由观察。菜单和命令行通过 Play Mode Start Scene 启动，退出后回到原来的编辑场景。

## 用例与判定

| 用例 | 站点 | 通过条件 |
| --- | --- | --- |
| Observe | 全场 | 自由观察。保留自然选址、作息、同伴选择和家庭行为，手动停止。 |
| NpcFacility | Lounger、NetBed、Hammock、Swing、Slide、Ring、Float | 指定居民实际占用目标设施并释放。仅预订或经过设施不计。 |
| NpcThrow | Ball、TableBall | 指定居民拿起原有的球，然后同一个球由她投出并进入飞行状态。 |
| NpcPass | Ball、TableBall | 至少两人。有居民持球并出手，另一名居民在落地前接到该球；捡起落地球不会通过。 |
| NpcReturn | Ball、TableBall | 居民拾球并投出，活动结束后，球已脱手、结束飞行，并回到初始位置 0.4 米内。可用 1 名居民单独测试归还。 |
| PlayerFacility | 任一设施 | 玩家完成一次占用和释放。可手动操作，也可由测试调用 F 对应的确认动作。滑梯用例把角色放到入口，检测正式触发器是否启动滑行。 |
| PlayerThrow | Ball、TableBall | 玩家通过正常空手拾取和手持投掷操作，将同一个球抛出。 |

窗口可设置居民数（0–4）、岛上时间、种子、速度、超时、自动操作玩家和完成后自动退出。测玩家推荐 0 名居民，测互抛至少 2 名。小时用于真实的年龄和时间吸引力计算。默认户外设施在夜间仍有较低吸引力；区域自定义倍率为零时，要求 NPC 使用其中设施的测试可能超时。灯光和海面采用固定的测试布景。种子固定随机数起点；帧率、物理和异步导航仍可能让两次运行的细节不同。

定向用例等正式导航和居民就绪，再摆放参与者，将目标交给现有活动决策入口。互抛用例会让一名搭档在附近等待邀请，接受后恢复自主决策。邀约、跑位、投掷、接球均由正式游戏执行。要研究“居民自然情况下会不会选择这项活动”，请选择 Observe。

## 从命令行运行

使用 `NpcFacility` 或 `PlayerFacility` 测试 `FruitTray`、`DrinkTray` 时，测试会等到动作自行结束，并检查只移动了一份食物或饮料、送到了嘴边、最后回到原来的盘位。

保持该项目的 Unity 编辑器处于编辑模式。从仓库根目录运行以下命令。脚本等待测试结束和编辑场景恢复，输出一份 JSON。通过返回退出码 0，失败或中断返回非零。

```powershell
$lab = './Assets/CoralBayNext/Tests/WalkInLab/Tools/Run-WalkInLab.ps1'
& $lab -Case NpcPass -Station Ball -Residents 2 -Seed 41 -Speed 2
& $lab -Case InterruptFacility -Station Lounger -Residents 1
& $lab -Case InterruptFacility -Station Slide -Residents 1
& $lab -Case InterruptPair -Station TableBall -Residents 2
& $lab -Case InterruptHost -Station Ball -Residents 2
& $lab -Case NpcFacility -Station Slide -Residents 1
& $lab -Case PlayerThrow -Station TableBall -Residents 0
& $lab -Case NpcReturn -Station Ball -Residents 1 -Age Child -Timeout 115
```

C# 入口是 `CoralBayNext.Testing.WalkInLab`。在编辑模式调用 `Run(LabOptions)` 或 `Run("NpcFacility", "Swing", 1)`，返回本次运行 ID。运行中用 `Status()` 获取 JSON，用 `Stop()` 提前结束。报告含用例参数、居民年龄和位置、当前物品、持球人、出手人、设施占用变化、模拟耗时和最近事件；退出后本次结果仍可读取。运行时异常和超时均会记录为失败。命令行传递的玩家用例在键鼠解码之后调用正式交互入口，可在 Game 视图失焦时运行；窗口中关闭“自动操作玩家”即可自己操作。

## 增加一个测试站

运行中还可从 C# 调用 `Ready`、`Player`、`Residents` 和 `Station<T>("站点名")`，取得当前场景中的正式组件。比如 `WalkInLab.Station<WalkBeachBall>("TableBall")` 返回桌上那颗球。用 `SetHour(21)` 可以观察同一批居民在新时段的下一次选择。第一名居民的年龄可通过窗口或 CLI 的 `-Age` 指定，测试使用已知的家庭编号，让正式生成器选择对应的人物和模型。

1. 在测试场景的 `Walk In Lab/Stations` 下创建以站点命名的空物体，放入正式物品预制体。在同一站点下增加名为 `Approach` 的子物体，放在玩家可接近、居民能寻路的位置。
2. 普通设施复用 `NpcFacility` 和 `PlayerFacility`，在窗口填新站点名即可；球类测试读取站点里的正式沙滩球组件。一个站点若有多个同类座位，默认测试层级中的第一个。新增独特玩法时，在本目录增加相应的可观察通过条件。
3. 只在本目录维护场地、设置、观察逻辑和 CLI。编辑器测试程序集单向引用游戏程序集。正式 API 可直接调用；正式启动流程使用的内部成员集中在 `Editor/LabGame.cs` 适配，成员改名时会报告具体名字。

场景包含干沙岸、斜坡、深水、住宅和真实物品预制体。测试使用专用背包偏好命名空间，奖励钱包使用 Unity 项目的 Temp 路径。场景里的 Play Mode 改动随退出丢弃。
