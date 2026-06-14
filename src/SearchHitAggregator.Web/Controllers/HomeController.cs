using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using SearchHitAggregator.Web.Models;
using SearchHitAggregator.Web.Services;

namespace SearchHitAggregator.Web.Controllers;

public class HomeController : Controller
{
    private readonly ISearchAggregationService _searchAggregationService;

    public HomeController(ISearchAggregationService searchAggregationService)
    {
        _searchAggregationService = searchAggregationService;
    }

    public IActionResult Index()
    {
        return View(new SearchPageViewModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Index(SearchRequestModel request, CancellationToken cancellationToken)
    {
        try
        {
            var viewModel = await _searchAggregationService.SearchAsync(request.Query, cancellationToken);
            return View(viewModel);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return StatusCode(499);
        }
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}
