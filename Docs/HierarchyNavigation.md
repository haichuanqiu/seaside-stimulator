# 层级导航开发约定

ResortHierarchyNavigation 统一处理列表、场景拾取、面包屑、返回与撤销恢复。

- 岛、区、房屋、物品、房屋室外及楼层的实际归属来自 SceneHierarchy 的 parent。
- 房屋室外/楼层节点通过 HouseScopeLocation 映射到专用编辑器位置；结构、体块、表面、门窗和航线继续使用专用导航位置，不各自创建另一棵归属树。
- CurrentEditorLocation 表示当前编辑位置；ParentEditorLocation 决定返回；顶部路径使用同一解析器。
- Item.owner 是几何兼容字段，不替代实际父节点。
- 关闭编辑器与返回父级分离，不能在关闭函数中擅自跳回全岛。
- 物品在场景编辑器中不可展开内部组成。
- 重新分配通过 ReparentGraphNode，保持世界位置并同步兼容字段。
- 撤销恢复使用稳定节点 ID，节点缺失时退到有效祖先，不持有旧 GameObject 作为返回目标。
- 曲线端点创建建筑继承曲线所属区或普通层级。

布局当前为版本 4。房屋范围节点迁移由 ResortHouseScopes 负责；版本号和兼容字段不能因 UI 调整随意删除。

专用编辑器入口注册于 SceneInteractionRegistry。后续功能接入统一导航，不再用最近房屋、当前视图或进入历史猜测父级。
