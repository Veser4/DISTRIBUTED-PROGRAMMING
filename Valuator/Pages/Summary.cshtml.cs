using System;
using System.Collections.Generic;
using System.Linq;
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

    public double Rank { get; set; }
    public double Similarity { get; set; }

    public async Task<IActionResult> OnGetAsync(string id)
    {
        _logger.LogDebug(id);

        string rankKey = "RANK-" + id;
        string similarityKey = "SIMILARITY-" + id;

        var rankValue = _redisValutorService.GetTask(rankKey).Result; 
        var similarityValue = _redisValutorService.GetTask(similarityKey).Result;
        
        if (string.IsNullOrEmpty(id) || string.IsNullOrEmpty(rankValue) || string.IsNullOrEmpty(similarityValue)) return NotFound();

        if (double.TryParse(rankValue, out double rank))
        {
            Rank = rank;
        }

        if (double.TryParse(similarityValue, out double similarity))
        {
            Similarity = similarity;
        }

        return Page();
    }
}