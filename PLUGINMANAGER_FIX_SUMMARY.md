# PluginManager.cs 错误修复总结

## 修复的主要问题

### 1. **命名空间和接口冲突**
- **问题**：`IMcpClient` 和 `IMcpClientResolver` 同时存在于 `AIDs.Mcp` 和 `AIDs.Shared.Mcp` 两个命名空间
- **解决方案**：
  - 在 PluginManager.cs 中只导入共享库的接口：`using AIDs.Shared.Mcp;`
  - 对实现类使用完全限定名：`AIDs.Mcp.StdioMcpClient`、`AIDs.Mcp.InProcessMcpClient` 等
  - 在 Program.cs 中使用完全限定名：`new AIDs.Shared.Utilities.ConsoleLogger()`

### 2. **配置类不可用**
- **问题**：`AgentConfig`、`McpServiceConfig` 等类不在作用域内
- **解决方案**：添加 `using AIDs.Shared.Configuration;`

### 3. **Switch 表达式中的 Lambda 类型推断**
- **问题**：Switch 表达式中的 Lambda 表达式导致编译器类型推断失败
- **解决方案**：改用 if-else 语句使类型明确

### 4. **Foreach 中的析构变量类型推断**
- **问题**：`foreach (var (key, value) in dict)` 在某些情况下编译器无法推断类型
- **解决方案**：改为 `foreach (var header in config.Headers)` 并使用 `header.Key` 和 `header.Value`

### 5. **缺失的属性**
- **问题**：`CustomToolConfig` 缺少 `Method` 属性
- **解决方案**：在 AIDs.Shared\Configuration\Config.cs 中添加 `Method` 属性

## 修改的文件

### 核心修改

1. **AIDs\Plugins\Dynamic\PluginManager.cs** ?
   - 完全重写以使用共享库的接口
   - 使用完全限定名访问 AIDs.Mcp 中的实现类
   - 用 if-else 替换有问题的 switch 表达式中的 lambda

2. **AIDs\Program.cs** ?
   - 添加 `using AIDs.Shared.Configuration;`
   - 添加 `using AIDs.Shared.Utilities;`
   - 使用完全限定名创建 `ConsoleLogger`

3. **AIDs\Plugins\McpPlugin.cs** ?
   - 更新 using：`using AIDs.Shared.Mcp;`

4. **AIDs\Testing\Plugins\TestPlannerPlugin.cs** ?
   - 更新 using：`using AIDs.Shared.Mcp;`

5. **AIDs\Testing\Plugins\OptimizedTestPlannerPlugin.cs** ?
   - 更新 using：`using AIDs.Shared.Mcp;`

6. **AIDs\Mcp\StdioMcpClient.cs** ?
   - 更新 using 以引用共享库的接口

7. **AIDs\Mcp\InProcessMcpClient.cs** ?
   - 更新 using 以引用共享库的接口

8. **AIDs\Mcp\InProcessMcpServer.cs** ?
   - 更新 using 以引用共享库的协议模型

9. **AIDs.Shared\Configuration\Config.cs** ?
   - 添加 `Method` 属性到 `CustomToolConfig`

## 编译结果

? **编译成功**，所有错误已修复。

仅有几个警告（可选）：
- CS0618：已过时的接口使用（来自旧的兼容性代码）
- CS8619、CS8602、CS8604：可能的空引用（不影响编译）

## 向后兼容性

为了保证向后兼容性：
- `AIDs.Mcp.IMcpClient`、`AIDs.Mcp.IMcpClientResolver` 保持存在并标记为过时
- 通过 using 别名重新导出共享库中的类型
- 现有代码可以继续使用旧的命名空间，但建议迁移到 `AIDs.Shared.Mcp`

## 最佳实践建议

1. 优先使用 `AIDs.Shared.Mcp` 中的接口
2. 实现类（`StdioMcpClient` 等）保留在 `AIDs.Mcp` 中，使用完全限定名
3. 配置类统一从 `AIDs.Shared.Configuration` 导入
4. 工具类统一从 `AIDs.Shared.Utilities` 导入
