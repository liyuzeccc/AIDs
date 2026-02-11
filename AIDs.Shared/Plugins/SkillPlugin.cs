using Grpc.Core;
using Milvus.Client;
using Microsoft.SemanticKernel;
using System.ComponentModel;
using System.Text;
using System.Text.RegularExpressions;
using System.Security.Cryptography;

namespace AIDs.Shared.Plugins;

/// <summary>
/// Skill 元数据
/// </summary>
public sealed class SkillMetadata
{
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public string SkillPath { get; set; } = "";
    public bool IsLoaded { get; set; } = false;
}

/// <summary>
/// 动态 Skill 管理器 - 支持渐进式按需加载 Skills
/// </summary>
public sealed class SkillManager
{
    private readonly string _skillsBasePath;
    private readonly Dictionary<string, SkillMetadata> _skills = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _loadedContent = new(StringComparer.OrdinalIgnoreCase);
    private MilvusSkillMatcher? _milvusMatcher;
    private Func<string, Task<ReadOnlyMemory<float>>>? _embeddingGenerator;
    // 支持 LF 和 CRLF 两种换行格式
    private static readonly Regex FrontmatterPattern = new(@"^---\s*[\r\n]+(.*?)[\r\n]+---\s*[\r\n]+", RegexOptions.Singleline | RegexOptions.Compiled);
    private static readonly Encoding GbkEncoding;

    static SkillManager()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        GbkEncoding = Encoding.GetEncoding("GB18030");
    }

    public SkillManager(string? skillsBasePath = null)
    {
        _skillsBasePath = skillsBasePath ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            ".claude", "skills");
    }

    /// <summary>
    /// 扫描并加载所有 skill 的元数据
    /// </summary>
    public async Task ScanSkillsAsync()
    {
        _skills.Clear();

        if (!Directory.Exists(_skillsBasePath))
        {
            Console.WriteLine($"[Skill] Skills 目录不存在: {_skillsBasePath}");
            return;
        }

        foreach (var skillDir in Directory.GetDirectories(_skillsBasePath))
        {
            var skillMdPath = Path.Combine(skillDir, "SKILL.md");
            if (!File.Exists(skillMdPath)) continue;

            try
            {
                var content = await ReadAllTextWithEncodingAsync(skillMdPath);
                var metadata = ParseSkillMetadata(content, skillDir);

                if (!string.IsNullOrEmpty(metadata.Name))
                {
                    _skills[metadata.Name] = metadata;
                    Console.WriteLine($"[Skill] 发现: {metadata.Name} - {metadata.Description[..Math.Min(50, metadata.Description.Length)]}...");
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[Skill] 解析失败 {skillDir}: {ex.Message}");
            }
        }

        Console.WriteLine($"[Skill] 共发现 {_skills.Count} 个 skills");
    }

    /// <summary>
    /// 获取所有已发现的 skills 元数据
    /// </summary>
    public IReadOnlyDictionary<string, SkillMetadata> GetAllSkills() => _skills;

    /// <summary>
    /// 根据用户意图匹配最相关的 skill
    /// </summary>
    public SkillMetadata? MatchSkill(string userIntent)
    {
        var intentLower = userIntent.ToLowerInvariant();
        var keywords = intentLower.Split(new[] { ' ', ',', '、' }, StringSplitOptions.RemoveEmptyEntries);

        SkillMetadata? bestMatch = null;
        int bestScore = 0;

        foreach (var (name, skill) in _skills)
        {
            var descLower = skill.Description.ToLowerInvariant();
            var nameLower = name.ToLowerInvariant();

            int score = 0;

            // 完整名称匹配（最高优先级）
            if (nameLower.Contains(intentLower) || intentLower.Contains(nameLower))
            {
                score += 100;
            }

            // 关键词匹配
            foreach (var keyword in keywords)
            {
                if (nameLower.Contains(keyword)) score += 10;
                if (descLower.Contains(keyword)) score += 5;
            }

            // 特定领域关键词加权
            var domainKeywords = new[] { "api", "云电脑", "虚拟机", "machine", "user", "登录", "组织", "机房" };
            foreach (var dk in domainKeywords)
            {
                if (intentLower.Contains(dk) && (nameLower.Contains(dk) || descLower.Contains(dk)))
                {
                    score += 20;
                }
            }

            if (score > bestScore)
            {
                bestScore = score;
                bestMatch = skill;
            }
        }

        // 只有分数达到阈值才返回匹配
        return bestScore >= 5 ? bestMatch : null;
    }

    /// <summary>
    /// 加载 skill 的完整 SKILL.md 内容
    /// </summary>
    public async Task<string> LoadSkillContentAsync(string skillName)
    {
        if (_loadedContent.TryGetValue(skillName, out var cached))
        {
            return cached;
        }

        if (!_skills.TryGetValue(skillName, out var skill))
        {
            return $"Skill '{skillName}' 不存在";
        }

        var skillMdPath = Path.Combine(skill.SkillPath, "SKILL.md");
        if (!File.Exists(skillMdPath))
        {
            return $"Skill 文件不存在: {skillMdPath}";
        }

        var content = await ReadAllTextWithEncodingAsync(skillMdPath);

        // 移除 frontmatter，只返回正文
        var match = FrontmatterPattern.Match(content);
        if (match.Success)
        {
            content = content[match.Length..].TrimStart();
        }

        _loadedContent[skillName] = content;
        skill.IsLoaded = true;

        return content;
    }

    /// <summary>
    /// 加载 skill 的引用文件
    /// </summary>
    public async Task<string> LoadSkillReferenceAsync(string skillName, string referenceName)
    {
        if (!_skills.TryGetValue(skillName, out var skill))
        {
            return $"Skill '{skillName}' 不存在";
        }

        var referencesPath = Path.Combine(skill.SkillPath, "references");

        // 如果没有扩展名，添加 .md
        if (!Path.HasExtension(referenceName))
        {
            referenceName += ".md";
        }

        var refPath = Path.Combine(referencesPath, referenceName);
        if (!File.Exists(refPath))
        {
            // 尝试列出可用的引用文件
            if (Directory.Exists(referencesPath))
            {
                var available = Directory.GetFiles(referencesPath, "*.md")
                    .Select(Path.GetFileNameWithoutExtension);
                return $"引用文件 '{referenceName}' 不存在。可用: {string.Join(", ", available)}";
            }
            return $"引用文件不存在: {refPath}";
        }

        return await ReadAllTextWithEncodingAsync(refPath);
    }

    /// <summary>
    /// 列出 skill 的所有引用文件
    /// </summary>
    public string[] ListSkillReferences(string skillName)
    {
        if (!_skills.TryGetValue(skillName, out var skill))
        {
            return [];
        }

        var referencesPath = Path.Combine(skill.SkillPath, "references");
        if (!Directory.Exists(referencesPath))
        {
            return [];
        }

        return Directory.GetFiles(referencesPath, "*.md")
            .Select(Path.GetFileNameWithoutExtension)
            .Where(n => n != null)
            .Cast<string>()
            .ToArray();
    }

    /// <summary>
    /// 在 skill 引用文件中搜索
    /// </summary>
    public async Task<string> SearchInSkillAsync(string skillName, string keyword)
    {
        if (!_skills.TryGetValue(skillName, out var skill))
        {
            return $"Skill '{skillName}' 不存在";
        }

        var referencesPath = Path.Combine(skill.SkillPath, "references");
        if (!Directory.Exists(referencesPath))
        {
            return "此 skill 没有引用文件";
        }

        var results = new StringBuilder();
        results.AppendLine($"# 在 {skillName} 中搜索: \"{keyword}\"");
        results.AppendLine();

        var pattern = new Regex(Regex.Escape(keyword), RegexOptions.IgnoreCase);
        var foundCount = 0;

        foreach (var file in Directory.GetFiles(referencesPath, "*.md"))
        {
            var content = await ReadAllTextWithEncodingAsync(file);
            var fileName = Path.GetFileNameWithoutExtension(file);

            var lines = content.Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                if (pattern.IsMatch(lines[i]))
                {
                    var context = ExtractContext(lines, i, 5);
                    results.AppendLine($"## [{fileName}]");
                    results.AppendLine(context);
                    results.AppendLine();
                    foundCount++;
                    break; // 每个文件只显示第一个匹配
                }
            }
        }

        if (foundCount == 0)
        {
            results.AppendLine("未找到匹配内容");
        }
        else
        {
            results.AppendLine($"---");
            results.AppendLine($"在 {foundCount} 个文件中找到匹配");
        }

        return results.ToString();
    }

    private static async Task<string> ReadAllTextWithEncodingAsync(string path)
    {
        try
        {
            var utf8Text = await File.ReadAllTextAsync(path, Encoding.UTF8);
            utf8Text = utf8Text.Contains('�')
                ? await File.ReadAllTextAsync(path, GbkEncoding) : utf8Text;
            return utf8Text;
        }
        catch (DecoderFallbackException)
        {
            return await File.ReadAllTextAsync(path, GbkEncoding);
        }
    }

    private static string ExtractContext(string[] lines, int index, int contextLines)
    {
        var start = Math.Max(0, index - contextLines);
        var end = Math.Min(lines.Length, index + contextLines + 1);
        return string.Join('\n', lines[start..end]);
    }

    private SkillMetadata ParseSkillMetadata(string content, string skillPath)
    {
        var metadata = new SkillMetadata { SkillPath = skillPath };

        var match = FrontmatterPattern.Match(content);
        if (!match.Success) return metadata;

        var yaml = match.Groups[1].Value;

        // 逐行解析 YAML frontmatter（更健壮的方式）
        var lines = yaml.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);

        foreach (var line in lines)
        {
            var trimmed = line.Trim();

            if (trimmed.StartsWith("name:"))
            {
                var value = trimmed[5..].Trim().Trim('\'', '"');
                metadata.Name = value;
            }
            else if (trimmed.StartsWith("description:"))
            {
                var value = trimmed[12..].Trim().Trim('\'', '"');
                metadata.Description = value;
            }
        }

        return metadata;
    }

    public void SetMilvusMatcher(MilvusSkillMatcher matcher, Func<string, Task<ReadOnlyMemory<float>>> embeddingGenerator)
    {
        _milvusMatcher = matcher;
        _embeddingGenerator = embeddingGenerator;
    }

    public async Task<SkillMetadata?> MatchSkillAsync(
        string userIntent,
        float minScore = 0.3f,
        CancellationToken cancellationToken = default)
    {
        if (_milvusMatcher != null && _embeddingGenerator != null)
        {
            var result = await _milvusMatcher.MatchSkillAsync(userIntent, _embeddingGenerator, minScore, cancellationToken);
            return result.Skill;
        }

        return MatchSkill(userIntent);
    }

    public MilvusSkillMatcher CreateMilvusMatcher(MilvusClient client, string collectionName, int vectorDimension)
    {
        return new MilvusSkillMatcher(this, client, collectionName, vectorDimension);
    }
}

public sealed class MilvusSkillMatcher
{
    private readonly SkillManager _skillManager;
    private readonly MilvusClient _client;
    private readonly string _collectionName;
    private readonly int _vectorDimension;
    private readonly Dictionary<long, string> _skillIdMap = new();

    public MilvusSkillMatcher(SkillManager skillManager, MilvusClient client, string collectionName, int vectorDimension)
    {
        _skillManager = skillManager;
        _client = client;
        _collectionName = collectionName;
        _vectorDimension = vectorDimension;
    }

    public async Task EnsureCollectionAsync(CancellationToken cancellationToken = default)
    {
        var exists = await _client.HasCollectionAsync(_collectionName, cancellationToken: cancellationToken);
        if (exists) return;

        await _client.CreateCollectionAsync(
            _collectionName,
            new[]
            {
                FieldSchema.Create<long>("id", isPrimaryKey: true),
                FieldSchema.CreateVarchar("name", 256),
                FieldSchema.CreateVarchar("description", 1024),
                FieldSchema.CreateFloatVector("embedding", _vectorDimension)
            },
            cancellationToken: cancellationToken);
    }

    public async Task IndexSkillsAsync(
        Func<string, Task<ReadOnlyMemory<float>>> embeddingGenerator,
        CancellationToken cancellationToken = default)
    {
        await EnsureCollectionAsync(cancellationToken);

        var collection = _client.GetCollection(_collectionName);

        var skills = _skillManager.GetAllSkills();
        if (skills.Count == 0) return;

        var ids = new List<long>();
        var names = new List<string>();
        var descriptions = new List<string>();
        var embeddings = new List<ReadOnlyMemory<float>>();

        foreach (var (name, skill) in skills)
        {
            var id = ComputeStableId(name);
            _skillIdMap[id] = name;

            var text = $"{name}: {skill.Description}";
            var embedding = await embeddingGenerator(text);

            ids.Add(id);
            names.Add(name);
            descriptions.Add(skill.Description);
            embeddings.Add(embedding);
        }

        if (ids.Count > 0)
        {
            var idList = string.Join(',', ids);
            await collection.DeleteAsync($"id in [{idList}]", cancellationToken: cancellationToken);
        }

        await collection.InsertAsync(
            new FieldData[]
            {
                FieldData.Create("id", ids),
                FieldData.Create("name", names),
                FieldData.Create("description", descriptions),
                FieldData.CreateFloatVector("embedding", embeddings)
            },
            cancellationToken: cancellationToken);

        await collection.CreateIndexAsync(
            "embedding",
            IndexType.AutoIndex,
            SimilarityMetricType.L2,
            cancellationToken: cancellationToken);

        await collection.LoadAsync(cancellationToken: cancellationToken);
    }

    public async Task<(SkillMetadata? Skill, float Score)> MatchSkillAsync(
        string userIntent,
        Func<string, Task<ReadOnlyMemory<float>>> embeddingGenerator,
        float minScore = 0.3f,
        CancellationToken cancellationToken = default)
    {
        var collection = _client.GetCollection(_collectionName);
        var queryEmbedding = await embeddingGenerator(userIntent);

        var searchParams = new SearchParameters
        {
            OutputFields = { "id", "name" }
        };

        var results = await collection.SearchAsync(
            "embedding",
            new[] { queryEmbedding },
            SimilarityMetricType.L2,
            limit: 1,
            parameters: searchParams,
            cancellationToken: cancellationToken);

        var ids = results.Ids.LongIds;
        if (ids.Count == 0 || results.Scores.Count == 0)
        {
            return (null, 0);
        }

        var score = results.Scores[0];
        if (score < minScore)
        {
            return (null, score);
        }

        var id = ids[0];
        if (!_skillIdMap.TryGetValue(id, out var skillName))
        {
            return (null, score);
        }

        var skills = _skillManager.GetAllSkills();
        return skills.TryGetValue(skillName, out var skill)
            ? (skill, score)
            : (null, score);
    }

    private static long ComputeStableId(string name)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(name));
        return BitConverter.ToInt64(bytes, 0);
    }
}

/// <summary>
/// Skill 插件 - 提供 Kernel Functions 供 Agent 动态发现和使用 Skills
/// </summary>
public sealed class SkillPlugin
{
    private readonly SkillManager _manager;

    public SkillPlugin(SkillManager manager)
    {
        _manager = manager;
    }

    [KernelFunction, Description("列出所有可用的 Skills。在执行复杂任务前调用此函数了解有哪些专业知识可用。")]
    public string ListSkills()
    {
        var skills = _manager.GetAllSkills();

        if (skills.Count == 0)
        {
            return "没有发现任何 Skills。";
        }

        var sb = new StringBuilder();
        sb.AppendLine("# 可用 Skills");
        sb.AppendLine();
        sb.AppendLine("| Skill名称 | 描述 | 状态 |");
        sb.AppendLine("|-----------|------|------|");

        foreach (var (name, skill) in skills.OrderBy(s => s.Key))
        {
            var status = skill.IsLoaded ? "? 已加载" : "○ 未加载";
            var desc = skill.Description.Length > 80
                ? skill.Description[..77] + "..."
                : skill.Description;
            sb.AppendLine($"| {name} | {desc} | {status} |");
        }

        sb.AppendLine();
        sb.AppendLine("使用 `LoadSkill(skillName)` 加载特定 Skill 的完整文档。");

        return sb.ToString();
    }

    [KernelFunction, Description("根据用户意图自动匹配并加载最相关的 Skill。返回 Skill 的完整指南。")]
    public async Task<string> MatchAndLoadSkill(
        [Description("用户的意图或需求描述，如：云电脑管理、API测试、用户登录")]
        string userIntent)
    {
        var skill = await _manager.MatchSkillAsync(userIntent);

        if (skill == null)
        {
            var available = string.Join(", ", _manager.GetAllSkills().Keys);
            return $"未找到匹配 \"{userIntent}\" 的 Skill。可用: {available}";
        }

        var content = await _manager.LoadSkillContentAsync(skill.Name);
        return $"# 已加载 Skill: {skill.Name}\n\n{content}";
    }

    [KernelFunction, Description("加载指定 Skill 的完整文档（SKILL.md 内容）")]
    public async Task<string> LoadSkill(
        [Description("Skill 名称")]
        string skillName)
    {
        return await _manager.LoadSkillContentAsync(skillName);
    }

    [KernelFunction, Description("列出 Skill 的所有引用文档。用于了解 Skill 包含哪些详细文档。")]
    public string ListSkillReferences(
        [Description("Skill 名称")]
        string skillName)
    {
        var refs = _manager.ListSkillReferences(skillName);

        if (refs.Length == 0)
        {
            return $"Skill '{skillName}' 没有引用文档";
        }

        var sb = new StringBuilder();
        sb.AppendLine($"# {skillName} 的引用文档");
        sb.AppendLine();

        foreach (var r in refs)
        {
            sb.AppendLine($"- {r}");
        }

        sb.AppendLine();
        sb.AppendLine("使用 `LoadSkillReference(skillName, referenceName)` 加载特定文档。");

        return sb.ToString();
    }

    [KernelFunction, Description("按需加载 Skill 的特定引用文档。用于获取详细的 API、模式或指南。")]
    public async Task<string> LoadSkillReference(
        [Description("Skill 名称")]
        string skillName,
        [Description("引用文档名称（不需要 .md 扩展名）")]
        string referenceName)
    {
        return await _manager.LoadSkillReferenceAsync(skillName, referenceName);
    }

    [KernelFunction, Description("在 Skill 的引用文档中搜索关键词")]
    public async Task<string> SearchInSkill(
        [Description("Skill 名称")]
        string skillName,
        [Description("搜索关键词")]
        string keyword)
    {
        return await _manager.SearchInSkillAsync(skillName, keyword);
    }
}
