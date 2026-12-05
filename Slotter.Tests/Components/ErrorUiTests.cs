using Slotter.Tests.Web;

namespace Slotter.Tests.Components;

/// <summary>blazor.web.js shows <c>#blazor-error-ui</c> and binds its <c>.reload</c> and <c>.dismiss</c> elements.</summary>
public sealed class ErrorUiTests : IAsyncLifetime
{
    private readonly SlotterWebFactory _factory = new();
    private HttpClient _client = default!;

    public Task InitializeAsync()
    {
        _client = _factory.Client();
        return Task.CompletedTask;
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
    }

    [Fact]
    public async Task Layout_renders_the_error_bar_with_reload_and_dismiss()
    {
        var html = await _client.GetStringAsync("/");

        var start = html.IndexOf("id=\"blazor-error-ui\"", StringComparison.Ordinal);
        Assert.True(start >= 0, "No #blazor-error-ui");
        var bar = html[start..html.IndexOf("</div>", start, StringComparison.Ordinal)];
        Assert.Matches("<a [^>]*class=\"reload\"", bar);
        Assert.Matches("<button [^>]*class=\"dismiss\"", bar);
    }
}
