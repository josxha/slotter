using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Slotter.Data;

public class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
    : IdentityDbContext<ApplicationUser>(options)
{
    public DbSet<Permission> Permissions => Set<Permission>();

    public DbSet<RolePermission> RolePermissions => Set<RolePermission>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<ApplicationUser>()
            .Property(u => u.LoginMethod)
            .HasConversion<string>()
            .HasMaxLength(16);

        builder.Entity<Permission>(permission =>
        {
            permission.ToTable("Permissions");
            permission.Property(p => p.Name).HasMaxLength(128);
            permission.HasIndex(p => p.Name).IsUnique();
        });

        builder.Entity<RolePermission>(rolePermission =>
        {
            rolePermission.ToTable("RolePermissions");
            rolePermission.HasKey(rp => new { rp.RoleId, rp.PermissionId });
            rolePermission.HasOne<IdentityRole>().WithMany().HasForeignKey(rp => rp.RoleId).OnDelete(DeleteBehavior.Cascade);
            rolePermission.HasOne<Permission>().WithMany().HasForeignKey(rp => rp.PermissionId).OnDelete(DeleteBehavior.Cascade);
        });
    }
}
