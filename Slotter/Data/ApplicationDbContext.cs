using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Slotter.OpeningHours;

namespace Slotter.Data;

public class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
    : IdentityDbContext<ApplicationUser, ApplicationRole, string>(options)
{
    public DbSet<Schedule> Schedules => Set<Schedule>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<ApplicationUser>()
            .Property(u => u.LoginMethod)
            .HasConversion<string>()
            .HasMaxLength(16);

        builder.Entity<ApplicationRole>(role =>
        {
            role.Property(r => r.Description).HasMaxLength(256);
            role.HasData(new ApplicationRole
            {
                Id = ApplicationRole.AdministratorId,
                Name = ApplicationRole.AdministratorName,
                NormalizedName = ApplicationRole.AdministratorName.ToUpperInvariant(),
                ConcurrencyStamp = "administrator",
                IsSystem = true
            });
        });

        builder.Entity<Schedule>(schedule =>
        {
            schedule.HasIndex(s => s.NormalizedName).IsUnique();
            schedule.HasOne(s => s.Parent).WithMany().HasForeignKey(s => s.ParentId).OnDelete(DeleteBehavior.Restrict);
            schedule.OwnsMany(s => s.WeeklyWindows, w => ConfigureWindowTable(w, "ScheduleWeeklyWindows"));
            schedule.HasMany(s => s.SeasonalPeriods).WithOne().HasForeignKey(p => p.ScheduleId).OnDelete(DeleteBehavior.Cascade);
            schedule.HasMany(s => s.Overrides).WithOne().HasForeignKey(o => o.ScheduleId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<SeasonalPeriod>(period =>
        {
            period.ToTable("SeasonalPeriods");
            period.OwnsMany(p => p.WeeklyWindows, w => ConfigureWindowTable(w, "SeasonalPeriodWindows"));
        });

        builder.Entity<DateOverride>(o =>
        {
            o.ToTable("DateOverrides");
            o.OwnsMany(x => x.Windows, w => ConfigureWindowTable(w, "DateOverrideWindows"));
        });
    }

    // Single-column key: SQLite cannot generate values for the default composite key of owned collections.
    private static void ConfigureWindowTable<TOwner, TWindow>(OwnedNavigationBuilder<TOwner, TWindow> window, string table)
        where TOwner : class
        where TWindow : class
    {
        window.ToTable(table);
        window.Property<int>("Id");
        window.HasKey("Id");
        window.Ignore("Range");
    }
}
