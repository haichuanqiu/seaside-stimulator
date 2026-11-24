# Arrival 开篇

从 `Assets/CoralBayNext/Scenes/CoralBayNext_Arrival.unity` 进入 Play。开篇使用 `CoralBayNext/IslandCareer` 存档槽。来信、首次阅读手记和工具红点写入该槽的 `ArrivalChapter.json`。建筑、照片、灵感和钱包分别沿用自己的存储格式。

## 依赖和入口

场景的 Island Game Session 负责群岛地图、漫游、手记和发表结算。Global Managers 下的 Arrival Director 只控制来信、解锁和通知。关闭教程仍使用同一套界面和 IslandCareer 存档。

购岛通过 `EconomyManager.TryPurchase` 提交。照片通过已有的快门、复核和 PNG 保存流程提交。IslandGameSession 收到 `InspirationPanel.Submitted` 后才请求经济系统入账。钱包、岛屿曝光、预订人数和唯一发表凭据在同一次写入中提交。照片已保存但尚未结算时，下次登上首岛会补结。海图和手记的视图、建筑目录筛选及拍摄判定均位于 Runtime。

群岛海图由透视相机斜看同一张平面图。资金不足和进度受限的岛屿可以查看详情，购买按钮显示相应原因。登岛后直接进入第一人称，邮戳小岛的登陆点位于干沙滩。右上角随功能解锁显示快捷键。漫步中按 I 开关手记，B 进入建造，M 或 Tab 开关本岛地图。Esc 可以收起手记或地图并继续漫步。

## 内容配置

| 内容 | 位置 |
| --- | --- |
| 售价、坐标、海图标记半径、岛屿说明 | `Data/ArrivalIslands` 的岛屿资产 |
| 邮戳小岛环境 | `Prefabs/Environments/PostmarkEnvironment.prefab`，独立配置地形、植被、海水和昼夜 |
| 栈桥小屋的室外入口、入户门 | `Data/StarterCottageAssembly.json` |
| 灵感标题、描述、收入、曝光、预订 | `Data/Inspiration` |
| 取景条件 | `Runtime/UI/PostcardConditions.cs` 与 `Prefabs/Inspiration` 的条件面板 |
| 开篇顺序、工具解锁、限时购岛提示 | `Director/ArrivalDirector.cs` |

首张照片需要海上水屋和连岸栈道同框。木栈道可以从岸边铺出，再从末端选择连接小屋。第二组灵感可以任意顺序完成。拍伞时可在建造界面的时钟调到 17:30；海景窗要安装在室内楼层的墙面，从房间内透过窗洞看到海面。三张都发表后，购岛邀请持续十二秒，群岛海图也可以从本岛地图进入。

发表是本地经营模拟。照片保存在当前岛的 `InspirationPhotos` 目录，重复投稿可以保存新的取景，首次发表的经营奖励只结算一次。
