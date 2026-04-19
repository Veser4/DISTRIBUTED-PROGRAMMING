using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Valuator.Services;
using System.Text.RegularExpressions;

namespace Valuator.Pages;

public class IndexModel : PageModel
{
    private readonly ILogger<IndexModel> _logger;
    private readonly RedisValutorService _redisValutorService;

    public IndexModel(ILogger<IndexModel> logger, RedisValutorService redisValutorService)
    {
        _logger = logger;
        _redisValutorService = redisValutorService;
    }

    public void OnGet()
    {

    }

    public IActionResult OnPost(string text)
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

            string rankKey = "RANK-" + id;
            double rank = CalculateRank(trimmedText);
            _redisValutorService.SaveValue(rankKey, rank.ToString()).Wait();

            string similarityKey = "SIMILARITY-" + id;
            double similarity = CalculateSimilarity(trimmedText, id);
            _redisValutorService.SaveValue(similarityKey, similarity.ToString()).Wait();

            return Redirect($"summary?id={id}"); 
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка обработки");
            return Page();
        }
    }

    private double CalculateRank(string text)
    {

        if (string.IsNullOrEmpty(text))
            return 0.0;

        double nonLetters = text.Count(c => !char.IsLetter(c));
        return (double)nonLetters / text.Length;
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