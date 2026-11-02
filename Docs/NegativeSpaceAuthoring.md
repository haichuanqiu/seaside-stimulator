# 编辑负空间

网床、地板空间、矩形泳池与弧形泳池的预设已配好 `Negative space trigger` 子节点。

1. 在 Prefab 模式或场景中选中该子节点。
2. 编辑 Collider 的 Center / Size，或点击 Unity 的 Edit Collider 拖动范围。也可移动、旋转、缩放子节点。
3. `NegativeSpaceSource.triggerVolume` 引用该 Collider，Collider 必须启用并勾选 Is Trigger。支持 Box、Sphere、Capsule。
4. `axis` 指定唯一贯穿方向。Trigger 在此方向的厚度只负责接触判断，接触后完全贯穿目标板材。

弧形泳池启用了 `preserveProfileOutline`：Box 调整原有弧形轮廓的包围范围，而非把洞改成矩形。其他不规则形状可沿用 Profile，并使用相同方式调整。

没有 Trigger 引用时仍使用原来的 Profile / contours 数据。禁用 Trigger 或取消 Is Trigger 会停用开洞并恢复目标。`excludedRoot` 用来保护泳池自己的池底和池壁。

新物品：添加 NegativeSpaceSource，将子节点 Collider 拖入 Trigger Volume，设置 Axis；或点击组件中的“按现有轮廓生成 Box Trigger”。生成的节点使用 Ignore Raycast 层，避免被当成可摆放的实体表面。
