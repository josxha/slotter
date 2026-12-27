namespace Slotter.Bookables;

/// <summary>
/// A validation problem. <see cref="Field"/> is one of <see cref="ResourceFields"/>; UI text from resx <c>Res_Err_{Code}</c>.
/// <see cref="TimeSpan"/> arguments are durations, shown with a unit.
/// </summary>
public sealed record ResourceIssue(string Code, string Field, params object[] Args);

/// <summary>A period as argument of a <see cref="ResourceIssue"/>; shown like the period of a block.</summary>
public sealed record PeriodArg(DateTime Start, DateTime? End);

public static class ResourceIssueCodes
{
    public const string NameRequired = "NameRequired";
    public const string NameTooLong = "NameTooLong";
    public const string NameDuplicate = "NameDuplicate";
    public const string DescriptionTooLong = "DescriptionTooLong";
    public const string PriceInvalid = "PriceInvalid";
    public const string InstancesOutOfRange = "InstancesOutOfRange";
    public const string InstanceNameRequired = "InstanceNameRequired";
    public const string InstanceNameTooLong = "InstanceNameTooLong";
    public const string InstanceNameDuplicate = "InstanceNameDuplicate";
    public const string InstanceBlocked = "InstanceBlocked";
    public const string SlotLengthInvalid = "SlotLengthInvalid";
    public const string MinDurationInvalid = "MinDurationInvalid";
    public const string CancellationDeadlineInvalid = "CancellationDeadlineInvalid";
    public const string BufferInvalid = "BufferInvalid";
    public const string ScheduleRequired = "ScheduleRequired";
    public const string AccessRoleRequired = "AccessRoleRequired";
    public const string RoleScheduleIncomplete = "RoleScheduleIncomplete";
    public const string RoleScheduleDuplicate = "RoleScheduleDuplicate";
    public const string OptionIncomplete = "OptionIncomplete";
    public const string OptionDuplicate = "OptionDuplicate";
    public const string ReplacingOptionsConflict = "ReplacingOptionsConflict";
    public const string UnknownOption = "UnknownOption";
    public const string UnknownGroup = "UnknownGroup";
    public const string GroupRequired = "GroupRequired";
    public const string GroupBreaksResources = "GroupBreaksResources";
    public const string GroupNotFound = "GroupNotFound";
    public const string GroupInUse = "GroupInUse";
    public const string OptionNotFound = "OptionNotFound";
    public const string OptionInUse = "OptionInUse";
    public const string ValuesMissing = "ValuesMissing";
    public const string ValueNameRequired = "ValueNameRequired";
    public const string ValueNameTooLong = "ValueNameTooLong";
    public const string ValueNameDuplicate = "ValueNameDuplicate";
    public const string ValuePriceInvalid = "ValuePriceInvalid";
    public const string ValueRoleRequired = "ValueRoleRequired";
    public const string ValueMinDurationInvalid = "ValueMinDurationInvalid";
    public const string BookingRuleOptionsConflict = "BookingRuleOptionsConflict";
    public const string ValueSlotNotMultiple = "ValueSlotNotMultiple";
    public const string OptionSlotNotMultiple = "OptionSlotNotMultiple";
    public const string OptionBookingRulesConflict = "OptionBookingRulesConflict";
    public const string UnknownRole = "UnknownRole";
    public const string UnknownSchedule = "UnknownSchedule";
    public const string ResourceNotFound = "ResourceNotFound";
    public const string FieldsTooMany = "FieldsTooMany";
    public const string OptionShownNameDuplicate = "OptionShownNameDuplicate";
    public const string OptionShownNameConflict = "OptionShownNameConflict";
    public const string FieldNameRequired = "FieldNameRequired";
    public const string FieldNameTooLong = "FieldNameTooLong";
    public const string FieldNameDuplicate = "FieldNameDuplicate";
    public const string FieldLabelRequired = "FieldLabelRequired";
    public const string FieldLabelTooLong = "FieldLabelTooLong";
    public const string FieldTypeInvalid = "FieldTypeInvalid";
    public const string FieldMaxLengthOutOfRange = "FieldMaxLengthOutOfRange";
    public const string FieldChoicesInvalid = "FieldChoicesInvalid";
    public const string FieldUrlInvalid = "FieldUrlInvalid";
    public const string FieldAssignedTwice = "FieldAssignedTwice";
    public const string FieldNotFound = "FieldNotFound";
    public const string FieldNotChosen = "FieldNotChosen";
    public const string FieldInUse = "FieldInUse";
}

public static class ResourceFields
{
    public const string Name = "Name";
    public const string DisplayName = "DisplayName";
    public const string Description = "Description";
    public const string Price = "Price";
    public const string Instances = "Instances";
    public const string SlotMinutes = "SlotMinutes";
    public const string MinDuration = "MinDuration";
    public const string CancellationDeadline = "CancellationDeadline";
    public const string BufferBefore = "BufferBefore";
    public const string BufferAfter = "BufferAfter";
    public const string Schedule = "Schedule";
    public const string Access = "Access";
    public const string Group = "Group";
    public const string Options = "Options";
    public const string General = "";

    public const string RoleSchedulePrefix = "RoleSchedule[";
    public const string InstancePrefix = "Instance[";

    public static string Instance(int index) => $"{InstancePrefix}{index}]";

    public const string OptionPrefix = "Option[";
    public const string NewOptionPrefix = "NewOption[";
    public const string Values = "Values";
    public const string ValuePrefix = "Value[";

    public static string Value(int index) => $"{ValuePrefix}{index}]";

    public static string ValueSlot(int index) => $"{Value(index)}.{SlotMinutes}";

    public static string ValueMinDuration(int index) => $"{Value(index)}.{MinDuration}";

    public static string RoleSchedule(int index) => $"{RoleSchedulePrefix}{index}]";

    public static string Option(int index) => $"{OptionPrefix}{index}]";

    public static string NewOption(int index) => $"{NewOptionPrefix}{index}]";

    public const string BookingFields = "BookingFields";
    public const string BookingFieldPrefix = "BookingField[";

    public static string BookingField(int index) => $"{BookingFieldPrefix}{index}]";

    /// <summary>Name of the booking field in row <paramref name="index"/>.</summary>
    public static string BookingFieldName(int index) => $"{BookingField(index)}.{Name}";

    /// <summary>Field of a translation, e.g. <c>Name:de</c> or <c>Value[2]:de</c>.</summary>
    public static string Translated(string field, string culture) => Localization.TranslationRules.Key(field, culture);

    /// <summary>Translation problems as resource issues at the translated field.</summary>
    public static IEnumerable<ResourceIssue> Issues(IEnumerable<Localization.TranslationProblem> problems, int nameMaxLength, int descriptionMaxLength) =>
        problems.Select(p => p.Field == Localization.TranslationRules.NameField
            ? new ResourceIssue(ResourceIssueCodes.NameTooLong, Translated(Name, p.Culture), nameMaxLength)
            : new ResourceIssue(ResourceIssueCodes.DescriptionTooLong, Translated(Description, p.Culture), descriptionMaxLength));

    /// <summary>Normalizes the translations of <paramref name="item"/> in place and returns their issues.</summary>
    public static List<ResourceIssue> NormalizeTranslations(Dictionary<string, Localization.ContentTranslation> translations,
        Action<Dictionary<string, Localization.ContentTranslation>> set, string contentLanguage, int nameMaxLength, int descriptionMaxLength)
    {
        var (clean, problems) = Localization.TranslationRules.Normalize(translations, contentLanguage, nameMaxLength, descriptionMaxLength);
        set(clean);
        return Issues(problems, nameMaxLength, descriptionMaxLength).ToList();
    }

    /// <summary>Issue for the first language in which <paramref name="item"/>'s shown name is taken by one of <paramref name="others"/>, or null.</summary>
    public static ResourceIssue? DuplicateTranslation(Localization.ITranslatable item, IEnumerable<Localization.ITranslatable> others,
        string contentLanguage, string field = Name) =>
        Localization.TranslationRules.DuplicateNameCultures(item, others, contentLanguage) is [var culture, ..]
            ? new ResourceIssue(ResourceIssueCodes.NameDuplicate, Translated(field, culture), Localization.Localized.Name(item, culture))
            : null;

    /// <summary>Issues of booking field definitions as resource issues: list issues at <see cref="BookingFields"/>, row issues at the row.</summary>
    public static IEnumerable<ResourceIssue> Issues(IEnumerable<Bookings.BookingFieldIssue> issues) =>
        issues.Select(i => i switch
        {
            { Index: < 0 } => new ResourceIssue(i.Code, BookingFields, Bookings.BookingField.MaxCount),
            { Code: ResourceIssueCodes.FieldNameRequired or ResourceIssueCodes.FieldNameTooLong or ResourceIssueCodes.FieldNameDuplicate } =>
                new ResourceIssue(i.Code, BookingFieldName(i.Index), (object?)i.Name ?? Bookings.BookingField.NameMaxLength),
            _ => new ResourceIssue(i.Code, BookingField(i.Index), Bookings.BookingField.LabelMaxLength, Bookings.BookingField.MaxTextLength,
                Bookings.BookingField.MaxChoices, Bookings.BookingField.MaxChecklistItems),
        });
}

/// <summary>Validation of resource input. No database access.</summary>
public static class ResourceRules
{
    public const decimal MaxPrice = 9_999_999.99m;

    public static bool IsValidPrice(decimal price) => price >= 0 && price <= MaxPrice && decimal.Round(price, 2) == price;

    /// <summary>Price of an option value: adding values may be negative (a discount), replacing values follow <see cref="IsValidPrice"/>.</summary>
    public static bool IsValidValuePrice(decimal price, PriceMode mode) =>
        mode == PriceMode.Adds ? IsValidPrice(Math.Abs(price)) : IsValidPrice(price);

    /// <summary>
    /// Instance names: none for one instance; otherwise one per instance, trimmed, required, at most
    /// <see cref="ResourceInstance.NameMaxLength"/> characters, unique case-insensitively. Missing names are added with the next free
    /// number, extra ones removed from the end; positions follow the list order.
    /// </summary>
    public static void NormalizeAndValidateInstances(Resource r, List<ResourceIssue> issues)
    {
        if (r.Instances == 1)
        {
            r.NamedInstances.Clear();
            return;
        }

        if (r.NamedInstances.Count > r.Instances)
        {
            r.NamedInstances.RemoveRange(r.Instances, r.NamedInstances.Count - r.Instances);
        }

        while (r.NamedInstances.Count < r.Instances)
        {
            r.NamedInstances.Add(new ResourceInstance { Name = ResourceInstance.NextFreeName(r.NamedInstances.Select(i => i.Name)) });
        }

        var seen = new HashSet<string>();
        for (var i = 0; i < r.NamedInstances.Count; i++)
        {
            var instance = r.NamedInstances[i];
            instance.Name = instance.Name.Trim();
            instance.NormalizedName = Resource.Normalize(instance.Name);
            instance.Position = i;
            if (instance.Name.Length == 0)
            {
                issues.Add(new(ResourceIssueCodes.InstanceNameRequired, ResourceFields.Instance(i)));
            }
            else if (instance.Name.Length > ResourceInstance.NameMaxLength)
            {
                issues.Add(new(ResourceIssueCodes.InstanceNameTooLong, ResourceFields.Instance(i), ResourceInstance.NameMaxLength));
            }
            else if (!seen.Add(instance.NormalizedName))
            {
                issues.Add(new(ResourceIssueCodes.InstanceNameDuplicate, ResourceFields.Instance(i), instance.Name));
            }
        }
    }

    public static bool IsValidSlotLength(int minutes) =>
        minutes is >= Resource.MinSlotMinutes and <= Resource.MaxSlotMinutes && 1440 % minutes == 0;

    /// <summary>
    /// Normalizes <paramref name="r"/> in place (trims names, sets normalized names, removes duplicate roles, clears own values that are
    /// not overridden), then validates it with the values that apply. <see cref="Resource.Group"/> must be the group to save it in.
    /// Name uniqueness is checked by the service.
    /// </summary>
    public static List<ResourceIssue> NormalizeAndValidate(Resource r)
    {
        var issues = new List<ResourceIssue>();
        r.Name = r.Name.Trim();
        r.NormalizedName = Resource.Normalize(r.Name);
        r.Description = string.IsNullOrWhiteSpace(r.Description) ? null : r.Description.Trim();

        if (r.Name.Length == 0)
        {
            issues.Add(new(ResourceIssueCodes.NameRequired, ResourceFields.Name));
        }
        else if (r.Name.Length > Resource.NameMaxLength)
        {
            issues.Add(new(ResourceIssueCodes.NameTooLong, ResourceFields.Name, Resource.NameMaxLength));
        }

        if (r.Description is { Length: > Resource.DescriptionMaxLength })
        {
            issues.Add(new(ResourceIssueCodes.DescriptionTooLong, ResourceFields.Description, Resource.DescriptionMaxLength));
        }

        if (r.Instances is < 1 or > Resource.MaxInstances)
        {
            issues.Add(new(ResourceIssueCodes.InstancesOutOfRange, ResourceFields.Instances, 1, Resource.MaxInstances));
        }
        else
        {
            NormalizeAndValidateInstances(r, issues);
        }

        if (r.GroupId is null)
        {
            issues.Add(new(ResourceIssueCodes.GroupRequired, ResourceFields.Group));
        }

        r.OwnAccessRoles = r.IsOwn(ResourceOverrides.Access) && r.BookableByAll
            ? []
            : r.OwnAccessRoles.Where(x => !string.IsNullOrEmpty(x.RoleId)).DistinctBy(x => x.RoleId).ToList();
        r.ClearInherited();
        ValidateSettings(r.Applied(), r.DefaultScheduleId, r.AccessRoleIds.ToList(),
            r.RoleSchedules.Select(x => (x.RoleId, x.ScheduleId)).ToList(), issues);
        issues.AddRange(ResourceFields.Issues(Bookings.BookingFieldRules.NormalizeAndValidate(r.FieldAssignments)));

        var seenOptions = new HashSet<int>();
        for (var i = 0; i < r.Options.Count; i++)
        {
            var o = r.Options[i];
            if (o.OptionId <= 0)
            {
                issues.Add(new(ResourceIssueCodes.OptionIncomplete, ResourceFields.Option(i)));
            }
            else if (!seenOptions.Add(o.OptionId))
            {
                issues.Add(new(ResourceIssueCodes.OptionDuplicate, ResourceFields.Option(i)));
            }
        }

        ValidateNewOptions(r, issues);
        return issues;
    }

    /// <summary>
    /// Validates booking settings, the default schedule, access roles and role schedules: of a group, or the values that apply to a
    /// resource. Values a resource takes from a valid group are valid alone, so issues come from its overrides or how they combine.
    /// </summary>
    public static void ValidateSettings(BookingSettings s, int defaultScheduleId, IReadOnlyCollection<string> accessRoleIds,
        IReadOnlyList<(string RoleId, int ScheduleId)> roleSchedules, List<ResourceIssue> issues)
    {
        if (!IsValidPrice(s.Price))
        {
            issues.Add(new(ResourceIssueCodes.PriceInvalid, ResourceFields.Price));
        }

        var slotValid = IsValidSlotLength(s.SlotMinutes);
        if (!slotValid)
        {
            issues.Add(new(ResourceIssueCodes.SlotLengthInvalid, ResourceFields.SlotMinutes,
                TimeSpan.FromMinutes(Resource.MinSlotMinutes), TimeSpan.FromMinutes(Resource.MaxSlotMinutes)));
        }

        if (s.MinDurationMinutes is { } min && (min <= 0 || (slotValid && min % s.SlotMinutes != 0)))
        {
            issues.Add(new(ResourceIssueCodes.MinDurationInvalid, ResourceFields.MinDuration, TimeSpan.FromMinutes(s.SlotMinutes)));
        }

        foreach (var (minutes, field) in new[] { (s.BufferBeforeMinutes, ResourceFields.BufferBefore), (s.BufferAfterMinutes, ResourceFields.BufferAfter) })
        {
            if (minutes is < 0 or > Resource.MaxBufferMinutes || (slotValid && minutes % s.SlotMinutes != 0))
            {
                issues.Add(new(ResourceIssueCodes.BufferInvalid, field, TimeSpan.FromMinutes(Resource.MaxBufferMinutes), TimeSpan.FromMinutes(s.SlotMinutes)));
            }
        }

        if (s.CancellationDeadlineMinutes is < 0 or > Resource.MaxCancellationDeadlineMinutes)
        {
            issues.Add(new(ResourceIssueCodes.CancellationDeadlineInvalid, ResourceFields.CancellationDeadline,
                TimeSpan.FromMinutes(Resource.MaxCancellationDeadlineMinutes)));
        }

        if (defaultScheduleId <= 0)
        {
            issues.Add(new(ResourceIssueCodes.ScheduleRequired, ResourceFields.Schedule));
        }

        if (!s.BookableByAll && accessRoleIds.Count == 0)
        {
            issues.Add(new(ResourceIssueCodes.AccessRoleRequired, ResourceFields.Access));
        }

        var seenRoles = new HashSet<string>();
        for (var i = 0; i < roleSchedules.Count; i++)
        {
            var (roleId, scheduleId) = roleSchedules[i];
            if (string.IsNullOrEmpty(roleId) || scheduleId <= 0)
            {
                issues.Add(new(ResourceIssueCodes.RoleScheduleIncomplete, ResourceFields.RoleSchedule(i)));
            }
            else if (!seenRoles.Add(roleId))
            {
                issues.Add(new(ResourceIssueCodes.RoleScheduleDuplicate, ResourceFields.RoleSchedule(i)));
            }
        }
    }

    /// <summary>
    /// Trims the names of new options and their values and checks them with <see cref="ResourceOptionRules"/>; issues go to the row
    /// (<see cref="ResourceFields.NewOption"/>). Uniqueness against stored options is checked by the service.
    /// </summary>
    private static void ValidateNewOptions(Resource r, List<ResourceIssue> issues)
    {
        var seen = new HashSet<string>();
        for (var i = 0; i < r.NewOptions.Count; i++)
        {
            var input = r.NewOptions[i];
            var option = input.ToOption();
            var optionIssues = ResourceOptionRules.NormalizeAndValidate(option);
            input.Name = option.Name;
            input.Values = option.Values.Select(v => v.Name).ToList();
            issues.AddRange(optionIssues.Select(issue => issue with { Field = ResourceFields.NewOption(i) }));
            if (option.Name.Length > 0 && !seen.Add(option.NormalizedName))
            {
                issues.Add(new(ResourceIssueCodes.NameDuplicate, ResourceFields.NewOption(i), option.Name));
            }
        }
    }

    /// <summary>Names of options with booking rules, if more than one; otherwise empty. Only one may set the booking rules.</summary>
    public static List<string> BookingRuleOptionsConflict(IEnumerable<ResourceOption> assigned)
    {
        var withRules = assigned.Where(o => o.HasBookingRules).Select(o => o.Name).ToList();
        return withRules.Count > 1 ? withRules : [];
    }

    /// <summary>
    /// Values of <paramref name="option"/> whose slot length (or, without one, minimum duration) is not a multiple of
    /// <paramref name="resourceSlotMinutes"/>: their bookings would leave the resource grid.
    /// </summary>
    public static List<string> ValuesOffGrid(ResourceOption option, int resourceSlotMinutes) =>
        resourceSlotMinutes <= 0
            ? []
            : option.Values
                .Where(v => (v.SlotMinutes ?? v.MinDurationMinutes) is { } m && m % resourceSlotMinutes != 0)
                .Select(v => v.Name)
                .ToList();

    /// <summary>
    /// The name shown for two of <paramref name="options"/> in the same supported language (case-insensitive, trimmed), with that language,
    /// or null. Users could not tell such options apart when booking.
    /// </summary>
    public static ShownNameClash? ShownNameConflict(IReadOnlyCollection<ResourceOption> options)
    {
        foreach (var culture in Localization.LocalizationExtensions.SupportedCultures)
        {
            var duplicate = options.GroupBy(o => Resource.Normalize(Localization.Localized.Name(o, culture))).FirstOrDefault(g => g.Count() > 1);
            if (duplicate is not null)
            {
                return new ShownNameClash(Localization.Localized.Name(duplicate.First(), culture), culture);
            }
        }

        return null;
    }

    /// <summary>Names of options with a replacing value, if more than one; otherwise empty. Only one may replace the resource price.</summary>
    public static List<string> ReplacingOptionsConflict(IEnumerable<ResourceOption> assigned)
    {
        var replacing = assigned.Where(o => o.HasReplacingValue).Select(o => o.Name).ToList();
        return replacing.Count > 1 ? replacing : [];
    }
}

/// <summary>Prices of a booking per hour and per day (24 hours).</summary>
public readonly record struct PriceRates(decimal PerHour, decimal PerDay)
{
    /// <summary>Price per hour counting a price per day as a 24th of it, e.g. to sort prices of both units.</summary>
    public static decimal HourlyEquivalent(decimal price, PriceUnit unit) => unit == PriceUnit.Day ? price / 24m : price;
}

public static class PriceCalculator
{
    /// <summary>
    /// Prices per hour and per day with the selected option values. The base price is the resource price, replaced by a
    /// replacing value's price, in the unit of that price. The base price and all adding values add to the sum of their
    /// unit; each sum is at least 0 (adding values may be discounts). At most one assigned option has replacing values
    /// (see <see cref="ResourceRules"/>).
    /// </summary>
    public static PriceRates Rates(Resource resource, IEnumerable<ResourceOptionValue> values)
    {
        var list = values.ToList();
        var replacing = list.FirstOrDefault(v => v.PriceMode == PriceMode.Replaces);
        var prices = list.Where(v => v.PriceMode == PriceMode.Adds).Select(v => (v.Price, v.PriceUnit))
            .Prepend(replacing is null ? (resource.Price, resource.PriceUnit) : (replacing.Price, replacing.PriceUnit))
            .ToList();
        decimal Sum(PriceUnit unit) => Math.Max(0, prices.Where(p => p.PriceUnit == unit).Sum(p => p.Price));
        return new PriceRates(Sum(PriceUnit.Hour), Sum(PriceUnit.Day));
    }
}

/// <summary>Two options shown as <paramref name="Name"/> in <paramref name="Culture"/> (see <see cref="ResourceRules.ShownNameConflict"/>).</summary>
public sealed record ShownNameClash(string Name, string Culture)
{
    /// <summary>The language in its own name, e.g. "Deutsch", so messages name it in any UI language.</summary>
    public string Language => System.Globalization.CultureInfo.GetCultureInfo(Culture).NativeName;
}
