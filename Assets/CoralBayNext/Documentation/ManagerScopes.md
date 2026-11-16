# 管理器作用域

当前 Arrival 场景的管理器按游戏会话和当前岛屿分组。这里的全局作用域指 Arrival 场景运行期间，不承诺跨 Unity 场景自动保留；未来切换 Unity 场景时需明确处理服务迁移或持久化。

## 全局 Managers

- `Global Managers/Economy Manager`：`GlobalEconomyManager` 持有集团钱包、各岛收益和结算。切换岛屿不会销毁或重置它。
- `Global Managers/Island Coordinator`：`IslandController` 负责对外的进入、切换、关闭与通知。最近访问岛屿的记录也在这里管理。
- `Arrival Canvas`：`ArrivalFlow` 负责首页、选岛和收入界面；它读取全局经济管理器，不拥有岛屿存档。

## 岛屿 Managers

- `Island Managers/Island Scope Coordinator`：`IslandScopeManager` 协调读取、注入和清理。
- `Island Managers/Building State Manager`：将读取到的布局注入建筑编辑器，关闭时清空会话。建筑编辑器与特殊建筑处理器放在 `Building Editor and Special Handlers`，因为它们使用同一对象上的组件协作。
- `Island Managers/Inspiration Manager`：接收当前岛的灵感进度；退出时清除进行中的拍摄、录制、玩家事件订阅及进度引用。
- `Island Managers/Walk In Manager`：进入 Walk In 时创建玩家；岛屿关闭通知会结束当前玩家体验。
- `Island Managers/Island World`：持有当前实例化的岛屿环境和建筑对象容器；关闭时销毁。
- 镜头 `IslandOrbitCamera` 和界面是场景组件，通过岛屿打开/关闭事件更新，不拥有岛屿存档。

## 进入、切换和失败

1. `IslandController.Open` 先关闭旧岛：通知观察者退出 Walk In，然后由作用域协调器清空灵感、建筑和环境。
2. 协调器从目标岛存档读取建筑和灵感数据，再创建目标环境并分别注入管理器。
3. 全部成功后发送 `IslandOpened`，镜头等观察者才开始使用新岛。
4. 读取或注入失败时不发送打开事件；已创建的目标岛状态会清理。旧岛已关闭，不会悄悄覆盖旧存档。

关闭岛屿不会自动保存编辑器中的未保存修改。用户应先用编辑器现有的保存功能提交布局。

## 添加岛屿级系统

将新系统的运行时对象放在 `Island Managers` 下，为它提供显式读取、初始化和清理方法；在 `IslandScopeManager` 中按依赖顺序读取并注入，清理时按相反顺序释放引用和事件。读取阶段不要修改其他管理器；清理应可重复执行，初始化失败后也能安全调用。不要在清理时删除岛屿存档或清空全局钱包。

场景安装工具位于 `Tools/Coral Bay Next/Configure Manager Scopes`。它配置当前场景中的各对象和引用；修改场景前应先保存其他正在进行的工作。
