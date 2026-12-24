using System.Globalization;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using Slotter.Authorization;
using Slotter.Bookings;
using Slotter.Data;
using Slotter.EventLog;
using Slotter.Localization;
using Slotter.Resources;

namespace Slotter.Email;

/// <summary>Fields of the template form, used in <see cref="EmailTemplateIssue.Field"/>.</summary>
public static class EmailTemplateFields
{
    public const string General = "";
    public const string Subject = "Subject";
    public const string Body = "Body";
    public const string ActionLabel = "ActionLabel";
}

public enum EmailTemplateIssueCode
{
    NotAllowed,
    UnknownType,
    Required,
    TooLong,
    UnknownPlaceholder,
    MissingPlaceholder,
    BodyOnlyPlaceholder,
}

/// <summary>A validation error; <paramref name="Placeholder"/> names the placeholder for placeholder errors.</summary>
public sealed record EmailTemplateIssue(EmailTemplateIssueCode Code, string Field, string? Placeholder = null);

/// <summary>Subject, body and action label as entered in the form.</summary>
public sealed record EmailTemplateInput(string Subject, string BodyHtml, string ActionLabel);

/// <summary>
/// Customized email templates: defaults from resx, validation, save and reset. Changes require
/// <see cref="Permissions.ManageEmailTemplates"/> and are recorded in the event log.
/// </summary>
public sealed class EmailTemplateService(
    IDbContextFactory<ApplicationDbContext> dbFactory,
    PermissionStore permissions,
    LocalClock clock,
    IEventRecorder events,
    IStringLocalizer<AppStrings> localizer) : IEmailTemplateSource
{
    /// <summary>The supported culture for <paramref name="culture"/>: itself, its language, or the default.</summary>
    public static string CultureKey(CultureInfo culture)
    {
        foreach (var name in new[] { culture.Name, culture.TwoLetterISOLanguageName })
        {
            if (LocalizationExtensions.SupportedCultures.Contains(name))
            {
                return name;
            }
        }

        return LocalizationExtensions.DefaultCulture;
    }

    public EmailTemplate? Find(string type, string culture)
    {
        // Synchronous: rendering runs inside a culture switch of the senders; one indexed row per email.
        using var db = dbFactory.CreateDbContext();
        return db.EmailTemplates.AsNoTracking().FirstOrDefault(t => t.Type == type && t.Culture == culture);
    }

    /// <summary>The default template of <paramref name="type"/> in <paramref name="culture"/>, body as HTML.</summary>
    public EmailTemplateContent GetDefault(string type, string culture) =>
        InCulture(culture, () => Default(localizer, type));

    /// <summary>The default template in the current UI culture.</summary>
    public static EmailTemplateContent Default(IStringLocalizer localizer, string type) =>
        new(localizer[$"Email_{type}_Subject"], EmailHtml.FromText(localizer[$"Email_{type}_Body"]), localizer[$"Email_{type}_Action"]);

    /// <summary>Example values of the placeholders of <paramref name="type"/> in <paramref name="culture"/>, for the preview.</summary>
    public IReadOnlyDictionary<string, string> GetExamples(string type, string culture) =>
        InCulture(culture, () => EmailPlaceholders.For(type).Where(p => !EmailPlaceholders.IsBranding(p.Name)).ToDictionary(p => p.Name, p => localizer[$"EmailPlaceholder_{p.Name}_Example"].Value));

    /// <summary>The customized template, else the default.</summary>
    public async Task<EmailTemplateContent> GetAsync(string type, string culture, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var custom = await db.EmailTemplates.AsNoTracking().FirstOrDefaultAsync(t => t.Type == type && t.Culture == culture, ct);
        return custom is null
            ? GetDefault(type, culture)
            : new EmailTemplateContent(custom.Subject, custom.BodyHtml, custom.ActionLabel, Customized: true);
    }

    /// <summary>Type and culture of every customized template.</summary>
    public async Task<HashSet<(string Type, string Culture)>> GetCustomizedAsync(CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var rows = await db.EmailTemplates.AsNoTracking().Select(t => new { t.Type, t.Culture }).ToListAsync(ct);
        return rows.Select(r => (r.Type, r.Culture)).ToHashSet();
    }

    /// <summary>Sanitizes the body and checks lengths and placeholders. Returns the sanitized input and the errors.</summary>
    public static (EmailTemplateInput Input, List<EmailTemplateIssue> Issues) Validate(string type, EmailTemplateInput input)
    {
        var issues = new List<EmailTemplateIssue>();
        if (!EmailPlaceholders.IsType(type))
        {
            issues.Add(new(EmailTemplateIssueCode.UnknownType, EmailTemplateFields.General));
            return (input, issues);
        }

        var normalized = new EmailTemplateInput(
            (input.Subject ?? "").Trim(), EmailHtml.Sanitize(input.BodyHtml ?? ""), (input.ActionLabel ?? "").Trim());
        Check(EmailTemplateFields.Subject, normalized.Subject, EmailTemplate.SubjectMaxLength);
        Check(EmailTemplateFields.ActionLabel, normalized.ActionLabel, EmailTemplate.ActionLabelMaxLength);
        Check(EmailTemplateFields.Body, EmailHtml.ToText(normalized.BodyHtml), EmailTemplate.BodyMaxLength, normalized.BodyHtml.Length);

        var offered = EmailPlaceholders.For(type);
        foreach (var (field, text) in new[] { (EmailTemplateFields.Subject, normalized.Subject), (EmailTemplateFields.Body, normalized.BodyHtml) })
        {
            issues.AddRange(EmailHtml.PlaceholdersIn(text, html: field == EmailTemplateFields.Body).Where(p => offered.All(o => o.Name != p))
                .Select(p => new EmailTemplateIssue(EmailTemplateIssueCode.UnknownPlaceholder, field, p)));
        }

        issues.AddRange(EmailHtml.PlaceholdersIn(normalized.Subject, html: false).Where(p => offered.Any(o => o.Name == p && o.BodyOnly))
            .Select(p => new EmailTemplateIssue(EmailTemplateIssueCode.BodyOnlyPlaceholder, EmailTemplateFields.Subject, p)));

        var used = EmailHtml.PlaceholdersIn(normalized.Subject, html: false).Concat(EmailHtml.PlaceholdersIn(normalized.BodyHtml)).ToHashSet();
        issues.AddRange(offered.Where(p => p.Required && !used.Contains(p.Name))
            .Select(p => new EmailTemplateIssue(EmailTemplateIssueCode.MissingPlaceholder, EmailTemplateFields.Body, p.Name)));
        return (normalized, issues);

        void Check(string field, string value, int max, int? length = null)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                issues.Add(new(EmailTemplateIssueCode.Required, field));
            }
            else if ((length ?? value.Length) > max)
            {
                issues.Add(new(EmailTemplateIssueCode.TooLong, field));
            }
        }
    }

    /// <summary>Saves a customized template (sanitized). Returns the errors; nothing is saved while errors exist.</summary>
    public async Task<List<EmailTemplateIssue>> SaveAsync(ClaimsPrincipal actor, string type, string culture, EmailTemplateInput input,
        CancellationToken ct = default)
    {
        if (!await MayManageAsync(actor, ct))
        {
            return [new(EmailTemplateIssueCode.NotAllowed, EmailTemplateFields.General)];
        }

        var (normalized, issues) = Validate(type, input);
        if (!LocalizationExtensions.SupportedCultures.Contains(culture))
        {
            issues.Add(new(EmailTemplateIssueCode.UnknownType, EmailTemplateFields.General));
        }

        if (issues.Count > 0)
        {
            return issues;
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var entity = await db.EmailTemplates.FirstOrDefaultAsync(t => t.Type == type && t.Culture == culture, ct);
        if (entity is null)
        {
            entity = new EmailTemplate { Type = type, Culture = culture };
            db.EmailTemplates.Add(entity);
        }

        entity.Subject = normalized.Subject;
        entity.BodyHtml = normalized.BodyHtml;
        entity.ActionLabel = normalized.ActionLabel;
        entity.UpdatedAt = clock.UtcNow;
        await db.SaveChangesAsync(ct);
        await RecordAsync(actor, EventTypes.System.EmailTemplateChanged, type, culture);
        return [];
    }

    /// <summary>Removes the customization; emails use the default again. Returns false without permission.</summary>
    public async Task<bool> ResetAsync(ClaimsPrincipal actor, string type, string culture, CancellationToken ct = default)
    {
        if (!await MayManageAsync(actor, ct))
        {
            return false;
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        if (await db.EmailTemplates.FirstOrDefaultAsync(t => t.Type == type && t.Culture == culture, ct) is not { } entity)
        {
            return true;
        }

        db.EmailTemplates.Remove(entity);
        await db.SaveChangesAsync(ct);
        await RecordAsync(actor, EventTypes.System.EmailTemplateReset, type, culture);
        return true;
    }

    private async Task<bool> MayManageAsync(ClaimsPrincipal actor, CancellationToken ct) =>
        actor.FindFirstValue(ClaimTypes.NameIdentifier) is { } userId
        && await permissions.HasPermissionAsync(userId, Permissions.ManageEmailTemplates, ct);

    private Task RecordAsync(ClaimsPrincipal actor, string eventType, string type, string culture) =>
        events.RecordAsync(new EventRecord(EventLevel.Information, EventCategory.System, eventType, EventActor.From(actor),
            new EventSubject(SubjectTypes.EmailTemplate, type, localizer[$"EmailType_{type}"]),
            new Dictionary<string, string> { [EventDetailKeys.Language] = culture }));

    private static T InCulture<T>(string culture, Func<T> action)
    {
        var (current, currentUi) = (CultureInfo.CurrentCulture, CultureInfo.CurrentUICulture);
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(culture);
            return action();
        }
        finally
        {
            (CultureInfo.CurrentCulture, CultureInfo.CurrentUICulture) = (current, currentUi);
        }
    }
}
