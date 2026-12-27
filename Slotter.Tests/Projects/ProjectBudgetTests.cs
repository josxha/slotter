using Slotter.Projects;

namespace Slotter.Tests.Projects;

public sealed class ProjectBudgetTests
{
    private static readonly DateOnly Today = new(2027, 1, 4);

    private static ProjectSpan Day(DateOnly day) => new(day, day);

    private static Project Project(bool mayOverdraw = false) => new()
    {
        Name = "Drone prototype", OwnerId = "owner", Budget = 100m, FirstDay = new DateOnly(2027, 1, 1), LastDay = new DateOnly(2027, 6, 30),
        MayOverdraw = mayOverdraw, Members = [new ProjectMember { UserId = "member" }],
    };

    [Theory]
    [InlineData("owner", true)]
    [InlineData("member", true)]
    [InlineData("other", false)]
    public void Owner_and_members_may_charge(string userId, bool expected) =>
        Assert.Equal(expected, ProjectBudget.IsAvailable(Project(), userId, Day(Today), Today));

    [Fact]
    public void Span_must_lie_within_the_period_that_has_not_ended()
    {
        var project = Project();
        Assert.False(ProjectBudget.IsAvailable(project, "member", Day(new DateOnly(2027, 7, 1)), Today));
        Assert.False(ProjectBudget.IsAvailable(project, "member", Day(new DateOnly(2026, 12, 31)), Today));
        Assert.False(ProjectBudget.IsAvailable(project, "member", Day(new DateOnly(2027, 6, 30)), new DateOnly(2027, 7, 1)));
        Assert.True(ProjectBudget.IsAvailable(project, "member", Day(new DateOnly(2027, 6, 30)), Today));
        var pastTheEnd = ProjectSpan.Of(new DateTime(2027, 6, 30, 20, 0, 0), new DateTime(2027, 7, 1, 8, 0, 0));
        Assert.False(ProjectBudget.IsAvailable(project, "member", pastTheEnd, Today));
        Assert.Equal(ProjectChargeProblem.NotAvailable, ProjectBudget.CheckKept(project, new ProjectBalance(100m, 0m, 0m), pastTheEnd, 1m, 1m));
    }

    [Fact]
    public void Span_ending_at_midnight_covers_only_the_days_before()
    {
        Assert.Equal(new ProjectSpan(new DateOnly(2027, 6, 30), new DateOnly(2027, 6, 30)),
            ProjectSpan.Of(new DateTime(2027, 6, 30, 20, 0, 0), new DateTime(2027, 7, 1)));
        Assert.Equal(new ProjectSpan(new DateOnly(2027, 6, 30), new DateOnly(2027, 6, 30)),
            ProjectSpan.Of(new DateTime(2027, 6, 30, 20, 0, 0), new DateTime(2027, 6, 30, 20, 0, 0)));
        Assert.True(ProjectSpan.Of(new DateTime(2027, 6, 30, 20, 0, 0), new DateTime(2027, 7, 1)).Within(Project()));
    }

    [Fact]
    public void Remaining_budget_counts_income_used_and_reserved() =>
        Assert.Equal(430m, new ProjectBalance(500m, 100m, 0m, 30m).Remaining);

    [Fact]
    public void Budget_limit_unless_overdrawn()
    {
        var balance = new ProjectBalance(100m, 90m, 0m);
        Assert.Equal(ProjectChargeProblem.BudgetExceeded, ProjectBudget.Check(Project(), balance, "member", Day(Today), Today, 12m));
        Assert.Null(ProjectBudget.Check(Project(), balance, "member", Day(Today), Today, 10m));
        Assert.Null(ProjectBudget.Check(Project(mayOverdraw: true), balance, "member", Day(Today), Today, 12m));
        Assert.Equal(ProjectChargeProblem.NotAvailable, ProjectBudget.Check(Project(), balance, "other", Day(Today), Today, 1m));
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("  ", null)]
    [InlineData(" Print prototype ", "Print prototype")]
    public void Purpose_is_trimmed(string? input, string? expected) => Assert.Equal(expected, ProjectBudget.CleanPurpose(input));
}
