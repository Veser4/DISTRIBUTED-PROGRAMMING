using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Valuator.Services;
using System.Text.RegularExpressions;
using RabbitMQ.Client;
using System.Text;
using System.Text.Json;

namespace Valuator.Pages;

public record SimilarityCalculatedEvent(string Id, double Similarity);

public class IndexModel : PageModel
{
    private readonly ILogger<IndexModel> _logger;
    private readonly RedisValutorService _redisValutorService;
    private readonly IConnection _rabbitConnection;

    public IndexModel(ILogger<IndexModel> logger, RedisValutorService redisValutorService, IConnection rabbitConnection)
    {
        _logger = logger;
        _redisValutorService = redisValutorService;
        _rabbitConnection = rabbitConnection;
    }

    public void OnGet()
    {

    }

    public async Task<IActionResult> OnPostAsync(string text)
    {
        _logger.LogDebug(text);
        if (string.IsNullOrWhiteSpace(text))
        {
            return Page();
        }

        string id = Guid.NewGuid().ToString();

        try
        {
            string textKey = "TEXT-" + id;
            string trimmedText = text.Trim();
            _redisValutorService.SaveValue(textKey, trimmedText).Wait();

            string similarityKey = "SIMILARITY-" + id;
            double similarity = CalculateSimilarity(trimmedText, id);
            _redisValutorService.SaveValue(similarityKey, similarity.ToString()).Wait();

            await using var channel = await _rabbitConnection.CreateChannelAsync();
            await channel.ExchangeDeclareAsync(
                exchange: "calculate.events", 
                type: ExchangeType.Fanout, 
                durable: true);
            
            await channel.BasicPublishAsync(
                exchange: "calculate.events", 
                routingKey: "", 
                body: Encoding.UTF8.GetBytes(id));

            await channel.ExchangeDeclareAsync(
                exchange: "similarity.calculated", 
                type: ExchangeType.Fanout, 
                durable: true);
            
            var simEvent = new SimilarityCalculatedEvent(id, similarity);
            var simEventJson = JsonSerializer.Serialize(simEvent);

            await channel.BasicPublishAsync(
                exchange: "similarity.calculated", 
                routingKey: "", 
                body: Encoding.UTF8.GetBytes(simEventJson));

            return Redirect($"summary?id={id}"); 
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка обработки");
            return Page();
        }
    }

    private double CalculateSimilarity(string text, string currentId)
    {
        var multiplexer = _redisValutorService._redis.Multiplexer;
        var server = multiplexer.GetServer(multiplexer.GetEndPoints().First());
        var keys = server.Keys(pattern: "TEXT-*");
        
        foreach (var key in keys)
        {
            if (key.ToString() == $"TEXT-{currentId}")
                continue;
            
            var savedText = _redisValutorService._redis.StringGet(key);
            if (savedText == text)
                return 1.0;
        }
        
        return 0.0;
    }
}