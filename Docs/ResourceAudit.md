# 资源引用检查边界

最近一次静态 GUID 引用扫描未发现明确无入向引用的正式资源候选，也未发现正式资源或 ProjectSettings 引用 Remove 中的 GUID，因此未移动额外资源。

这不等同于 Unity 构建依赖分析，不能证明所有资产都在运行中使用。脚本、Resources、按名称加载的 Shader、编辑器工具、第三方资源及动态加载必须分别判断。

继续保留 Environment.prefab 中已隐藏的旧树装饰，以及仍有引用的 Sample/Mobile 命名配置，不能凭名称判断无用。Remove 中的材质与网格映射见 ProjectFolders.md 所列 TSV；用户确认前不删除归档资产。

后续资源清理应使用 Unity 资产工具确认依赖，保留 GUID，并实际验证需要的加载路径。当前未执行 Unity 编译或运行验证。
