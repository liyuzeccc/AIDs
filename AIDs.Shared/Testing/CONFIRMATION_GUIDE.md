# API 测试 Agent - 确认机制说明

## ?? 三重保护机制

### 1?? **System Message 约束**
- 明确禁止在用户确认前调用执行函数
- 使用分步指令，要求等待用户输入
- 添加 Stop Sequences 防止继续生成

### 2?? **主循环状态检查**
```csharp
var conversationState = new ConversationState();

// 检测用户确认指令
if (userInput == "1" || userInput == "确认")
{
    conversationState.UserConfirmed = true;
}

// 拦截未经确认的执行
if (!conversationState.UserConfirmed && content.Contains("开始执行"))
{
    Console.WriteLine("?? [系统拦截] 检测到未经确认的执行尝试！");
    break;
}
```

### 3?? **Plugin 层状态验证**
```csharp
public async Task<string> ExecuteTestPlan(string testPlanJson)
{
    var plan = JsonSerializer.Deserialize<TestPlan>(testPlanJson);
    
    if (plan.Status != TestPlanStatus.Confirmed)
    {
        return "?? 测试计划未经用户确认！";
    }
    
    // 执行测试...
}
```

---

## ?? 正确的工作流程

```
用户输入需求
    ↓
Agent 调用工具生成计划
    ↓
Agent 调用 DisplayTestPlanForConfirmation
    ↓
显示测试计划
    ↓
[Agent 停止输出，等待用户]
    ↓
用户输入 "1"
    ↓
[主循环检测到确认]
    ↓
Agent 调用 ConfirmTestPlan (修改 status → Confirmed)
    ↓
Agent 调用 ExecuteTestPlan (检查 status == Confirmed)
    ↓
执行测试
```

---

## ?? 测试场景

### ? 正常流程
```
用户> 测试登录功能
助手> [生成计划]
      ?? 测试计划：...
      请输入选项 (1/2/3):

用户> 1
助手> ? 用户已确认
      ?? 开始执行测试...
      [测试结果]
```

### ? 异常流程（被拦截）
```
用户> 测试登录功能
助手> [生成计划]
      ?? 测试计划：...
      开始执行测试...  ← 尝试未经确认执行

[系统拦截] ?? 检测到未经确认的执行尝试！
请先确认测试计划，输入 [1]确认
```

---

## ?? 调试技巧

### 查看调试日志
```
[调试] GenerateClarificationQuestions 被调用
[调试] GenerateTestPlan 被调用
[调试] ExecuteTestPlan 被调用
[调试] 测试计划状态: Draft  ← 如果是 Draft，会被拒绝
[调试] 测试计划状态: Confirmed  ← 只有这个才能执行
```

### 手动测试状态检查
```csharp
// 在 Program.cs 主循环中添加
if (userInput == "debug")
{
    Console.WriteLine($"HasPendingTestPlan: {conversationState.HasPendingTestPlan}");
    Console.WriteLine($"UserConfirmed: {conversationState.UserConfirmed}");
}
```

---

## ?? 进一步优化建议

如果 Agent 仍然绕过确认：

### 方案 A：完全禁用自动工具调用
```csharp
var agentSettings = new OpenAIPromptExecutionSettings
{
    // 改为手动模式，Agent 只能建议工具，不能自动调用
    ToolCallBehavior = ToolCallBehavior.EnableKernelFunctions
};
```

### 方案 B：使用 Function Calling 白名单
```csharp
// 只在确认前允许这些函数
var allowedFunctions = new[] 
{ 
    "GetCurrentDocument", 
    "GenerateClarificationQuestions",
    "GenerateTestPlan",
    "DisplayTestPlanForConfirmation"
};

// 用户确认后才添加
if (conversationState.UserConfirmed)
{
    allowedFunctions = allowedFunctions.Concat(new[] 
    { 
        "ConfirmTestPlan", 
        "ExecuteTestPlan" 
    }).ToArray();
}
```

### 方案 C：两阶段 Agent
```csharp
// 阶段1：规划 Agent（不能执行）
var plannerAgent = CreatePlannerAgent();

// 阶段2：执行 Agent（仅在确认后激活）
if (conversationState.UserConfirmed)
{
    var executorAgent = CreateExecutorAgent();
}
```

---

## ? 验证清单

- [ ] System Message 包含明确的禁止指令
- [ ] 主循环有状态检查和拦截逻辑
- [ ] ExecuteTestPlan 有 status 验证
- [ ] 调试日志正常输出
- [ ] 用户输入 "1" 后才开始执行
- [ ] 未确认时尝试执行会被拦截

---

现在重新运行测试，应该会严格等待用户确认！
