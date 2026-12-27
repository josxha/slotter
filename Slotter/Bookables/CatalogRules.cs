namespace Slotter.Bookables;

/// <summary>Validation of resource groups. No database access; name uniqueness is checked by the service.</summary>
public static class ResourceGroupRules
{
    /// <summary>Trims and normalizes <paramref name="g"/> in place (drops empty and duplicate access roles), then validates it with its booking defaults.</summary>
    public static List<ResourceIssue> NormalizeAndValidate(ResourceGroup g)
    {
        var issues = new List<ResourceIssue>();
        g.Name = g.Name.Trim();
        g.NormalizedName = Resource.Normalize(g.Name);
        g.Description = string.IsNullOrWhiteSpace(g.Description) ? null : g.Description.Trim();
        ValidateName(g.Name, ResourceGroup.NameMaxLength, issues);
        if (g.Description is { Length: > ResourceGroup.DescriptionMaxLength })
        {
            issues.Add(new(ResourceIssueCodes.DescriptionTooLong, ResourceFields.Description, ResourceGroup.DescriptionMaxLength));
        }

        g.AccessRoles = g.Defaults.BookableByAll
            ? []
            : g.AccessRoles.Where(x => !string.IsNullOrEmpty(x.RoleId)).DistinctBy(x => x.RoleId).ToList();
        ResourceRules.ValidateSettings(g.Defaults, g.DefaultScheduleId ?? 0, g.AccessRoles.Select(r => r.RoleId).ToList(),
            g.RoleSchedules.Select(x => (x.RoleId, x.ScheduleId)).ToList(), issues);
        issues.AddRange(ResourceFields.Issues(Bookings.BookingFieldRules.NormalizeAndValidate(g.FieldAssignments)));
        return issues;
    }

    internal static void ValidateName(string name, int maxLength, List<ResourceIssue> issues)
    {
        if (name.Length == 0)
        {
            issues.Add(new(ResourceIssueCodes.NameRequired, ResourceFields.Name));
        }
        else if (name.Length > maxLength)
        {
            issues.Add(new(ResourceIssueCodes.NameTooLong, ResourceFields.Name, maxLength));
        }
    }
}

/// <summary>Validation of options and their values. No database access; name uniqueness is checked by the service.</summary>
public static class ResourceOptionRules
{
    /// <summary>
    /// Trims and normalizes <paramref name="o"/> in place (drops empty and duplicate value roles, and roles of values usable by all),
    /// then validates it.
    /// </summary>
    public static List<ResourceIssue> NormalizeAndValidate(ResourceOption o)
    {
        var issues = new List<ResourceIssue>();
        o.Name = o.Name.Trim();
        o.NormalizedName = Resource.Normalize(o.Name);
        o.DisplayName = string.IsNullOrWhiteSpace(o.DisplayName) ? null : o.DisplayName.Trim();
        o.Description = string.IsNullOrWhiteSpace(o.Description) ? null : o.Description.Trim();
        ResourceGroupRules.ValidateName(o.Name, ResourceOption.NameMaxLength, issues);
        if (o.DisplayName is { Length: > ResourceOption.NameMaxLength })
        {
            issues.Add(new(ResourceIssueCodes.NameTooLong, ResourceFields.DisplayName, ResourceOption.NameMaxLength));
        }

        if (o.Description is { Length: > ResourceOption.DescriptionMaxLength })
        {
            issues.Add(new(ResourceIssueCodes.DescriptionTooLong, ResourceFields.Description, ResourceOption.DescriptionMaxLength));
        }

        if (o.Values.Count == 0)
        {
            issues.Add(new(ResourceIssueCodes.ValuesMissing, ResourceFields.Values));
        }

        var seen = new HashSet<string>();
        for (var i = 0; i < o.Values.Count; i++)
        {
            var v = o.Values[i];
            v.Name = v.Name.Trim();
            v.NormalizedName = Resource.Normalize(v.Name);
            if (v.Name.Length == 0)
            {
                issues.Add(new(ResourceIssueCodes.ValueNameRequired, ResourceFields.Value(i)));
            }
            else if (v.Name.Length > ResourceOptionValue.NameMaxLength)
            {
                issues.Add(new(ResourceIssueCodes.ValueNameTooLong, ResourceFields.Value(i), ResourceOptionValue.NameMaxLength));
            }
            else if (!seen.Add(v.NormalizedName))
            {
                issues.Add(new(ResourceIssueCodes.ValueNameDuplicate, ResourceFields.Value(i), v.Name));
            }

            if (!ResourceRules.IsValidValuePrice(v.Price, v.PriceMode))
            {
                issues.Add(new(ResourceIssueCodes.ValuePriceInvalid, ResourceFields.Value(i)));
            }

            ValidateBookingRules(v, i, issues);

            v.Roles = v.UsableByAll
                ? []
                : v.Roles.Where(r => !string.IsNullOrEmpty(r.RoleId)).DistinctBy(r => r.RoleId).ToList();
            if (!v.UsableByAll && v.Roles.Count == 0)
            {
                issues.Add(new(ResourceIssueCodes.ValueRoleRequired, ResourceFields.Value(i)));
            }
        }

        return issues;
    }

    /// <summary>
    /// Normalizes the translations of the option and its values in place; returns length issues and value names that are not unique
    /// within the option in a language. The translated name of an option is its display name.
    /// </summary>
    public static List<ResourceIssue> NormalizeTranslations(ResourceOption o, string contentLanguage)
    {
        var issues = ResourceFields.NormalizeTranslations(o.Translations, t => o.Translations = t, contentLanguage,
                ResourceOption.NameMaxLength, ResourceOption.DescriptionMaxLength)
            .Select(i => i.Field.StartsWith(ResourceFields.Name + ":", StringComparison.Ordinal)
                ? i with { Field = ResourceFields.DisplayName + i.Field[ResourceFields.Name.Length..] }
                : i)
            .ToList();
        for (var i = 0; i < o.Values.Count; i++)
        {
            var v = o.Values[i];
            var (clean, problems) = Localization.TranslationRules.Normalize(v.Translations, contentLanguage, ResourceOptionValue.NameMaxLength, null);
            v.Translations = clean;
            issues.AddRange(problems.Select(p =>
                new ResourceIssue(ResourceIssueCodes.ValueNameTooLong, ResourceFields.Translated(ResourceFields.Value(i), p.Culture), ResourceOptionValue.NameMaxLength)));
            if (v.Name.Length > 0
                && ResourceFields.DuplicateTranslation(v, o.Values.Take(i).Where(x => x.Name.Length > 0), contentLanguage, ResourceFields.Value(i)) is { } duplicate)
            {
                issues.Add(duplicate with { Code = ResourceIssueCodes.ValueNameDuplicate });
            }
        }

        return issues;
    }

    /// <summary>Slot length on the resource rules' range; minimum duration positive and a multiple of the value's slot length.</summary>
    private static void ValidateBookingRules(ResourceOptionValue v, int index, List<ResourceIssue> issues)
    {
        var slotValid = v.SlotMinutes is not { } slot || ResourceRules.IsValidSlotLength(slot);
        if (!slotValid)
        {
            issues.Add(new(ResourceIssueCodes.SlotLengthInvalid, ResourceFields.ValueSlot(index),
                TimeSpan.FromMinutes(Resource.MinSlotMinutes), TimeSpan.FromMinutes(Resource.MaxSlotMinutes)));
        }

        if (v.MinDurationMinutes is { } min && (min <= 0 || (slotValid && v.SlotMinutes is { } step && min % step != 0)))
        {
            issues.Add(v.SlotMinutes is { } s
                ? new(ResourceIssueCodes.MinDurationInvalid, ResourceFields.ValueMinDuration(index), TimeSpan.FromMinutes(s))
                : new(ResourceIssueCodes.ValueMinDurationInvalid, ResourceFields.ValueMinDuration(index)));
        }
    }
}
