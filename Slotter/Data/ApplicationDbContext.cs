using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Slotter.Bookables;
using Slotter.EventLog;
using Slotter.OpeningHours;
using Slotter.Users;

namespace Slotter.Data;

public class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
    : IdentityDbContext<ApplicationUser>(options)
{
    public DbSet<OpeningHoursSchedule> OpeningHoursSchedules => Set<OpeningHoursSchedule>();

    public DbSet<EventLogEntry> EventLogEntries => Set<EventLogEntry>();

    public DbSet<Resource> Resources => Set<Resource>();

    public DbSet<ResourceRole> ResourceRoles => Set<ResourceRole>();

    public DbSet<ResourceRoleSchedule> ResourceRoleSchedules => Set<ResourceRoleSchedule>();

    public DbSet<UserAttributeValue> UserAttributeValues => Set<UserAttributeValue>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<ApplicationUser>()
            .Property(u => u.LoginMethod)
            .HasConversion<string>()
            .HasMaxLength(16);

        ConfigureOpeningHours(builder);
        ConfigureEventLog(builder);
        ConfigureResources(builder);
        ConfigureUserAttributes(builder);
    }

    private static void ConfigureResources(ModelBuilder builder)
    {
        builder.Entity<Resource>(e =>
        {
            e.ToTable("Resources");
            e.Property(r => r.Name).HasMaxLength(Resource.NameMaxLength).IsRequired();
            e.Property(r => r.NormalizedName).HasMaxLength(Resource.NameMaxLength).IsRequired();
            e.HasIndex(r => r.NormalizedName).IsUnique();
            e.Property(r => r.Description).HasMaxLength(Resource.DescriptionMaxLength);
            e.Property(r => r.PricePerHour).HasPrecision(9, 2);
            e.Property(r => r.EndRule).HasConversion<string>().HasMaxLength(32);
            e.HasOne(r => r.DefaultSchedule)
                .WithMany()
                .HasForeignKey(r => r.DefaultScheduleId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasMany(r => r.Materials).WithOne().HasForeignKey(m => m.ResourceId).OnDelete(DeleteBehavior.Cascade);
            e.HasMany(r => r.Roles).WithOne().HasForeignKey(x => x.ResourceId).OnDelete(DeleteBehavior.Cascade);
            e.HasMany(r => r.RoleSchedules).WithOne().HasForeignKey(x => x.ResourceId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<ResourceMaterial>(e =>
        {
            e.ToTable("ResourceMaterials");
            e.Property(m => m.Name).HasMaxLength(ResourceMaterial.NameMaxLength).IsRequired();
            e.Property(m => m.NormalizedName).HasMaxLength(ResourceMaterial.NameMaxLength).IsRequired();
            e.Property(m => m.PricePerHour).HasPrecision(9, 2);
            e.Property(m => m.PriceMode).HasConversion<string>().HasMaxLength(16);
            e.HasIndex(m => new { m.ResourceId, m.NormalizedName }).IsUnique();
        });

        builder.Entity<ResourceRole>(e =>
        {
            e.ToTable("ResourceRoles");
            e.Property(x => x.Kind).HasConversion<string>().HasMaxLength(16);
            e.HasKey(x => new { x.ResourceId, x.RoleId, x.Kind });
            e.HasOne<IdentityRole>().WithMany().HasForeignKey(x => x.RoleId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => x.RoleId);
        });

        builder.Entity<ResourceRoleSchedule>(e =>
        {
            e.ToTable("ResourceRoleSchedules");
            e.HasKey(x => new { x.ResourceId, x.RoleId });
            e.HasOne<IdentityRole>().WithMany().HasForeignKey(x => x.RoleId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<OpeningHoursSchedule>().WithMany().HasForeignKey(x => x.ScheduleId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => x.RoleId);
        });
    }

    private static void ConfigureUserAttributes(ModelBuilder builder)
    {
        builder.Entity<UserAttributeValue>(e =>
        {
            e.ToTable("UserAttributeValues");
            e.HasKey(x => new { x.UserId, x.Key });
            e.Property(x => x.Key).HasMaxLength(UserAttributeRules.MaxKeyLength);
            e.Property(x => x.Value).HasMaxLength(UserAttributeDefinition.MaxMaxLength).IsRequired();
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        });
    }

    private static void ConfigureEventLog(ModelBuilder builder)
    {
        builder.Entity<EventLogEntry>(e =>
        {
            e.ToTable("EventLogEntries");
            e.Property(x => x.Level).HasConversion<string>().HasMaxLength(16);
            e.Property(x => x.Category).HasConversion<string>().HasMaxLength(32);
            e.Property(x => x.Type).HasMaxLength(EventLogEntry.TypeMaxLength).IsRequired();
            e.Property(x => x.ActorUserId).HasMaxLength(EventLogEntry.IdMaxLength);
            e.Property(x => x.ActorName).HasMaxLength(EventLogEntry.NameMaxLength);
            e.Property(x => x.SubjectType).HasMaxLength(EventLogEntry.TypeMaxLength);
            e.Property(x => x.SubjectId).HasMaxLength(EventLogEntry.IdMaxLength);
            e.Property(x => x.SubjectName).HasMaxLength(EventLogEntry.NameMaxLength);
            e.Property(x => x.RequestId).HasMaxLength(EventLogEntry.RequestIdMaxLength);
            e.Property(x => x.Details)
                .HasConversion(
                    d => JsonSerializer.Serialize(d, JsonSerializerOptions.Default),
                    json => JsonSerializer.Deserialize<Dictionary<string, string>>(json, JsonSerializerOptions.Default) ?? new Dictionary<string, string>(),
                    new ValueComparer<Dictionary<string, string>>(
                        (a, b) => a!.Count == b!.Count && !a.Except(b).Any(),
                        d => d.Aggregate(0, (h, kv) => HashCode.Combine(h, kv.Key, kv.Value)),
                        d => new Dictionary<string, string>(d)))
                .IsRequired();
            e.HasIndex(x => x.OccurredAt);
            e.HasIndex(x => new { x.ActorUserId, x.OccurredAt });
            e.HasIndex(x => new { x.SubjectType, x.SubjectId, x.OccurredAt });
            e.HasIndex(x => new { x.Category, x.OccurredAt });
        });
    }

    private static void ConfigureOpeningHours(ModelBuilder builder)
    {
        builder.Entity<OpeningHoursSchedule>(e =>
        {
            e.ToTable("OpeningHoursSchedules");
            e.Property(s => s.Name).HasMaxLength(OpeningHoursSchedule.NameMaxLength).IsRequired();
            e.Property(s => s.NormalizedName).HasMaxLength(OpeningHoursSchedule.NameMaxLength).IsRequired();
            e.HasIndex(s => s.NormalizedName).IsUnique();
            e.HasOne(s => s.ParentSchedule)
                .WithMany()
                .HasForeignKey(s => s.ParentScheduleId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasMany(s => s.WeeklyWindows)
                .WithOne()
                .HasForeignKey(w => w.ScheduleId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasMany(s => s.Exceptions)
                .WithOne()
                .HasForeignKey(x => x.ScheduleId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<WeeklyTimeWindow>(e =>
        {
            e.ToTable("OpeningHoursWeeklyWindows");
            e.Ignore(w => w.Window);
        });

        builder.Entity<OpeningHoursException>(e =>
        {
            e.ToTable("OpeningHoursExceptions");
            e.Property(x => x.Reason).HasMaxLength(OpeningHoursException.ReasonMaxLength).IsRequired();
            e.HasMany(x => x.Windows)
                .WithOne()
                .HasForeignKey(w => w.ExceptionId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<ExceptionTimeWindow>(e =>
        {
            e.ToTable("OpeningHoursExceptionWindows");
            e.Ignore(w => w.Window);
        });
    }
}