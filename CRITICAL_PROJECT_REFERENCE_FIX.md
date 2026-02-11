# ?? 关键问题：AIDs 项目缺少 AIDs.Shared 的项目引用

## 问题诊断

所有编译错误的根本原因：
```
CS0234: 命名空间"AIDs.Shared"中不存在类型或命名空间名"..."(是否缺少程序集引用?)
```

这表示 **AIDs 项目没有引用 AIDs.Shared 项目**。

## 解决方案

### 步骤 1：在 Visual Studio 中添加项目引用

1. **在 Solution Explorer 中右键点击 AIDs 项目**
2. **选择 "Add" → "Project Reference"**
3. **勾选 AIDs.Shared**
4. **点击 OK**

### 步骤 2：验证 AIDs.csproj 文件

编辑 `AIDs.csproj` 确保包含：

```xml
<ItemGroup>
  <ProjectReference Include="..\AIDs.Shared\AIDs.Shared.csproj" />
</ItemGroup>
```

### 步骤 3：重新加载项目

1. 右键点击 AIDs 项目
2. 选择 "Reload Project"
3. 或关闭解决方案再重新打开

### 步骤 4：清理和重建

```bash
cd F:\AI\AIDs\AIDs
dotnet clean
dotnet build
```

## 检查清单

- [ ] ? AIDs 项目在 Solution Explorer 中显示正确
- [ ] ? AIDs 项目右键 → 项目属性 → 引用中看到 AIDs.Shared
- [ ] ? AIDs.csproj 文件中有 `<ProjectReference Include="..." />`
- [ ] ? 运行 `dotnet build` 没有 CS0234 错误

## 如果仍然失败

### 检查解决方案结构
```bash
dotnet sln list
```

应该显示：
```
Project(s)
----------
AIDs\AIDs.csproj
AIDs.Shared\AIDs.Shared.csproj
...其他项目...
```

### 检查项目文件
```bash
# 查看 AIDs.csproj 内容
type AIDs\AIDs.csproj

# 查看 AIDs.Shared.csproj 内容  
type AIDs.Shared\AIDs.Shared.csproj
```

## Program.cs 的 Using 语句（已验证正确）

一旦项目引用正确，这些 using 语句应该有效：

```csharp
using AIDs.Shared.Configuration;
using AIDs.Shared.Agents;
using AIDs.Shared.Utilities;
using AIDs.Shared.Plugins.Dynamic;
using AIDs.Shared.Testing.Models;
using AIDs.Shared.Testing.Plugins;
using AIDs.Shared.Testing.Services;
using AIDs.Shared.Mcp;
using static AIDs.Shared.Utilities.ProgramUtilities;
using static AIDs.Shared.Utilities.TestPlanNormalizer;
using static AIDs.Shared.Utilities.PlanExecution;
```

## 完整的修复顺序

1. **添加项目引用** ← 这是关键
2. 保存 AIDs.csproj
3. 重新加载项目
4. Clean 解决方案
5. Build 解决方案
6. 如果仍有错误，检查 intellisense 是否更新

## 预期结果

修复后应该看到：
- ? 所有 CS0234 错误消失
- ? 所有 CS0103 错误消失
- ? 可能还有其他编译错误（如 CS1503 MilvusClient 参数类型），这些可以逐个修复

## 相关文件

- `AIDs\AIDs.csproj` - 主项目配置（需要添加 ProjectReference）
- `AIDs.Shared\AIDs.Shared.csproj` - 共享库配置
- `AIDs.sln` - 解决方案文件
