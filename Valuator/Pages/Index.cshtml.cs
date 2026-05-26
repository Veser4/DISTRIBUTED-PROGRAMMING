using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Valuator.Services;
using RabbitMQ.Client;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication;

namespace Valuator.Pages;

public record SimilarityCalculatedEvent(string Id, double Similarity);

[Authorize]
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

    public void OnGet() { } 

        public async Task<IActionResult> OnPostLogoutAsync()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return RedirectToPage("/Login");
    }

    public async Task<IActionResult> OnPostAsync(string text, string country)
    {
        _logger.LogDebug(text);
        if (string.IsNullOrWhiteSpace(text) || string.IsNullOrEmpty(country))
        {
            return Page();
        }

        string id = Guid.NewGuid().ToString();

        string shardKey = country switch
        {
            "Russia" => "RU",
            "France" => "EU",
            "Germany" => "EU",
            "UAE" => "ASIA",
            "India" => "ASIA",
            _ => "RU"
        };

        try
        {
            await _redisValutorService.SaveShardMapping(id, shardKey);
            Console.WriteLine($"LOOKUP: {id}, {shardKey}");

            var db = _redisValutorService.GetShardDb(shardKey);

            string textKey = "TEXT-" + id;
            string trimmedText = text.Trim();
            await db.StringSetAsync(textKey, trimmedText);

            string authorKey = "AUTHOR-" + id;
            await db.StringSetAsync(authorKey, User.Identity.Name);

            string similarityKey = "SIMILARITY-" + id;
            double similarity = CalculateSimilarity(trimmedText, id, shardKey);
            await db.StringSetAsync(similarityKey, similarity.ToString());

            await using var channel = await _rabbitConnection.CreateChannelAsync();
            await channel.ExchangeDeclareAsync(exchange: "calculate.events", type: ExchangeType.Fanout, durable: true);
            await channel.BasicPublishAsync(exchange: "calculate.events", routingKey: "", body: Encoding.UTF8.GetBytes(id));

            await channel.ExchangeDeclareAsync(exchange: "similarity.calculated", type: ExchangeType.Fanout, durable: true);
            var simEvent = new SimilarityCalculatedEvent(id, similarity);
            var simEventJson = JsonSerializer.Serialize(simEvent);
            await channel.BasicPublishAsync(exchange: "similarity.calculated", routingKey: "", body: Encoding.UTF8.GetBytes(simEventJson));

            return Redirect($"summary?id={id}"); 
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка обработки");
            return Page();
        }
    }

    private double CalculateSimilarity(string text, string currentId, string shardKey)
    {
        var server = _redisValutorService.GetShardServer(shardKey);
        var db = _redisValutorService.GetShardDb(shardKey);
        var keys = server.Keys(pattern: "TEXT-*");
        
        foreach (var key in keys)
        {
            if (key.ToString() == $"TEXT-{currentId}")
                continue;
            
            var savedText = db.StringGet(key);
            if (savedText == text)
                return 1.0;
        }
        
        return 0.0;
    }
}