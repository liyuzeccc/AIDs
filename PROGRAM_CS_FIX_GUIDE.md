# AIDs\Program.cs 修复说明

## 问题诊断

Program.cs 存在两个关键问题：

### 1. 命名空间结构不清楚
当前有大量编译错误，表明以下命名空间找不到：
- `AIDs.Shared.Agents` - VisionAgent, AgentConfig等
- `AIDs.Shared.Testing.*` - 测试相关类
- `AIDs.Utilities` - ProgramUtilities, TestPlanNormalizer等
- `AIDs.Shared.Utilities.ProgramUtilities` - ProgramUtilities

### 2. 可能的项目组织结构

根据错误分析，项目可能是以下结构之一：

**方案A：所有内容都在主AIDs项目中**
```
using AIDs.Shared.Configuration;
using AIDs.Plugins.Dynamic;
using AIDs.Testing.Models;
using AIDs.Testing.Plugins;
using AIDs.Testing.Services;
using AIDs.Utilities;
using AIDs.Shared.Agents;
using AIDs.Shared.Utilities;
using AIDs.Shared.Mcp;
using static AIDs.Utilities.ProgramUtilities;
using static AIDs.Utilities.TestPlanNormalizer;
```

**方案B：Shared项目包含大多数代码**
```
using AIDs.Shared.Configuration;
using AIDs.Shared.Agents;
using AIDs.Shared.Utilities;
using AIDs.Shared.Plugins.Dynamic;
using AIDs.Shared.Testing.Models;
using AIDs.Shared.Testing.Plugins;
using AIDs.Shared.Testing.Services;
using static AIDs.Shared.Utilities.ProgramUtilities;
using static AIDs.Shared.Utilities.TestPlanNormalizer;
```

## 建议方案

### 方案1：检查项目文件

1. 打开 `AIDs.sln` 查看项目结构
2. 检查 `AIDs.csproj` 和 `AIDs.Shared.csproj` 的项目引用
3. 确认哪些类在哪个项目中

### 方案2：搜索类定义

运行以下命令找出问题：

```bash
# 查找 VisionAgent 定义位置
find . -name "*.cs" -type f -exec grep -l "class VisionAgent" {} \;

# 查找 ProgramUtilities 定义位置
find . -name "*.cs" -type f -exec grep -l "class ProgramUtilities" {} \;

# 查找 TestPlanNormalizer 定义位置
find . -name "*.cs" -type f -exec grep -l "class TestPlanNormalizer" {} \;
```

### 方案3：根据找到的结果更新 using 语句

一旦确认了类的位置，更新 using 语句：

#### 如果 VisionAgent 在 AIDs.Shared.Agents：
```csharp
using AIDs.Shared.Agents;
using AIDs.Shared.Configuration;
using AIDs.Shared.Utilities;
using AIDs.Shared.Plugins.Dynamic;
using AIDs.Shared.Testing.Models;
using AIDs.Shared.Testing.Plugins;
using AIDs.Shared.Testing.Services;
```

#### 如果 ProgramUtilities 在 AIDs.Shared.Utilities：
```csharp
using static AIDs.Shared.Utilities.ProgramUtilities;
using static AIDs.Shared.Utilities.TestPlanNormalizer;
```

## 编译错误分类

| 错误类型 | 示例 | 可能原因 |
|---------|------|---------|
| CS0234 | `命名空间"AIDs"中不存在...Utilities` | 命名空间路径错误或项目引用缺失 |
| CS0246 | `未能找到类型或命名空间名"VisionAgent"` | using 语句缺失或命名空间路径错误 |
| CS0103 | `当前上下文中不存在名称"ProgramUtilities"` | 缺少 `using static` 或类名空间错误 |
| CS8130 | `无法推断隐式类型...析构变量` | 缺少类型信息，需要显式类型或 using |
| CS1929 | `int不包含Contains的定义` | 类型推断错误，需要检查变量类型 |

## 快速修复步骤

1. **列出所有项目**
   - 检查 AIDs.sln 中有哪些项目
   - 确认 AIDs.Shared 项目的存在

2. **检查项目引用**
   - AIDs 项目是否引用了 AIDs.Shared？
   - 是否有循环引用？

3. **搜索类定义位置**
   - VisionAgent → 应该在 AIDs.Shared.Agents
   - ProgramUtilities → 应该在 AIDs.Shared.Utilities
   - TestPlanNormalizer → 应该在 AIDs.Shared.Utilities 或 AIDs.Utilities

4. **更新 Program.cs**
   - 根据实际位置更新所有 using 语句
   - 确保使用 `using static` 导入静态方法

## 根本原因分析

从之前的工作日志看，这些类应该：
- ? VisionAgent → AIDs.Shared.Agents（已迁移）
- ? AgentConfig → AIDs.Shared.Configuration（已迁移）
- ? ConsoleLogger → AIDs.Shared.Utilities（已迁移）
- ? ProgramUtilities → AIDs.Shared.Utilities（应该迁移）
- ? TestPlanNormalizer → 可能在 AIDs.Utilities 或 AIDs.Shared.Utilities

## 验证步骤

完成修复后，执行：

```bash
# 清理构建
dotnet clean

# 恢复包
dotnet restore

# 重新构建
dotnet build

# 运行程序
dotnet run
```

## 相关文件

- `AIDs.sln` - 解决方案文件，包含所有项目
- `AIDs.csproj` - 主项目文件
- `AIDs.Shared.csproj` - 共享库项目文件
- `/SHARED_PROJECT_SUMMARY.md` - 项目结构说明
