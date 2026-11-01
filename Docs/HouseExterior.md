# 房屋室外与楼层

每栋房屋有一个室外节点，与一楼、二楼及屋顶层同级。楼层不再包含室内/室外分支。

预设的泳池、水滑梯、网床、日光躺椅、遮阳伞和房屋入口已分配至室外。房屋下的木平台仍是模型内的几何表面，通过室外专用入口编辑；它不是房间体块。

室外的父子归属保存于 SceneHierarchy。houseExterior 仅作旧数据导入与兼容标记。新组合预设使用 exteriorItemUids 指定初始室外成员，实例化后建立对应父子关系。

室外编辑框以所属房屋木平台为边界。室外移动和缩放作用于本房屋室外子树和木平台；楼层调整排除室外平台及室外物品，修改该层房间结构。重新分配归属不改变世界位置。

专用实现分别在 ResortHouseScopes、ResortHouseExterior、ResortStructure 和 ResortPositionHandles；归属修改统一经过 ReparentGraphNode。

本文描述当前代码设计，不表示已完成运行验收。
