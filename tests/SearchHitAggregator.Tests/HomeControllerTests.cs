using Microsoft.AspNetCore.Mvc;
using SearchHitAggregator.Web.Controllers;
using SearchHitAggregator.Web.Models;
using SearchHitAggregator.Web.Services;

namespace SearchHitAggregator.Tests;

public sealed class HomeControllerTests
{
    [Fact]
    public async Task Index_WhenRequestIsCanceled_Returns499()
    {
        using var cancellationTokenSource = new CancellationTokenSource();
        await cancellationTokenSource.CancelAsync();
        var controller = new HomeController(new CancelingSearchAggregationService());

        var result = await controller.Index(new SearchRequestModel
        {
            Query = "hello"
        }, cancellationTokenSource.Token);

        var statusCodeResult = Assert.IsType<StatusCodeResult>(result);
        Assert.Equal(499, statusCodeResult.StatusCode);
    }

    [Fact]
    public async Task Index_WhenSearchSucceeds_ReturnsViewModel()
    {
        var viewModel = new SearchPageViewModel
        {
            Query = "hello",
            SearchedWords = ["hello"]
        };
        var controller = new HomeController(new SuccessfulSearchAggregationService(viewModel));

        var result = await controller.Index(new SearchRequestModel
        {
            Query = "hello"
        }, CancellationToken.None);

        var viewResult = Assert.IsType<ViewResult>(result);
        Assert.Same(viewModel, viewResult.Model);
    }

    private sealed class CancelingSearchAggregationService : ISearchAggregationService
    {
        public Task<SearchPageViewModel> SearchAsync(string? input, CancellationToken cancellationToken) =>
            throw new OperationCanceledException(cancellationToken);
    }

    private sealed class SuccessfulSearchAggregationService : ISearchAggregationService
    {
        private readonly SearchPageViewModel _viewModel;

        public SuccessfulSearchAggregationService(SearchPageViewModel viewModel)
        {
            _viewModel = viewModel;
        }

        public Task<SearchPageViewModel> SearchAsync(string? input, CancellationToken cancellationToken) =>
            Task.FromResult(_viewModel);
    }
}
