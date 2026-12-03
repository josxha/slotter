using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Slotter.OpeningHours;

namespace Slotter.Data;

public class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
    : IdentityDbContext<ApplicationUser>(options)
{
    public DbSet<OpeningHoursSchedule> OpeningHoursSchedules => Set<OpeningHoursSchedule>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<ApplicationUser>()
            .Property(u => u.LoginMethod)
            .HasConversion<string>()
            .HasMaxLength(16);

        ConfigureOpeningHours(builder);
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