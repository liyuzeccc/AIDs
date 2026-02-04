using Grpc.Core;
using Milvus.Client;

// Milvus 连接信息（阿里云实例）
var endpoint = "c-710ed7644cc14e59.milvus.aliyuncs.com";
var port = 19530;
var useSsl = false;
var username = "root";
var password = "Carry333888@";
var database = "default";
var collectionName = "test";

// 通过 gRPC 端点连接 Milvus
var scheme = useSsl ? "https" : "http";
var endpointUri = new Uri($"{scheme}://{endpoint}:{port}");

Console.WriteLine($"Connecting to Milvus: {endpointUri}");

// 创建客户端（这里使用用户名/密码鉴权）
var client = new MilvusClient(endpointUri, username, password, database, default(CallOptions), loggerFactory: null);

// 1) 健康检查
var health = await client.HealthAsync();
Console.WriteLine($"Health: {health}");

// 2) 检查/创建集合
var hasCollection = await client.HasCollectionAsync(collectionName);
if (!hasCollection)
{
    Console.WriteLine($"Creating collection: {collectionName}");
    await client.CreateCollectionAsync(
        collectionName,
        new[]
        {
            FieldSchema.Create<long>("id", isPrimaryKey: true),
            FieldSchema.CreateVarchar("title", 256),
            FieldSchema.CreateFloatVector("embedding", 4)
        });
}

var collection = client.GetCollection(collectionName);

// 3) 插入示例向量
var ids = new List<long> { 1, 2, 3 };
var titles = new List<string> { "Aliyun Milvus", "Vector Search", "Dotnet Test" };
var vectors = new List<ReadOnlyMemory<float>>
{
    new float[] { 0.1f, 0.2f, 0.3f, 0.4f },
    new float[] { 0.2f, 0.1f, 0.4f, 0.3f },
    new float[] { 0.9f, 0.1f, 0.2f, 0.0f }
};

var insertResult = await collection.InsertAsync(
    [
        FieldData.Create("id", ids),
        FieldData.Create("title", titles),
        FieldData.CreateFloatVector("embedding", vectors)
    ]);

Console.WriteLine($"Inserted: {insertResult.InsertCount}");

// 4) 创建索引（使用 AutoIndex，适合托管实例）
await collection.CreateIndexAsync(
    "embedding",
    IndexType.AutoIndex,
    SimilarityMetricType.L2);

// 5) 加载集合到内存（搜索前必须加载）
await collection.LoadAsync();

// 6) 向量搜索示例
var searchVector = new ReadOnlyMemory<float>(new float[] { 0.15f, 0.2f, 0.25f, 0.35f });
var searchResult = await collection.SearchAsync(
    "embedding",
    new[] { searchVector },
    SimilarityMetricType.L2,
    limit: 2);

Console.WriteLine("Search done.");

// 7) 带输出字段的搜索示例（返回 id、title）
var searchParams = new SearchParameters
{
    OutputFields = { "id", "title" }
};

var searchWithFields = await collection.SearchAsync(
    "embedding",
    new[] { searchVector },
    SimilarityMetricType.L2,
    limit: 2,
    parameters: searchParams);

Console.WriteLine("Search with output fields done.");

// 8) Query 示例（结构化过滤）
var queryParams = new QueryParameters();
queryParams.OutputFields.Add("id");
queryParams.OutputFields.Add("title");

var queryResult = await collection.QueryAsync("id in [1,2]", queryParams);
Console.WriteLine($"Query result count: {queryResult.Count}");

static string GetRequired(string name)
{
    var value = Environment.GetEnvironmentVariable(name);
    if (string.IsNullOrWhiteSpace(value))
    {
        throw new InvalidOperationException($"Missing environment variable: {name}");
    }

    return value.Trim();
}
