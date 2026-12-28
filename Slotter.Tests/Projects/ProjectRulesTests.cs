using Slotter.Projects;

namespace Slotter.Tests.Projects;

public sealed class ProjectRulesTests
{
    [Theory]
    [InlineData(ProjectVisibility.Public, false, true)]
    [InlineData(ProjectVisibility.SignedIn, false, false)]
    [InlineData(ProjectVisibility.SignedIn, true, true)]
    public void Read_follows_visibility(ProjectVisibility visibility, bool signedIn, bool expected) =>
        Assert.Equal(expected, ProjectRules.CanRead(visibility, signedIn));

    [Fact]
    public void Members_and_moderators_change_a_project()
    {
        string[] members = ["jdoe"];
        Assert.True(ProjectRules.CanChange(members, "jdoe", false));
        Assert.False(ProjectRules.CanChange(members, "anna", false));
        Assert.False(ProjectRules.CanChange(members, null, false));
        Assert.True(ProjectRules.CanChange(members, "anna", true));
        Assert.False(ProjectRules.CanChange([], "jdoe", false));
        Assert.True(ProjectRules.CanChange([], "anna", true));
    }

    [Theory]
    [InlineData("https://example.org/plywood", true)]
    [InlineData("http://example.org", true)]
    [InlineData("javascript:alert(1)", false)]
    [InlineData("ftp://example.org/file", false)]
    [InlineData("/projects/1", false)]
    [InlineData("example.org", false)]
    [InlineData("https://example.org/a b", false)]
    public void Web_links_are_absolute_http_urls(string url, bool valid) => Assert.Equal(valid, ProjectRules.IsValidUrl(url));

    [Fact]
    public void Too_long_web_link_is_invalid() => Assert.False(ProjectRules.IsValidUrl("https://example.org/" + new string('a', ProjectItem.UrlMaxLength)));

    [Fact]
    public void Validation_trims_numbers_and_reports_each_field()
    {
        var project = new Project
        {
            Title = "  Laser-cut box ",
            Items =
            [
                new ProjectItem { Name = " Plywood ", Description = " ", Count = 2, Url = " https://example.org " },
                new ProjectItem { Name = "", Count = 0, Url = "javascript:alert(1)", Description = new string('a', ProjectItem.DescriptionMaxLength + 1) },
                new ProjectItem { Name = new string('a', ProjectItem.NameMaxLength + 1), Count = ProjectItem.MaxCount + 1 },
            ],
        };

        var issues = ProjectRules.NormalizeAndValidate(project);

        Assert.Equal("Laser-cut box", project.Title);
        Assert.Equal(("Plywood", null, "https://example.org", 0), (project.Items[0].Name, project.Items[0].Description, project.Items[0].Url, project.Items[0].Position));
        Assert.Equal(2, project.Items[2].Position);
        Assert.Equal(
        [
            (ProjectIssueCode.ItemNameRequired, "Items[1].Name"),
            (ProjectIssueCode.ItemDescriptionTooLong, "Items[1].Description"),
            (ProjectIssueCode.ItemCountInvalid, "Items[1].Count"),
            (ProjectIssueCode.ItemUrlInvalid, "Items[1].Url"),
            (ProjectIssueCode.ItemNameTooLong, "Items[2].Name"),
            (ProjectIssueCode.ItemCountInvalid, "Items[2].Count"),
        ], issues.Select(i => (i.Code, i.Field)));
    }

    [Fact]
    public void Title_is_required_and_limited()
    {
        Assert.Equal(ProjectIssueCode.TitleRequired, Assert.Single(ProjectRules.NormalizeAndValidate(new Project { Title = " " })).Code);
        Assert.Equal(ProjectIssueCode.TitleTooLong, Assert.Single(ProjectRules.NormalizeAndValidate(new Project { Title = new string('a', 201) })).Code);
        Assert.Equal(ProjectIssueCode.ContentTooLong,
            Assert.Single(ProjectRules.NormalizeAndValidate(new Project { Title = "a", Content = new string('a', Project.ContentMaxLength + 1) })).Code);
    }
}
