using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Slotter.ViewAs;
using Slotter.Bookables;
using Slotter.EventLog;
using Slotter.Tests.Bookings;
using Slotter.Users;
using Slotter.Wiki;

namespace Slotter.Tests.Wiki;

public sealed class WikiServiceTests : BookingTestBase
{
    private static readonly ClaimsPrincipal Visitor = new(new ClaimsIdentity());

    private readonly WikiService _service;

    public WikiServiceTests()
    {
        _service = Scope.ServiceProvider.GetRequiredService<WikiService>();
        F.Time.SetLocal(new DateTime(2027, 3, 10, 9, 0, 0));
    }

    private async Task<string> CreateAsync(string title, WikiAudience audience = WikiAudience.Public, string content = "<p>Text</p>",
        int? parentId = null, string address = "", string[]? roles = null, int? resource = null)
    {
        var result = await _service.SaveAsync(Admin, new WikiPage
        {
            Title = title,
            Address = address,
            Content = content,
            Audience = audience,
            ParentId = parentId,
            Roles = (roles ?? []).Select(r => new WikiPageRole { RoleId = r }).ToList(),
            ResourceId = resource,
        });
        Assert.True(result.Succeeded, string.Join(", ", result.Errors.Select(e => e.Code)));
        return result.Address!;
    }

    private async Task<WikiPage> EditAsync(string address) => (await _service.GetForEditAsync(address))!;

    private static List<string> Titles(IEnumerable<WikiTreeNode> nodes) =>
        nodes.SelectMany(n => new[] { n.Page.Title }.Concat(Titles(n.Children))).ToList();

    [Fact]
    public async Task Address_comes_from_the_title_and_stays_after_renaming()
    {
        await InitAsync();
        Assert.Equal("laser-cutter-safety-rules", await CreateAsync("Laser cutter: Safety rules"));
        Assert.Equal("laser-cutter-safety-rules-2", await CreateAsync("Laser cutter safety rules"));

        var page = await EditAsync("laser-cutter-safety-rules");
        page.Title = "Laser cutter Trotec";
        Assert.True((await _service.SaveAsync(Admin, page)).Succeeded);
        Assert.Equal("Laser cutter Trotec", (await EditAsync("laser-cutter-safety-rules")).Title);
    }

    [Fact]
    public async Task Address_can_be_changed_when_editing()
    {
        await InitAsync();
        await CreateAsync("Laser cutter");
        await CreateAsync("Milling machine");

        var page = await EditAsync("laser-cutter");
        page.Address = " trotec ";
        var result = await _service.SaveAsync(Admin, page);
        Assert.Equal("trotec", result.Address);
        Assert.Equal(WikiPageState.NotFound, (await _service.GetViewAsync(Admin, "laser-cutter")).State);
        Assert.Equal("Laser cutter", (await _service.GetViewAsync(Admin, "trotec")).View!.Page.Title);

        page = await EditAsync("trotec");
        page.Address = "milling-machine";
        Assert.Equal(WikiIssueCode.AddressTaken, Assert.Single((await _service.SaveAsync(Admin, page)).Errors).Code);
        page.Address = "";
        var empty = Assert.Single((await _service.SaveAsync(Admin, page)).Errors);
        Assert.Equal((WikiIssueCode.AddressInvalid, WikiFields.Address), (empty.Code, empty.Field));
    }

    [Fact]
    public async Task Sections_are_top_level_pages_with_preview_and_readable_children()
    {
        await InitAsync();
        var machines = await _service.GetViewAsync(Admin, await CreateAsync("Machines", content: "<p>All   machines</p><p>of the lab</p>"));
        await CreateAsync("Milling machine", parentId: machines.View!.Page.Id);
        await CreateAsync("Laser cutter", parentId: machines.View.Page.Id);
        await CreateAsync("Staff notes", WikiAudience.Roles, parentId: machines.View.Page.Id, roles: [StaffRole]);
        await CreateAsync("About", content: "");

        var sections = await _service.GetSectionsAsync(Visitor);

        Assert.Equal(["About", "Machines"], sections.Select(s => s.Page.Title));
        Assert.Equal("", sections[0].Preview);
        Assert.Equal("All machines of the lab", sections[1].Preview);
        Assert.Equal(["Laser cutter", "Milling machine"], sections[1].Children.Select(c => c.Title));
    }

    [Fact]
    public async Task Page_view_has_the_readable_tree()
    {
        await InitAsync();
        var machines = await _service.GetViewAsync(Admin, await CreateAsync("Machines"));
        await CreateAsync("Laser cutter", parentId: machines.View!.Page.Id);
        await CreateAsync("Staff area", WikiAudience.Roles, roles: [StaffRole]);

        var view = (await _service.GetViewAsync(Visitor, "laser-cutter")).View!;

        Assert.Equal(["Machines", "Laser cutter"], Titles(view.Tree));
    }

    [Fact]
    public async Task Invalid_or_taken_address_and_duplicate_title_are_rejected()
    {
        await InitAsync();
        await CreateAsync("Laser cutter safety", address: "laser");

        var invalid = await _service.SaveAsync(Admin, new WikiPage { Title = "A", Address = "Laser Cutter" });
        Assert.Equal((WikiIssueCode.AddressInvalid, WikiFields.Address), (Assert.Single(invalid.Errors).Code, invalid.Errors[0].Field));
        var reserved = await _service.SaveAsync(Admin, new WikiPage { Title = "B", Address = "new" });
        Assert.Equal(WikiIssueCode.AddressInvalid, Assert.Single(reserved.Errors).Code);
        var taken = await _service.SaveAsync(Admin, new WikiPage { Title = "C", Address = "laser" });
        Assert.Equal(WikiIssueCode.AddressTaken, Assert.Single(taken.Errors).Code);
        var duplicate = await _service.SaveAsync(Admin, new WikiPage { Title = "laser cutter SAFETY" });
        Assert.Equal((WikiIssueCode.TitleTaken, WikiFields.Title), (Assert.Single(duplicate.Errors).Code, duplicate.Errors[0].Field));
    }

    [Fact]
    public async Task Content_is_sanitized_when_saved()
    {
        await InitAsync();
        var address = await CreateAsync("Rules", content: "<p><script>x()</script><strong>Wear goggles</strong><a href=\"javascript:alert(1)\">Click</a></p>");
        Assert.Equal("<p><strong>Wear goggles</strong>Click</p>", (await EditAsync(address)).Content);
    }

    [Fact]
    public async Task Audience_and_parent_decide_who_reads_a_page()
    {
        await InitAsync();
        await CreateAsync("Machines");
        var staffArea = await CreateAsync("Staff area", WikiAudience.Roles, roles: [StaffRole]);
        var staffId = (await EditAsync(staffArea)).Id;
        await CreateAsync("Opening checklist", parentId: staffId);
        await CreateAsync("Members only", WikiAudience.SignedIn);

        Assert.Equal(["Machines"], Titles(await _service.GetTreeAsync(Visitor)));
        Assert.Equal(["Machines", "Members only"], Titles(await _service.GetTreeAsync(P(Jdoe))));
        Assert.Equal(["Machines", "Members only", "Staff area", "Opening checklist"], Titles(await _service.GetTreeAsync(P(Assistant))));

        Assert.Equal(WikiPageState.SignInRequired, (await _service.GetViewAsync(Visitor, "opening-checklist")).State);
        Assert.Equal(WikiPageState.NotFound, (await _service.GetViewAsync(P(Jdoe), "opening-checklist")).State);
        Assert.Equal(WikiPageState.NotFound, (await _service.GetViewAsync(P(Jdoe), "unknown")).State);
        var (state, view) = await _service.GetViewAsync(P(Assistant), "opening-checklist");
        Assert.Equal(WikiPageState.Found, state);
        Assert.Equal(["Staff area"], view!.Parents.Select(p => p.Title));

        Assert.True(await _service.ShowsEntryAsync(Visitor));
    }

    [Fact]
    public async Task Navigation_entry_needs_a_readable_page_or_the_permission()
    {
        await InitAsync();
        Assert.True(await _service.ShowsEntryAsync(Admin));
        Assert.False(await _service.ShowsEntryAsync(P(Jdoe)));
        await CreateAsync("Staff area", WikiAudience.Roles, roles: [StaffRole]);
        Assert.False(await _service.ShowsEntryAsync(Visitor));
        Assert.True(await _service.ShowsEntryAsync(P(Assistant)));
    }

    [Fact]
    public async Task Deleting_the_last_role_leaves_the_page_to_managers()
    {
        await InitAsync();
        await CreateAsync("Staff area", WikiAudience.Roles, roles: [StaffRole]);
        Assert.True((await F.Roles(Scope).DeleteAsync(Admin, StaffRole)).Succeeded);

        Assert.Empty(await _service.GetTreeAsync(P(Assistant)));
        Assert.Equal(["Staff area"], Titles(await _service.GetTreeAsync(Admin)));
    }

    [Fact]
    public async Task Cycle_and_unknown_parent_are_rejected()
    {
        await InitAsync();
        var machines = await EditAsync(await CreateAsync("Machines"));
        await CreateAsync("Laser cutter", parentId: machines.Id);
        var laser = await EditAsync("laser-cutter");

        machines.ParentId = laser.Id;
        var cycle = await _service.SaveAsync(Admin, machines);
        Assert.Equal((WikiIssueCode.ParentCycle, WikiFields.Parent), (Assert.Single(cycle.Errors).Code, cycle.Errors[0].Field));
        var unknown = await _service.SaveAsync(Admin, new WikiPage { Title = "X", ParentId = 9999 });
        Assert.Equal(WikiIssueCode.ParentNotFound, Assert.Single(unknown.Errors).Code);
        Assert.DoesNotContain(await _service.GetParentChoicesAsync(machines.Id), p => p.Id == laser.Id || p.Id == machines.Id);
        Assert.Equal(["Machines"], (await _service.GetParentChoicesAsync(laser.Id)).Select(p => p.Title));
    }

    [Fact]
    public async Task Search_finds_readable_pages_by_title_and_text()
    {
        await InitAsync();
        await CreateAsync("Laser cutter", content: "<p>Wear <strong>goggles</strong> at all times</p>");
        await CreateAsync("Goggles", content: "<p>Where they are</p>");
        await CreateAsync("Rules", content: "<p>Be careful</p>");
        await CreateAsync("Staff goggles", WikiAudience.Roles, roles: [StaffRole]);

        Assert.Equal(["Goggles", "Laser cutter"], (await _service.SearchAsync(P(Jdoe), "GOGGLES")).Select(p => p.Title));
        Assert.Empty(await _service.SearchAsync(P(Jdoe), "strong"));
        Assert.Empty(await _service.SearchAsync(P(Jdoe), "  "));
        Assert.Empty(await _service.SearchAsync(P(Jdoe), "100%"));
        Assert.Contains("Staff goggles", (await _service.SearchAsync(P(Assistant), "goggles")).Select(p => p.Title));
    }

    [Fact]
    public async Task Versions_are_kept_for_title_and_content_changes_only()
    {
        await InitAsync();
        var address = await CreateAsync("Laser cutter", content: "<p>Wear goggles</p>");
        var page = await EditAsync(address);
        page.Audience = WikiAudience.SignedIn;
        Assert.True((await _service.SaveAsync(Admin, page)).Succeeded);
        Assert.Single((await _service.GetVersionsAsync(address))!);

        F.Time.SetLocal(new DateTime(2027, 3, 11, 9, 0, 0));
        page = await EditAsync(address);
        page.Content = "<p>Wear gloves</p>";
        Assert.True((await _service.SaveAsync(Admin, page)).Succeeded);

        var versions = (await _service.GetVersionsAsync(address))!;
        Assert.Equal([2, 1], versions.Select(v => v.Number));
        Assert.Equal("admin", versions[0].AuthorName);
        Assert.Null(await _service.GetVersionsAsync("unknown"));
    }

    [Fact]
    public async Task Restore_keeps_the_old_version_as_new_one()
    {
        await InitAsync();
        var address = await CreateAsync("Laser cutter", content: "<p>Wear goggles</p>");
        var page = await EditAsync(address);
        page.Content = "<p>Nothing</p>";
        Assert.True((await _service.SaveAsync(Admin, page)).Succeeded);

        Assert.Equal(WikiIssueCode.NotAllowed, Assert.Single((await _service.RestoreAsync(P(Jdoe), address, 1)).Errors).Code);
        Assert.Equal(WikiIssueCode.NotFound, Assert.Single((await _service.RestoreAsync(Admin, address, 9)).Errors).Code);
        Assert.True((await _service.RestoreAsync(Admin, address, 1)).Succeeded);

        Assert.Equal("<p>Wear goggles</p>", (await EditAsync(address)).Content);
        var versions = (await _service.GetVersionsAsync(address))!;
        Assert.Equal((3, "admin"), (versions[0].Number, versions[0].AuthorName));
        Assert.Contains((EventTypes.Wiki.Restored, "Laser cutter"), (await F.EventsAsync()).Select(e => (e.Type, e.SubjectName)));
    }

    [Fact]
    public async Task Restore_with_a_title_now_used_elsewhere_is_rejected()
    {
        await InitAsync();
        var address = await CreateAsync("Laser cutter");
        var page = await EditAsync(address);
        page.Title = "Laser";
        Assert.True((await _service.SaveAsync(Admin, page)).Succeeded);
        await CreateAsync("Laser cutter");

        Assert.Equal(WikiIssueCode.TitleTaken, Assert.Single((await _service.RestoreAsync(Admin, address, 1)).Errors).Code);
    }

    [Fact]
    public async Task Save_based_on_an_older_revision_is_rejected()
    {
        await InitAsync();
        var address = await CreateAsync("Laser cutter");
        var mine = await EditAsync(address);
        var theirs = await EditAsync(address);
        theirs.Content = "<p>Theirs</p>";
        Assert.True((await _service.SaveAsync(Admin, theirs)).Succeeded);

        mine.Content = "<p>Mine</p>";
        Assert.Equal(WikiIssueCode.ChangedMeanwhile, Assert.Single((await _service.SaveAsync(Admin, mine)).Errors).Code);
    }

    [Fact]
    public async Task Delete_rejects_pages_with_children_and_removes_versions()
    {
        await InitAsync();
        var machines = await EditAsync(await CreateAsync("Machines"));
        var laser = await EditAsync(await CreateAsync("Laser cutter", parentId: machines.Id));

        var rejected = await _service.DeleteAsync(Admin, machines.Id);
        Assert.Equal((WikiIssueCode.HasChildren, 1), (Assert.Single(rejected.Errors).Code, rejected.Errors[0].Count));
        Assert.Equal(WikiIssueCode.NotAllowed, Assert.Single((await _service.DeleteAsync(P(Jdoe), laser.Id)).Errors).Code);
        Assert.True((await _service.DeleteAsync(Admin, laser.Id)).Succeeded);
        Assert.True((await _service.DeleteAsync(Admin, machines.Id)).Succeeded);
        Assert.Equal(WikiIssueCode.NotFound, Assert.Single((await _service.DeleteAsync(Admin, machines.Id)).Errors).Code);
        Assert.Empty(await _service.GetTreeAsync(Admin));
    }

    [Fact]
    public async Task Resource_pages_form_the_resource_tree_and_need_sign_in()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter");
        await CreateResourceAsync("Drill");
        var safety = await CreateAsync("Laser cutter safety", resource: laser);
        await CreateAsync("Lenses", parentId: (await EditAsync(safety)).Id);
        await CreateAsync("Laser cutter maintenance", WikiAudience.Roles, roles: [StaffRole], resource: laser);
        await CreateAsync("Workshop rules");

        var trees = await _service.GetResourceTreesAsync(P(Jdoe));
        Assert.Equal(["Drill", "Laser cutter"], trees.Select(t => t.Page.Title));
        Assert.Equal(WikiRules.ResourceAddress(laser), trees[1].Page.Address);
        Assert.Equal(["Laser cutter safety", "Lenses"], Titles(trees[1].Children));
        Assert.Equal(["Laser cutter maintenance", "Laser cutter safety", "Lenses"], Titles((await _service.GetResourceTreesAsync(P(Assistant)))[1].Children));
        Assert.Equal(["Workshop rules"], Titles(await _service.GetTreeAsync(P(Jdoe))));
        Assert.Equal(["Workshop rules"], (await _service.GetSectionsAsync(P(Jdoe))).Select(s => s.Page.Title));

        Assert.Empty(await _service.GetResourceTreesAsync(Visitor));
        Assert.Equal(WikiPageState.SignInRequired, (await _service.GetViewAsync(Visitor, "lenses")).State);

        var lenses = (await _service.GetViewAsync(P(Jdoe), "lenses")).View!;
        Assert.Equal(["Laser cutter", "Laser cutter safety"], lenses.Parents.Select(p => p.Title));
        Assert.Equal(["Laser cutter", "Laser cutter safety", "Lenses"], Titles(lenses.Tree));
        Assert.Empty(lenses.Resources);
        var rules = (await _service.GetViewAsync(P(Jdoe), "workshop-rules")).View!;
        Assert.Equal(["Drill", "Laser cutter"], rules.Resources.Select(r => r.Title));
        Assert.Equal(["Workshop rules"], Titles(rules.Tree));
        Assert.Contains(await _service.GetResourceChoicesAsync(), r => r.Name == "Drill");
        Assert.Contains(await _service.GetRoleChoicesAsync(), r => r.Id == StaffRole);
    }

    [Fact]
    public async Task Resource_view_shows_the_settings_that_apply()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter", r =>
        {
            r.Description = "CO2 laser";
            r.SlotMinutes = 30;
            r.BookableByAll = false;
            r.OwnAccessRoles.Add(new ResourceRole { RoleId = StaffRole });
        });

        var (state, view) = await _service.GetResourceViewAsync(P(Jdoe), laser);

        Assert.Equal(WikiPageState.Found, state);
        Assert.Equal(("Laser cutter", "CO2 laser", 30), (view!.Resource.Name, view.Resource.Description, view.Resource.SlotMinutes));
        Assert.False(view.Resource.BookableByAll);
        Assert.Single(view.Resource.AccessRoles);
        Assert.Equal(["Laser cutter"], Titles(view.Tree));
        Assert.Equal(WikiPageState.SignInRequired, (await _service.GetResourceViewAsync(Visitor, laser)).State);
        Assert.Equal(WikiPageState.NotFound, (await _service.GetResourceViewAsync(P(Jdoe), laser + 100)).State);
    }

    [Fact]
    public async Task Pages_of_a_deleted_resource_become_top_level_pages()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter");
        var safety = await CreateAsync("Laser cutter safety", resource: laser);

        Assert.True((await Resources.DeleteAsync(Admin, laser)).Succeeded);

        Assert.Null((await EditAsync(safety)).ResourceId);
        Assert.Equal(["Laser cutter safety"], Titles(await _service.GetTreeAsync(P(Jdoe))));
    }

    [Fact]
    public async Task Unknown_resource_is_rejected_and_a_child_page_has_no_resource()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter");
        var unknown = await _service.SaveAsync(Admin, new WikiPage { Title = "A", ResourceId = laser + 100 });
        Assert.Equal((WikiIssueCode.ParentNotFound, WikiFields.Parent), (Assert.Single(unknown.Errors).Code, unknown.Errors[0].Field));

        var machines = await CreateAsync("Machines");
        var child = await CreateAsync("Child", parentId: (await EditAsync(machines)).Id, resource: laser);
        Assert.Null((await EditAsync(child)).ResourceId);
    }

    [Fact]
    public async Task Only_managers_change_pages_and_changes_are_logged()
    {
        await InitAsync();
        Assert.Equal(WikiIssueCode.NotAllowed, Assert.Single((await _service.SaveAsync(P(Jdoe), new WikiPage { Title = "x" })).Errors).Code);
        var address = await CreateAsync("Laser cutter safety");
        var page = await EditAsync(address);
        page.Content = "<p>New</p>";
        Assert.True((await _service.SaveAsync(Admin, page)).Succeeded);

        var logged = (await F.EventsAsync()).Where(e => e.Category == EventCategory.Wiki).Select(e => e.Type).Order().ToList();
        Assert.Equal([EventTypes.Wiki.Changed, EventTypes.Wiki.Created], logged);
    }

    [Fact]
    public async Task Versions_of_a_deleted_account_show_no_author()
    {
        await InitAsync();
        var roles = F.Roles(Scope);
        var editors = (await roles.SaveAsync(Admin, null, "Editors", [Slotter.Authorization.Permissions.ManageWiki])).Id!;
        Assert.True((await roles.AddMemberAsync(Admin, editors, Ben.Id)).Succeeded);
        var result = await _service.SaveAsync(P(Ben), new WikiPage { Title = "Laser cutter", Audience = WikiAudience.Public });
        Assert.True(result.Succeeded);

        Assert.True((await Scope.ServiceProvider.GetRequiredService<UserAdminService>().DeleteAsync(Admin, Ben.Id, true)).Succeeded);

        var version = Assert.Single((await _service.GetVersionsAsync(result.Address!))!);
        Assert.Null(version.AuthorName);
    }

    [Fact]
    public void Author_name_prefers_the_full_name() =>
        Assert.Equal(("Sam Assistant", "ben"), (WikiService.AuthorName("assistant", "Sam", "Assistant"), WikiService.AuthorName("ben", null, " ")));

    /// <summary><paramref name="user"/> in a view as <paramref name="roles"/>, set as the current request so the view applies.</summary>
    private ClaimsPrincipal InViewAs(Slotter.Data.ApplicationUser user, params (string Id, string Name)[] roles)
    {
        var identity = new ClaimsIdentity(P(user).Claims, "test");
        ViewClaims.Add(identity, user.Id, null, false, roles);
        var principal = new ClaimsPrincipal(identity);
        Scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>().HttpContext = new DefaultHttpContext { User = principal };
        return principal;
    }

    [Fact]
    public async Task View_as_roles_decides_which_pages_are_readable()
    {
        await InitAsync();
        await CreateAsync("Staff area", WikiAudience.Roles, roles: [StaffRole]);

        Assert.Equal(WikiPageState.Found, (await _service.GetViewAsync(InViewAs(Jdoe, (StaffRole, "Staff")), "staff-area")).State);
        Assert.Equal(WikiPageState.NotFound, (await _service.GetViewAsync(InViewAs(Assistant, (MemberRole, "Member")), "staff-area")).State);
        Assert.Empty(await _service.SearchAsync(InViewAs(Assistant, (MemberRole, "Member")), "Staff"));
    }

    [Fact]
    public async Task Rejected_save_leaves_the_form_input_unchanged()
    {
        await InitAsync();
        var input = new WikiPage
        {
            Title = " ", Content = "<p>Text</p><script>x()</script>", Audience = WikiAudience.SignedIn,
            Roles = [new WikiPageRole { RoleId = StaffRole }],
        };

        Assert.False((await _service.SaveAsync(Admin, input)).Succeeded);

        Assert.Equal(("<p>Text</p><script>x()</script>", StaffRole), (input.Content, Assert.Single(input.Roles).RoleId));
    }

    [Fact]
    public async Task Role_choices_leave_out_signed_in_users_and_administrators() =>
        Assert.DoesNotContain(await (await InitThenAsync()).GetRoleChoicesAsync(),
            r => r.Id is Slotter.Authorization.BuiltInRoles.SignedInUsersId || Slotter.Authorization.BuiltInRoles.HoldsAllPermissions(r.Id));

    private async Task<WikiService> InitThenAsync()
    {
        await InitAsync();
        return _service;
    }
}
