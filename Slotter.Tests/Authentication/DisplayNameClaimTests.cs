using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Slotter.Authorization;
using Slotter.Data;
using Slotter.Tests.Web;

namespace Slotter.Tests.Authentication;

public sealed class DisplayNameClaimTests : IDisposable
{
    private readonly SlotterWebFactory _factory = new();

    public void Dispose() => _factory.Dispose();

    [Theory]
    [InlineData("Jane", "Doe", "Jane Doe")]
    [InlineData(null, null, "jdoe")]
    public async Task Principal_carries_full_name_or_user_name(string? first, string? last, string expected)
    {
        using var scope = _factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = new ApplicationUser { UserName = "jdoe", Email = "jdoe@example.org", FirstName = first, LastName = last };
        Assert.True((await users.CreateAsync(user)).Succeeded);

        var principal = await scope.ServiceProvider.GetRequiredService<IUserClaimsPrincipalFactory<ApplicationUser>>().CreateAsync(user);

        Assert.Equal(expected, principal.DisplayName());
    }
}
