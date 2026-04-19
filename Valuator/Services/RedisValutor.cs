using StackExchange.Redis;
using Microsoft.Extensions.Configuration;

namespace Valuator.Services;

public class RedisValutorService
{
    public readonly IDatabase _redis;

    public RedisValutorService(IConnectionMultiplexer redis)
    {
        _redis = redis.GetDatabase();
    }

    public Task SaveValue(string id, string text)
    {
        return _redis.StringSetAsync(id, text);
    }

    public async Task<string?> GetTask(string id)
    {
        return await _redis.StringGetAsync(id);
    }
}