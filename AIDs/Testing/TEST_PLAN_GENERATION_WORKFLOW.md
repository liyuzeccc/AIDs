# 测试计划生成工作流程 v3

## 概述

本文档描述了优化后的测试计划生成流程，核心目标是：
- **确保生成的 JSON 与 API 文档保持一致**
- **减少 Token 消耗**
- **支持用户确认和修改**

---

## 流程架构图

```text
┌─────────────────────────────────────────────────────────────────────────────┐
│                     测试计划生成流程 v3（含用户确认）                         │
├─────────────────────────────────────────────────────────────────────────────┤
│                                                                             │
│  ┌─────────────────────────────────────────────────────────────────────┐   │
│  │  阶段1: LLM 生成测试计划大纲                                         │   │
│  │                                                                     │   │
│  │  输入: 用户需求 + API 端点列表 + MCP 服务列表                          │   │
│  │  输出: 可读的测试计划大纲（供用户确认）                                 │   │
│  └─────────────────────────────────────────────────────────────────────┘   │
│                                 │                                           │
│                                 ▼                                           │
│  ┌─────────────────────────────────────────────────────────────────────┐   │
│  │  ?? 用户确认点                                                      │   │
│  │                                                                     │   │
│  │  ? 确认 → 继续生成详细测试计划                                       │   │
│  │  ? 修改 → 告诉 AI 需要调整的地方                                     │   │
│  │  ? 取消 → 放弃本次生成                                              │   │
│  └─────────────────────────────────────────────────────────────────────┘   │
│                                 │                                           │
│                                 ▼ （用户确认后）                             │
│  ┌─────────────────────────────────────────────────────────────────────┐   │
│  │  阶段2: 确定性 Schema 提取（纯代码，无 LLM）                           │   │
│  │                                                                     │   │
│  │  - HTTP 步骤: 从 API 文档提取 requestBody/parameters                 │   │
│  │  - MCP 步骤: 从 MCP 服务获取工具参数 Schema                          │   │
│  └─────────────────────────────────────────────────────────────────────┘   │
│                                 │                                           │
│                                 ▼                                           │
│  ┌─────────────────────────────────────────────────────────────────────┐   │
│  │  阶段3: LLM 填充测试数据                                             │   │
│  │                                                                     │   │
│  │  根据 Schema 生成具体的测试数据值                                     │   │
│  └─────────────────────────────────────────────────────────────────────┘   │
│                                 │                                           │
│                                 ▼                                           │
│  ┌─────────────────────────────────────────────────────────────────────┐   │
│  │  阶段4: 确定性 JSON 组装（纯代码，无 LLM）                             │   │
│  │                                                                     │   │
│  │  组装符合 TestPlan/TestStep 模型的完整 JSON                           │   │
│  └─────────────────────────────────────────────────────────────────────┘   │
│                                                                             │
└─────────────────────────────────────────────────────────────────────────────┘
```

---

## 阶段详解

### 阶段1: LLM 生成测试计划大纲

#### 输入

| 输入项 | 内容 | Token 消耗 |
|-------|------|-----------|
| 用户需求 | 自然语言描述 | ~50-100 |
| API 端点列表 | Method + Path + Summary（简化版） | ~200-400 |
| MCP 服务列表 | 服务名 + 工具名列表 | ~50-100 |
| 澄清信息（可选） | 用户补充的信息 | ~50-100 |

#### 为什么需要 MCP 服务列表

| 场景 | 没有 MCP 信息 | 有 MCP 信息 |
|------|-------------|------------|
| 测试加密登录 | 缺失加密步骤 | 规划 MCP 加密 + HTTP 登录 |
| 测试签名验证 | 可能报错 | 插入 MCP 签名步骤 |
| 测试解密响应 | 无法处理 | 插入 MCP 解密步骤 |

#### 输出示例

```text
?? 测试计划大纲

根据您的需求「测试用户登录（密码需要加密）」，我规划了以下测试步骤：

┌────┬──────────────────┬─────────────────────┬───────────────────────┐
│ #  │ 步骤描述          │ 类型/接口            │ 说明                   │
├────┼──────────────────┼─────────────────────┼───────────────────────┤
│ 1  │ 加密登录密码       │ ?? MCP: Crypto      │ 调用 encrypt 工具      │
│ 2  │ 用户登录          │ ?? POST /api/login  │ 使用加密后的密码        │
│ 3  │ 解密响应数据       │ ?? MCP: Crypto      │ 调用 decrypt 工具      │
└────┴──────────────────┴─────────────────────┴───────────────────────┘

变量传递：
  步骤1 → 步骤2：encryptedPassword
  步骤2 → 步骤3：encryptedData

? 请确认或修改...
```

---

### 用户确认点

#### 用户可执行的操作

| 操作 | 说明 | 后续流程 |
|------|------|---------|
| **确认** | 大纲正确，继续生成 | 进入阶段2 |
| **修改** | 需要调整步骤 | AI 更新大纲，重新确认 |
| **取消** | 放弃本次生成 | 流程终止 |

#### 为什么需要用户确认

| 问题场景 | 没有确认的后果 | 有确认的好处 |
|---------|--------------|------------|
| 选错接口 | 生成完才发现，浪费 Token | 早发现早纠正 |
| 漏选接口 | 测试覆盖不全 | 用户可以补充 |
| 顺序错误 | 执行时失败 | 用户可以调整 |
| 理解偏差 | AI 误解需求 | 用户确认理解正确 |

---

### 阶段2: 确定性 Schema 提取

#### 特点

- **纯代码执行，不调用 LLM**
- **零 Token 消耗**
- **100% 准确**（直接从源数据提取）

#### 处理逻辑

```csharp
foreach (step in confirmedOutline)
{
    if (step.Type == "http")
    {
        // 从 API 文档中按 Path + Method 查找端点
        var endpoint = apiDoc.Endpoints
            .First(e => e.Path == step.Path && e.Method == step.Method);
        
        step.Schema = new {
            parameters = endpoint.Parameters,
            requestBody = endpoint.RequestBodySchema,
            responseSchema = endpoint.ResponseSchema
        };
    }
    else if (step.Type == "mcp")
    {
        // 从 MCP 服务获取工具 Schema
        var mcpClient = mcpResolver.GetClient(step.ServiceName);
        var toolSchema = mcpClient.GetToolSchema(step.ToolName);
        
        step.Schema = toolSchema;
    }
}
```

#### Schema 提取规则

##### HTTP 端点

| 字段来源 | API 文档路径 | 说明 |
|---------|-------------|------|
| 请求参数 | `endpoints[].parameters` | 保留 name/type/required/in |
| 请求体结构 | `endpoints[].requestBodySchema._schema` | 完整复制 |
| 请求体示例 | `endpoints[].requestBodySchema._example` | 测试数据参考 |
| 响应结构 | `endpoints[].responseSchema._schema` | 变量提取验证 |

##### MCP 工具

| 字段来源 | MCP 协议接口 | 说明 |
|---------|-------------|------|
| 工具列表 | `tools/list` | 获取所有工具 |
| 输入参数 | `tool.inputSchema` | JSON Schema 格式 |
| 工具描述 | `tool.description` | LLM 理解用途 |

#### 一致性保障措施

| 保障措施 | 说明 |
|---------|------|
| 单一数据源 | Schema 只从 API 文档/MCP 协议获取 |
| 精确匹配 | 使用 Path + Method 组合匹配 |
| 完整复制 | 不简化、不转换原始 Schema |
| 存在性验证 | 端点/工具不存在时立即失败 |
| 路径验证 | 检查变量提取路径在响应 Schema 中有效 |

#### 验证检查点

1. **端点存在性验证**：确保 API 文档中存在该端点
2. **MCP 工具存在性验证**：确保 MCP 服务中存在该工具
3. **Schema 完整性验证**：POST/PUT 必须有请求体定义
4. **变量提取路径验证**：jsonPath 在响应 Schema 中有效

#### 异常处理

| 异常情况 | 处理方式 |
|---------|---------|
| 端点不存在 | ? 直接报错，要求用户修正大纲 |
| MCP 服务未注册 | ? 直接报错，提示添加 MCP 服务 |
| MCP 工具不存在 | ? 直接报错，列出可用工具供选择 |
| Schema 为空 | ?? 警告，继续执行 |
| 响应 Schema 缺失 | ?? 警告，变量提取可能失败 |

---

### 阶段3: LLM 填充测试数据

#### 输入

- 阶段2 提取的 Schema（仅选中端点的）
- 用户需求（上下文）
- 澄清信息（可选）

#### 输出

每个字段的具体测试值：

```json
{
  "steps": [
    {
      "stepNumber": 1,
      "testData": {
        "plainText": "myPassword123",
        "algorithm": "RSA"
      }
    },
    {
      "stepNumber": 2,
      "testData": {
        "username": "testuser",
        "password": "{{encryptedPassword}}"
      },
      "extractVars": [
        {"name": "token", "path": "data.token"}
      ]
    }
  ]
}
```

#### Token 消耗

~500-800（仅传选中端点的 Schema）

---

### 阶段4: 确定性 JSON 组装

#### 特点

- **纯代码执行，不调用 LLM**
- **严格按 TestPlan/TestStep 模型组装**
- **字段名 100% 准确**

#### 组装规则

| 步骤类型 | 关键字段 |
|---------|---------|
| HTTP | stepType="http", method, url, headers, requestBody |
| MCP | stepType="mcp", mcpServiceName, mcpToolName, mcpToolArguments |

#### 输出示例

```json
{
  "name": "测试计划 - 用户登录（密码加密）",
  "description": "测试用户登录，密码需要加密",
  "baseUrl": "https://api.example.com",
  "steps": [
    {
      "stepNumber": 1,
      "stepType": "mcp",
      "description": "加密登录密码",
      "mcpServiceName": "Crypto",
      "mcpToolName": "encrypt",
      "mcpToolArguments": {
        "plainText": "myPassword123",
        "algorithm": "RSA"
      },
      "variableExtractions": [
        {"variableName": "encryptedPassword", "jsonPath": "result"}
      ]
    },
    {
      "stepNumber": 2,
      "stepType": "http",
      "description": "用户登录",
      "method": "POST",
      "url": "/api/login",
      "requestBody": {
        "username": "testuser",
        "password": "{{encryptedPassword}}"
      },
      "assertion": {"expectedStatusCode": 200},
      "variableExtractions": [
        {"variableName": "token", "jsonPath": "data.token"}
      ]
    }
  ]
}
```

---

## Token 消耗对比

| 方案 | LLM 调用次数 | 预估 Token | 准确性 |
|------|-------------|-----------|--------|
| 原多阶段方案 | 3 + N（N=步骤数） | ~5000-8000 | 中等 |
| **优化方案 v3** | **2 次** | **~1000-1500** | **高** |

---

## 交互流程示例

### 正常流程

```text
用户: 测试用户登录后查询用户列表

AI: [阶段1 - 生成大纲] 
    ?? 测试计划大纲
    1. POST /api/login - 用户登录（提取 token）
    2. GET /api/users - 查询用户列表（使用 token）
    
    请确认或修改...

用户: 确认

AI: [阶段2-4 执行]
    ? 测试计划已生成，使用 save-plan 保存
```

### 用户修改流程

```text
用户: 测试用户登录后查询用户列表

AI: [阶段1 - 生成大纲]
    ?? 测试计划大纲
    1. POST /api/login - 用户登录
    2. GET /api/users - 查询用户列表
    
    请确认或修改...

用户: 还需要测试删除用户

AI: [更新大纲]
    ?? 更新后的测试计划大纲
    1. POST /api/login - 用户登录
    2. GET /api/users - 查询用户列表
    3. DELETE /api/users/{id} - 删除用户
    
    请确认或继续修改...

用户: 确认

AI: [阶段2-4 执行]
    ? 测试计划已生成
```

---

## 关键设计原则

1. **数据源唯一性**：Schema 只从 API 文档/MCP 协议获取，禁止 LLM 编造
2. **用户参与感**：大纲确认让用户感觉在"指导" AI
3. **早期验证**：在阶段2验证端点/工具存在性，避免后期失败
4. **Token 优化**：阶段2、阶段4 不消耗 Token
5. **可追溯性**：每个字段都能追溯到 API 文档或 MCP 定义

---

## 相关文件

- `TestPlannerPlugin.cs` - 测试计划生成插件
- `ApiDocumentPlugin.cs` - API 文档解析插件
- `TestModels.cs` - TestPlan/TestStep 模型定义
- `TOKEN_MANAGEMENT.md` - Token 管理指南
