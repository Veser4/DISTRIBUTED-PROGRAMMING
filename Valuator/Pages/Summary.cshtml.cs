using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Logging;
using Valuator.Services;

namespace Valuator.Pages;

public class SummaryModel : PageModel
{
    private readonly ILogger<SummaryModel> _logger;
    private readonly RedisValutorService _redisValutorService;

    public SummaryModel(ILogger<SummaryModel> logger, RedisValutorService redisValutorServiceervice)
    {
        _logger = logger;
        _redisValutorService = redisValutorServiceervice;
    }

    public double? Rank { get; set; }
    public double Similarity { get; set; }
    public bool IsRankReady { get; set; }
    public string Id { get; set; } = string.Empty;

    public async Task<IActionResult> OnGetAsync(string id)
    {
        _logger.LogDebug(id);
        Id = id;

        string shardKey = await _redisValutorService.GetShardKey(id);
        if (string.IsNullOrEmpty(shardKey))
        {
            return NotFound();
        }

        var db = _redisValutorService.GetShardDb(shardKey);

        string authorKey = "AUTHOR-" + id;
        var authorValue = await db.StringGetAsync(authorKey);
        if (string.IsNullOrEmpty(authorValue) || authorValue.ToString() != User.Identity?.Name)
        {
            return StatusCode(403);
        }

        string rankKey = "RANK-" + id;
        string similarityKey = "SIMILARITY-" + id;

        var rankValue = await db.StringGetAsync(rankKey); 
        var similarityValue = await db.StringGetAsync(similarityKey);

        if (string.IsNullOrEmpty(similarityValue)) {
            return NotFound();
        }

        if (double.TryParse(similarityValue, out double similarity))
        {
            Similarity = similarity;
        }
        
        if (string.IsNullOrEmpty(rankValue))
        {
            IsRankReady = false;
        }
        else
        {
            IsRankReady = true;
            if (double.TryParse(rankValue, out double rank))
            {
                Rank = rank;
            }
        }

        return Page();
    }
}