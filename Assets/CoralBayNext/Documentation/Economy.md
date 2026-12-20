# 经济系统

经济系统以已保存的岛屿布局计算收入。建造价格在各物品 Definition 的 `constructionPrice` 配置，保存布局时结算；删除已付款建筑按当时实际支付价格退款，删除待建建筑不退款。既有布局中的旧物品不会追溯扣款，删除时也不会退还未记录的历史费用。房屋默认每分钟 100；栈道和滑梯默认 0。普通家具和房屋结构体块不产生收益。

余额不足的项目进入全岛共享的先进先出待建队列；队首资金不足时不跳过。新建特殊层级时，本体和新建子物品按各自定义的价格合计，作为一个项目一起付款和建造；未完成前编辑其子物品会更新同一个项目。已建成的特殊层级中新增物品则单独结算。领取收入和建筑删除退款后会自动检查队列，暂停建造时不自动付款，恢复时重新检查。待建物品仅在编辑器中可见，不参与正式画面、Walk In 或收益；父级待建时子节点也不可见。队列、已付价格和钱包写入集团经济存档。布局与经济交易使用恢复记录，启动时会恢复未完成的提交。

岛内的“+1000 测试”按钮由 `ConstructionTestMoneyButton` 独立实现，删除该按钮和脚本即可移除测试入口。默认房屋本体 100，房间体块及海上平台各 50，其他物品各用自身定义价格。

## 读取和领取

通过场景中的 `GlobalEconomyManager.Economy` 或 `ArrivalFlow.Economy` 获取 `EconomyManager`。全局经济管理器位于 `Global Managers/Economy Manager`，切换岛屿时保留。只有初始化成功后该属性才有值；初始化失败会记录错误，不覆盖原存档。

```csharp
EconomyManager economy = arrivalFlow.Economy;
if (economy != null)
{
    long balance = economy.Wallet;
    IslandEconomySnapshot island = economy.GetIsland(islandId);
    double incomePerMinute = island.IncomePerMinute;
    double unclaimed = island.Unclaimed;
    economy.Changed += RefreshDisplay;
    // 组件关闭或销毁时取消订阅：economy.Changed -= RefreshDisplay;
}
```

`GetIsland` 返回只读数值快照；找不到岛屿时返回零值，不会创建存档数据。需要实时更新时订阅 `Changed`，然后重新读取。领取使用 `economy.Collect(new[] { islandId }, DateTime.UtcNow)`；只能领取已拥有岛屿的收入，存档失败会回滚领取。时间推进和定期保存由 `GlobalEconomyManager` 驱动，调用方不应自行按帧结算。

## 增加一种赚钱的特殊设施

在设施的 `BuildingDefinition` 子类上声明可配置收益字段，并重写 `IncomePerMinute` 返回该值。对应特殊节点需要通过现有特殊建筑处理器提供 Definition ID。普通 `ItemNode` 和普通 `GroupNode` 不计收入。确保一个经营设施只由一个节点提供收益，避免把房屋和房间体块重复计入。

## 存档和时间

玩家钱包、每座岛屿的未领取金额、上次结算时间和上次保存的收益率保存在 `Application.persistentDataPath/CoralBayNext/Economy.json`。定义是共享配置，玩家余额不写回 Definition 资源。重启时先按上次保存的收益率计算离线收入，再读取当前布局和定义更新收益率；更改定义不会追溯改变过去的收入。收入的小数部分保留到下次领取。

经济存档当前为版本 1，临时文件写入后替换正式文件，并保留 `.bak`。存档读取或校验失败时禁止覆盖原文件。该系统以设备本地时钟计算离线时间，不提供防篡改或服务器权威结算。购岛会同时写入所有权和扣款。灵感首次发表会同时写入收入、曝光、预订和唯一凭据。开篇使用独立的 IslandCareer 存档槽。
## 规则与接入

- `Runtime/Simulation/ResortLedger.cs` 只处理数值、时间和队列。测试可以直接传入时间，不需要启动场景或读取系统时钟。
- `ConstructionPlanning.cs` 通过 `IConstructionLayout` 查询已校验的层级，顺序决定排队优先级。根节点的父 ID 返回 null。预览和提交共用 ApplyLayout，预览只复制施工队列，保留其他岛的排队优先级。
- `Runtime/Economy/ConstructionLayout.cs` 复用当前文档的节点索引，通过构造函数注入定义查询，每次规划中对同一个节点只解析一次。不要跨编辑保留该对象。
- `EconomyManager` 协调存档事务、定义、通知和场景。独立家具连续编辑时按财务版本复用 `PlacementBudget`。遇到待建、层级或超支时重新运行完整规划。
- `Runtime/Persistence/IslandEconomy.cs` 处理 Unity JSON 和文件读写。待建 UI 只读取显示摘要，在财务版本变化时刷新。离线收益和排队规则的回归测试放在 `Director/Tests/SimulationTests.cs`。
