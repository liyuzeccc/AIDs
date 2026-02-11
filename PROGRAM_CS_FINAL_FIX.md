# Program.cs 修复说明 - 基于实际文件位置

## 根据开放文件列表分析

根据你开放的文件，以下是类的实际位置：

### AIDs.Shared 中的类
- ? AIDs.Shared\Utilities\ConsoleLogger.cs → 命名空间: `AIDs.Shared.Utilities`
- ? AIDs.Shared\Configuration\AgentConfig.cs → 命名空间: `AIDs.Shared.Configuration`
- ? AIDs.Shared\Utilities\ProgramUtilities.cs → 命名空间: `AIDs.Shared.Utilities`
- ? AIDs.Shared\Agents\VisionAgent.cs → 命名空间: `AIDs.Shared.Agents`
- ? AIDs.Shared\Utilities\TestPlanNormalizer.cs → 命名空间: `AIDs.Shared.Utilities`
- ? AIDs.Shared\Utilities\PlanExecution.cs → 命名空间: `AIDs.Shared.Utilities`
- ? AIDs.Shared\Plugins\Dynamic\PluginManager.cs → 命名空间: `AIDs.Shared.Plugins.Dynamic`
- ? AIDs.Shared\Testing\Models\TestModels.cs → 命名空间: `AIDs.Shared.Testing.Models`
- ? AIDs.Shared\Testing\Plugins\* → 命名空间: `AIDs.Shared.Testing.Plugins`
- ? AIDs.Shared\Configuration\AgentPrompts.cs → 命名空间: `AIDs.Shared.Configuration`
- ? AIDs.Shared\Mcp\* → 命名空间: `AIDs.Shared.Mcp`

### 推荐的完整 using 语句

```csharp
using AIDs.Shared.Configuration;
using AIDs.Shared.Agents;
using AIDs.Shared.Utilities;
using AIDs.Shared.Plugins.Dynamic;
using AIDs.Shared.Testing.Models;
using AIDs.Shared.Testing.Plugins;
using AIDs.Shared.Testing.Services;
using AIDs.Shared.Mcp;
using Grpc.Core;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.ChatCompletion;
using Microsoft.SemanticKernel.Connectors.OpenAI;
using Milvus.Client;
using OpenAI;
using System.ClientModel;
using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Serialization;
using static AIDs.Shared.Utilities.ProgramUtilities;
using static AIDs.Shared.Utilities.TestPlanNormalizer;
using static AIDs.Shared.Utilities.PlanExecution;
```

## 关键改正

1. **删除** `AIDs.Shared.Mcp.Protocol` - 不需要单独引用
2. **添加** `using static AIDs.Shared.Utilities.PlanExecution;` - 用于静态方法
3. **删除** `using AIDs.Shared.Testing.Services;` - 如果不存在，保留以防需要

## 编译错误分析

错误 **CS0234**: 命名空间路径错误
- 这通常意味着 AIDs.Shared 项目没有被正确引用
- 检查 AIDs.csproj 是否包含 ProjectReference 到 AIDs.Shared.csproj

错误 **CS0103**: 名称不存在  
- ProgramUtilities, PlanExecution 等没有被导入
- 需要检查 `using static` 语句

错误 **CS0246**: 类型未找到
- AgentConfig, VisionAgent 等类没有被导入
- 检查 using 语句是否正确

## 快速修复步骤

### 步骤1：验证项目引用
在 Visual Studio 中：
1. 右键点击 AIDs 项目 → 编辑项目文件
2. 检查是否有类似的行：
   ```xml
   <ProjectReference Include="..\AIDs.Shared\AIDs.Shared.csproj" />
   ```
3. 如果没有，添加它

### 步骤2：清理和重建
```bash
dotnet clean
dotnet build
```

### 步骤3：检查命名空间

如果仍然有错误，逐个检查：

```bash
# 查找 TestPlanNormalizer 的实际命名空间
grep -r "class TestPlanNormalizer" .

# 查找 PlanExecution 的实际命名空间  
grep -r "class PlanExecution" .

# 查找 TestExecutorPlugin 的实际命名空间
grep -r "class TestExecutorPlugin" .
```

## 缺失的 using 语句

根据编译错误，还需要添加：

```csharp
// 用于 TestExecutorPlugin 和 TestPlanStorageService
using AIDs.Shared.Testing.Services;  // 如果存在

// 用于 McpServiceConfig 和 McpServiceType
using AIDs.Shared.Configuration;  // 或 using AIDs.Shared.Mcp;

// 用于 ApiDocumentPlugin
using AIDs.Shared.Testing.Plugins;
```

## 关键文件检查清单

- [ ] ? AIDs.csproj 包含 AIDs.Shared.csproj 的项目引用
- [ ] ? Program.cs 使用了所有必要的 using 语句
- [ ] ? 没有拼写错误（例如 `startsWith` → `StartsWith`）
- [ ] ? 没有多余的或错误的命名空间前缀

## 如果问题仍然存在

1. 检查 AIDs.sln 是否包含 AIDs.Shared 项目
2. 运行 `dotnet sln list` 查看所有项目
3. 运行 `dotnet build --verbosity diagnostic` 获取详细错误信息
4. 检查 .gitignore 是否排除了某些项目

## 提供的准确命名空间

如果上述步骤都做了仍然失败，请逐个验证这些命名空间是否正确：

| 文件 | 确认的命名空间 |
|-----|-------------|
| ProgramUtilities.cs | AIDs.Shared.Utilities |
| TestPlanNormalizer.cs | AIDs.Shared.Utilities |
| PlanExecution.cs | AIDs.Shared.Utilities |
| PluginManager.cs | AIDs.Shared.Plugins.Dynamic |
| VisionAgent.cs | AIDs.Shared.Agents |
| AgentConfig.cs | AIDs.Shared.Configuration |
| AgentPrompts.cs | AIDs.Shared.Configuration |
| McpModels.cs | AIDs.Shared.Mcp.Protocol |
| ConsoleLogger.cs | AIDs.Shared.Utilities |

若还有疑问，请在 AIDs.Shared 中打开这些文件，查看它们声明的确切命名空间。
