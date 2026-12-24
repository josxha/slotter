using System.Net;
using Slotter.Authorization;
using Slotter.Tests.Web;

namespace Slotter.Tests.Email;

/// <summary>Access to the email template pages and their navigation entry.</summary>
public sealed class EmailTemplateAccessTests : IAsyncLifetime
{
    private readonly SlotterWebFactory _factory = new();

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync() => await _factory.DisposeAsync();

    [Fact]
    public async Task Pages_need_manage_email_templates()
    {
        using var editor = await _factory.SignedInClientAsync("editor", Permissions.ManageEmailTemplates);
        using var other = await _factory.SignedInClientAsync("other", [.. Permissions.All.Where(p => p != Permissions.ManageEmailTemplates)]);

        Assert.Contains("href=\"email-templates/booking-confirmation\"", await editor.GetStringAsync("/email-templates"));
        Assert.Contains("href=\"email-templates\"", await editor.GetStringAsync("/"));
        Assert.DoesNotContain("href=\"email-templates\"", await other.GetStringAsync("/"));
        foreach (var path in new[] { "/email-templates", "/email-templates/booking-confirmation" })
        {
            var denied = await other.GetAsync(path);
            Assert.Equal(HttpStatusCode.Redirect, denied.StatusCode);
            Assert.Contains("access-denied", denied.Headers.Location!.ToString(), StringComparison.OrdinalIgnoreCase);
        }
    }
}
