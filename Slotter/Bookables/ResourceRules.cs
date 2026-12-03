namespace Slotter.Bookables;

/// <summary>A validation problem. <see cref="Field"/> is one of <see cref="ResourceFields"/>; UI text from resx <c>Res_Err_{Code}</c>.</summary>
public sealed record ResourceIssue(string Code, string Field, params object[] Args);

public static class ResourceIssueCodes
{
    public const string NameRequired = "NameRequired";
    public const string NameTooLong = "NameTooLong";
    public const string NameDuplicate = "NameDuplicate";
    public const string DescriptionTooLong = "DescriptionTooLong";
    public const string PriceInvalid = "PriceInvalid";
    public const string InstancesOutOfRange = "InstancesOutOfRange";
    public const string SlotLengthInvalid = "SlotLengthInvalid";
    public const string MinDurationInvalid = "MinDurationInvalid";
    public const string ScheduleRequired = "ScheduleRequired";
    public const string AccessRoleRequired = "AccessRoleRequired";
    public const string RoleScheduleIncomplete = "RoleScheduleIncomplete";
    public const string RoleScheduleDuplicate = "RoleScheduleDuplicate";
    public const string MaterialNameRequired = "MaterialNameRequired";
    public const string MaterialNameTooLong = "MaterialNameTooLong";
    public const string MaterialNameDuplicate = "MaterialNameDuplicate";
    public const string MaterialPriceInvalid = "MaterialPriceInvalid";
    public const string MaterialMissing = "MaterialMissing";
    public const string UnknownRole = "UnknownRole";
    public const string UnknownSchedule = "UnknownSchedule";
    public const string ResourceNotFound = "ResourceNotFound";
}

public static class ResourceFields
{
    public const string Name = "Name";
    public const string Description = "Description";
    public const string Price = "Price";
    public const string Instances = "Instances";
    public const string SlotMinutes = "SlotMinutes";
    public const string MinDuration = "MinDuration";
    public const string Schedule = "Schedule";
    public const string Access = "Access";
    public const string SelfBooking = "SelfBooking";
    public const string Materials = "Materials";
    public const string General = "";

    public const string RoleSchedulePrefix = "RoleSchedule[";
    public const string MaterialPrefix = "Material[";

    public static string RoleSchedule(int index) => $"{RoleSchedulePrefix}{index}]";

    public static string Material(int index) => $"{MaterialPrefix}{index}]";
}

/// <summary>Validation of resource input. No database access.</summary>
public static class ResourceRules
{
    public const decimal MaxPrice = 9_999_999.99m;

    public static bool IsValidPrice(decimal price) => price >= 0 && price <= MaxPrice && decimal.Round(price, 2) == price;

    public static bool IsValidSlotLength(int minutes) =>
        minutes is >= Resource.MinSlotMinutes and <= Resource.MaxSlotMinutes && 1440 % minutes == 0;

    /// <summary>
    /// Normalizes <paramref name="r"/> in place (trims names, sets normalized names, removes duplicate roles and roles
    /// hidden by "bookable by all" or "self-booking everyone"), then validates it. Name uniqueness is checked by the service.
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

        if (!IsValidPrice(r.PricePerHour))
        {
            issues.Add(new(ResourceIssueCodes.PriceInvalid, ResourceFields.Price));
        }

        if (r.Instances is < 1 or > Resource.MaxInstances)
        {
            issues.Add(new(ResourceIssueCodes.InstancesOutOfRange, ResourceFields.Instances, 1, Resource.MaxInstances));
        }

        var slotValid = IsValidSlotLength(r.SlotMinutes);
        if (!slotValid)
        {
            issues.Add(new(ResourceIssueCodes.SlotLengthInvalid, ResourceFields.SlotMinutes, Resource.MinSlotMinutes, Resource.MaxSlotMinutes));
        }

        if (r.MinDurationMinutes is { } min && (min <= 0 || (slotValid && min % r.SlotMinutes != 0)))
        {
            issues.Add(new(ResourceIssueCodes.MinDurationInvalid, ResourceFields.MinDuration, r.SlotMinutes));
        }

        if (r.DefaultScheduleId <= 0)
        {
            issues.Add(new(ResourceIssueCodes.ScheduleRequired, ResourceFields.Schedule));
        }

        r.Roles = r.Roles
            .Where(x => !string.IsNullOrEmpty(x.RoleId))
            .DistinctBy(x => (x.RoleId, x.Kind))
            .ToList();
        if (!r.BookableByAll && !r.RoleIds(ResourceRoleKind.Access).Any())
        {
            issues.Add(new(ResourceIssueCodes.AccessRoleRequired, ResourceFields.Access));
        }

        if (r.BookableByAll)
        {
            r.Roles.RemoveAll(x => x.Kind == ResourceRoleKind.Access);
        }

        if (r.SelfBookingEveryone)
        {
            r.Roles.RemoveAll(x => x.Kind == ResourceRoleKind.SelfBooking);
        }

        var seenRoles = new HashSet<string>();
        for (var i = 0; i < r.RoleSchedules.Count; i++)
        {
            var rs = r.RoleSchedules[i];
            if (string.IsNullOrEmpty(rs.RoleId) || rs.ScheduleId <= 0)
            {
                issues.Add(new(ResourceIssueCodes.RoleScheduleIncomplete, ResourceFields.RoleSchedule(i)));
            }
            else if (!seenRoles.Add(rs.RoleId))
            {
                issues.Add(new(ResourceIssueCodes.RoleScheduleDuplicate, ResourceFields.RoleSchedule(i)));
            }
        }

        var seenMaterials = new HashSet<string>();
        for (var i = 0; i < r.Materials.Count; i++)
        {
            var m = r.Materials[i];
            m.Name = m.Name.Trim();
            m.NormalizedName = Resource.Normalize(m.Name);
            if (m.Name.Length == 0)
            {
                issues.Add(new(ResourceIssueCodes.MaterialNameRequired, ResourceFields.Material(i)));
            }
            else if (m.Name.Length > ResourceMaterial.NameMaxLength)
            {
                issues.Add(new(ResourceIssueCodes.MaterialNameTooLong, ResourceFields.Material(i), ResourceMaterial.NameMaxLength));
            }
            else if (!seenMaterials.Add(m.NormalizedName))
            {
                issues.Add(new(ResourceIssueCodes.MaterialNameDuplicate, ResourceFields.Material(i), m.Name));
            }

            if (!IsValidPrice(m.PricePerHour))
            {
                issues.Add(new(ResourceIssueCodes.MaterialPriceInvalid, ResourceFields.Material(i)));
            }
        }

        if (r.MaterialRequired && r.Materials.Count == 0)
        {
            issues.Add(new(ResourceIssueCodes.MaterialMissing, ResourceFields.Materials));
        }

        return issues;
    }

    /// <summary>Self-booking roles without booking access: their holders cannot book (self-booking requires access).</summary>
    public static List<string> SelfBookingRolesWithoutAccess(Resource r) =>
        r.BookableByAll || r.SelfBookingEveryone
            ? []
            : r.RoleIds(ResourceRoleKind.SelfBooking).Except(r.RoleIds(ResourceRoleKind.Access)).ToList();
}

public static class PriceCalculator
{
    /// <summary>Price per hour of a booking with an optional material of the resource.</summary>
    public static decimal PerHour(Resource resource, ResourceMaterial? material) => material switch
    {
        null => resource.PricePerHour,
        { PriceMode: MaterialPriceMode.Replaces } => material.PricePerHour,
        _ => resource.PricePerHour + material.PricePerHour,
    };
}
