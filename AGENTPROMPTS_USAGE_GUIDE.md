# AgentPrompts 公共类使用指南

## 概述

已在 `AIDs.Shared.Configuration` 中创建了 `AgentPrompts` 静态类，用于管理 AI Agent 的系统提示词。这使得多个项目可以共享和重用相同的提示词定义。

## 文件位置

```
AIDs.Shared\Configuration\AgentPrompts.cs
```

## 主要特性

### 1. 三种预定义的提示词

#### ApiDocumentPreloadedPrompt（API 文档已预加载）
当 API 文档已经加载到系统中时使用。定义了一个严格的两步流程：
- **步骤1**：调用 `GenerateTestPlanOutline()` 生成测试计划大纲，展示为可读的表格格式
- **步骤2**：用户确认后，调用 `GenerateTestPlanFromOutline()` 生成完整的测试计划 JSON

**特点**：最优化的流程，提示词包含详细的禁止行为列表和正确示例。

```csharp
using AIDs.Shared.Configuration;

var systemPrompt = AgentPrompts.ApiDocumentPreloadedPrompt;
history.AddSystemMessage(systemPrompt);
```

#### GetApiSkillsPrompt(skillNames)（API Skills 可用）
当系统发现可用的 API Skills 时使用。定义了渐进式加载 API 文档的流程。

**参数**：
- `skillNames`: 逗号分隔的 Skill 名称（例如 "cloudcomputer-api, user-service"）

**返回**：包含该 Skills 列表的完整提示词

```csharp
using AIDs.Shared.Configuration;

var skillList = string.Join(", ", apiSkillNames);
var systemPrompt = AgentPrompts.GetApiSkillsPrompt(skillList);
history.AddSystemMessage(systemPrompt);
```

#### DefaultPrompt（默认提示词）
当 API 文档未加载且无 API Skills 时使用。提示用户需要先加载 API 文档。

```csharp
using AIDs.Shared.Configuration;

var systemPrompt = AgentPrompts.DefaultPrompt;
history.AddSystemMessage(systemPrompt);
```

### 2. GetSystemPrompt() 便利方法

根据条件自动返回适当的提示词：

```csharp
public static string GetSystemPrompt(bool isApiDocPreloaded, string? skillNames = null)
```

**参数**：
- `isApiDocPreloaded`: API 文档是否已预加载
- `skillNames`: 可用的 API Skills（逗号分隔），可选

**使用示例**：

```csharp
using AIDs.Shared.Configuration;

// 自动选择合适的提示词
string systemPrompt = AgentPrompts.GetSystemPrompt(
    isApiDocPreloaded: apiDocPlugin?.CurrentDocument != null,
    skillNames: hasApiSkill ? string.Join(", ", apiSkillNames) : null
);

history.AddSystemMessage(systemPrompt);
```

## 使用场景

### 场景 1: 在其他项目中使用

```csharp
// 在任何 .NET 项目中引用 AIDs.Shared
using AIDs.Shared.Configuration;

// 获取提示词
var prompt = AgentPrompts.ApiDocumentPreloadedPrompt;

// 或使用自动选择
var prompt = AgentPrompts.GetSystemPrompt(
    isApiDocPreloaded: true,
    skillNames: "api-service, user-service"
);
```

### 场景 2: 在 AI Agent 中使用

```csharp
using AIDs.Shared.Configuration;
using Microsoft.SemanticKernel.ChatCompletion;

var chatHistory = new ChatHistory();

// 根据条件选择合适的系统提示词
var systemPrompt = AgentPrompts.GetSystemPrompt(
    isApiDocPreloaded: hasApiDoc,
    skillNames: availableSkills
);

chatHistory.AddSystemMessage(systemPrompt);

// 后续对话...
```

### 场景 3: 扩展和自定义

可以继承或扩展 `AgentPrompts` 类来添加项目特定的提示词：

```csharp
public static class CustomAgentPrompts : AgentPrompts
{
    public static string MyCustomPrompt => @"
    自定义的提示词内容...
    ";

    public static string GetCustomPrompt(string projectName)
    {
        return $"项目 {projectName} 的专用提示词...";
    }
}
```

## 提示词内容概览

### ApiDocumentPreloadedPrompt 包含：

? 核心规则定义  
? 严格的两步流程  
? 禁止行为列表  
? 输出规则  
? 正确交互示例  

### GetApiSkillsPrompt() 包含：

? Skill 加载流程  
? 测试计划生成规则  
? 完整示例流程  
? 重要提示和最佳实践  

### DefaultPrompt 包含：

? API 文档加载方式  
? Skill 查询方法  
? 后续操作指引  

## 优势

| 优势 | 说明 |
|------|------|
| **集中管理** | 所有提示词定义在一个地方，易于维护和更新 |
| **代码复用** | 多个项目可以直接使用，无需重复编写 |
| **版本一致** | 确保所有项目使用相同的 Agent 行为定义 |
| **易于测试** | 可以轻松测试不同的提示词变体 |
| **清晰的结构** | 提示词按场景组织，易于理解和选择 |
| **可扩展** | 易于添加新的提示词变体或自定义版本 |

## 更新提示词的方法

### 方法 1：直接编辑 AgentPrompts.cs

编辑 `AIDs.Shared\Configuration\AgentPrompts.cs` 中的相应属性。

### 方法 2：从配置文件加载

可以将提示词外部化到配置文件：

```csharp
public class ConfigurableAgentPrompts
{
    private readonly IConfiguration _config;
    
    public string ApiDocumentPreloadedPrompt =>
        _config["AgentPrompts:ApiDocumentPreloaded"];
}
```

### 方法 3：使用 AI 优化工具

可以创建工具来优化和验证提示词的有效性。

## 最佳实践

1. **保持提示词的一致性** - 所有版本的提示词应该遵循相同的模式和规则
2. **定期审查** - 定期检查提示词是否仍然有效
3. **版本控制** - 在修改提示词时添加清晰的注释说明变更原因
4. **A/B 测试** - 创建变体版本来测试不同的提示词效果
5. **文档化** - 为自定义提示词添加明确的文档说明其用途

## 相关文件

- `AIDs\Program.cs` - 主程序，展示了如何使用 AgentPrompts
- `AIDs.Shared\Configuration\AgentPrompts.cs` - AgentPrompts 类定义
- `AIDs.Shared\Configuration\AgentConfig.cs` - Agent 配置类

## 总结

AgentPrompts 提供了一个简单而强大的方式来管理 AI Agent 的系统提示词，使其可以在整个项目组中安全地共享和重用。
