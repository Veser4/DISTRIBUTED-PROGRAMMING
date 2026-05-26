using StackExchange.Redis;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace Valuator.Services;

public class RedisValutorService
{
    private readonly IConnectionMultiplexer _mainRedis;
    private readonly Dictionary<string, IConnectionMultiplexer> _shards = new();

    public RedisValutorService()
    {
        var mainUrl = Environment.GetEnvironmentVariable("DB_MAIN") ?? "valuator-redis:6379";
        _mainRedis = ConnectionMultiplexer.Connect(mainUrl);

        foreach (var r in new[] { "RU", "EU", "ASIA" })
        {
            var url = Environment.GetEnvironmentVariable($"DB_{r}");
            if (!string.IsNullOrEmpty(url))
            {
                _shards[r] = ConnectionMultiplexer.Connect(url);
            }
        }
    }

    public IDatabase GetShardDb(string region) => _shards[region].GetDatabase();

    public IServer GetShardServer(string region)
    {
        var endpoint = _shards[region].GetEndPoints().First();
        return _shards[region].GetServer(endpoint);
    }

    public async Task SaveShardMapping(string id, string region)
    {
        await _mainRedis.GetDatabase().StringSetAsync($"SHARD-{id}", region);
    }

    public async Task<string> GetShardKey(string id)
    {
        var region = await _mainRedis.GetDatabase().StringGetAsync($"SHARD-{id}");
        string shardKey = region.ToString();
        
        Console.WriteLine($"LOOKUP: {id}, {shardKey}");
        return shardKey;
    }
}