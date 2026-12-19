using ComplaintManagementSystem.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace ComplaintManagementSystem.Data;

public sealed class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options)
        : base(options)
    {
    }

    public DbSet<AduanPelajar> AduanPelajar => Set<AduanPelajar>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
    }
}

