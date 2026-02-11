using MongoDB.Bson;
using MongoDB.Driver;
using System.Text.Json;

namespace AIDs.Shared.Mcp;

public sealed class MongoDbMcpTools
{
    private readonly IMongoClient _client;

    public MongoDbMcpTools(IMongoClient client)
    {
        _client = client;
    }

    public async Task<object> PingAsync(JsonElement args)
    {
        var (db, _) = GetDbAndCollection(args, requireCollection: false);
        var cmd = new BsonDocument("ping", 1);
        var result = await db.RunCommandAsync<BsonDocument>(cmd);
        return new { ok = result.GetValue("ok").ToDouble() == 1.0 };
    }

    public async Task<object> FindAsync(JsonElement args)
    {
        var (db, collectionName) = GetDbAndCollection(args, requireCollection: true);
        var collection = db.GetCollection<BsonDocument>(collectionName);

        var filterJson = args.TryGetProperty("filter", out var f) ? f.GetRawText() : "{}";
        var limit = args.TryGetProperty("limit", out var l) && l.TryGetInt32(out var li) ? li : 20;
        limit = Math.Clamp(limit, 1, 100);

        var filterDoc = BsonDocument.Parse(filterJson);
        var docs = await collection.Find(filterDoc).Limit(limit).ToListAsync();

        // Return relaxed JSON (string) to keep the tool output simple.
        var json = docs.Select(d => d.ToJson()).ToArray();
        return new { documents = json, count = json.Length };
    }

    public async Task<object> InsertOneAsync(JsonElement args)
    {
        var (db, collectionName) = GetDbAndCollection(args, requireCollection: true);
        var collection = db.GetCollection<BsonDocument>(collectionName);

        if (!args.TryGetProperty("document", out var docElement))
        {
            throw new ArgumentException("Missing 'document'");
        }

        var doc = BsonDocument.Parse(docElement.GetRawText());
        await collection.InsertOneAsync(doc);

        return new { insertedId = doc.GetValue("_id", BsonNull.Value).ToString() };
    }

    private (IMongoDatabase db, string collection) GetDbAndCollection(JsonElement args, bool requireCollection)
    {
        var dbName = args.TryGetProperty("database", out var dbEl) ? dbEl.GetString() : null;
        if (string.IsNullOrWhiteSpace(dbName))
        {
            throw new ArgumentException("Missing 'database'");
        }

        var collection = args.TryGetProperty("collection", out var cEl) ? cEl.GetString() : null;
        if (requireCollection && string.IsNullOrWhiteSpace(collection))
        {
            throw new ArgumentException("Missing 'collection'");
        }

        return (_client.GetDatabase(dbName), collection ?? string.Empty);
    }
}
