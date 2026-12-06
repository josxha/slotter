using Slotter.Announcements;

namespace Slotter.Tests.Announcements;

public class AnnouncementRulesTests
{
    private static readonly DateOnly Today = new(2027, 3, 10);

    private static Announcement A(string title = "Closed on Friday", DateOnly? from = null, DateOnly? until = null, bool pinned = false,
        AnnouncementAudience audience = AnnouncementAudience.SignedIn, int id = 1, params string[] roles) => new()
    {
        Id = id,
        Title = title,
        Text = "The lab is closed.",
        VisibleFrom = from,
        VisibleUntil = until,
        Pinned = pinned,
        Audience = audience,
        CreatedAt = new DateTime(2027, 1, 1, 9, 0, 0),
        Roles = roles.Select(r => new AnnouncementRole { RoleId = r }).ToList(),
    };

    [Fact]
    public void Validation_reports_each_problem_at_its_field()
    {
        var a = A(title: "  ", from: Today, until: Today.AddDays(-1), audience: AnnouncementAudience.Roles);
        a.Text = new string('x', Announcement.TextMaxLength + 1);

        Assert.Equal(
            [
                (AnnouncementIssueCode.TitleRequired, AnnouncementFields.Title), (AnnouncementIssueCode.TextTooLong, AnnouncementFields.Text),
                (AnnouncementIssueCode.UntilBeforeFrom, AnnouncementFields.VisibleUntil), (AnnouncementIssueCode.RolesRequired, AnnouncementFields.Roles),
            ],
            AnnouncementRules.NormalizeAndValidate(a).Select(i => (i.Code, i.Field)));
    }

    [Fact]
    public void Normalizing_trims_and_drops_roles_unless_the_audience_is_roles()
    {
        var a = A(title: " Resin \r\n", roles: ["staff", "staff"]);
        a.Text = " Line 1\r\nLine 2 ";

        Assert.Empty(AnnouncementRules.NormalizeAndValidate(a));
        Assert.Equal(("Resin", "Line 1\nLine 2"), (a.Title, a.Text));
        Assert.Empty(a.Roles);

        var forRoles = A(audience: AnnouncementAudience.Roles, roles: ["staff", "staff"]);
        Assert.Empty(AnnouncementRules.NormalizeAndValidate(forRoles));
        Assert.Equal(["staff"], forRoles.Roles.Select(r => r.RoleId));
    }

    [Theory]
    [InlineData("2027-03-11", null, false)]
    [InlineData("2027-03-10", null, true)]
    [InlineData(null, "2027-03-10", true)]
    [InlineData(null, "2027-03-09", false)]
    [InlineData(null, null, true)]
    public void Visible_from_the_first_to_the_last_day(string? from, string? until, bool visible) =>
        Assert.Equal(visible, AnnouncementRules.IsVisible(A(from: Parse(from), until: Parse(until)), Today));

    [Fact]
    public void Without_first_day_visible_from_creation()
    {
        var a = A();

        Assert.False(AnnouncementRules.IsVisible(a, new DateOnly(2026, 12, 31)));
        Assert.True(AnnouncementRules.IsVisible(a, new DateOnly(2027, 1, 1)));
    }

    [Theory]
    [InlineData("2027-03-03", true)]
    [InlineData("2027-03-02", false)]
    public void New_for_seven_days(string from, bool isNew) =>
        Assert.Equal(isNew, AnnouncementRules.IsNew(A(from: Parse(from)), Today));

    [Fact]
    public void Audience_decides_who_sees_it()
    {
        IReadOnlySet<string> staff = new HashSet<string> { "staff" };
        IReadOnlySet<string> member = new HashSet<string> { "member" };

        Assert.True(AnnouncementRules.AppliesTo(A(audience: AnnouncementAudience.Everyone), null));
        Assert.False(AnnouncementRules.AppliesTo(A(audience: AnnouncementAudience.SignedIn), null));
        Assert.True(AnnouncementRules.AppliesTo(A(audience: AnnouncementAudience.SignedIn), member));
        Assert.True(AnnouncementRules.AppliesTo(A(audience: AnnouncementAudience.Roles, roles: "staff"), staff));
        Assert.False(AnnouncementRules.AppliesTo(A(audience: AnnouncementAudience.Roles, roles: "staff"), member));
        Assert.False(AnnouncementRules.AppliesTo(A(audience: AnnouncementAudience.Roles), staff));
    }

    [Fact]
    public void Pinned_first_then_newest_first()
    {
        var old = A("Old", from: new DateOnly(2027, 1, 1), id: 1);
        var pinned = A("Pinned", from: new DateOnly(2026, 12, 1), pinned: true, id: 2);
        var recent = A("Recent", from: new DateOnly(2027, 3, 1), id: 3);

        Assert.Equal(["Pinned", "Recent", "Old"], AnnouncementRules.Order([old, pinned, recent]).Select(a => a.Title));
    }

    private static DateOnly? Parse(string? date) => date is null ? null : DateOnly.Parse(date, System.Globalization.CultureInfo.InvariantCulture);
}
