using ComplaintManagementSystem.Backend.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace ComplaintManagementSystem.Backend.Data;

public sealed class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options)
        : base(options)
    {
    }

    public DbSet<Admin> Admin => Set<Admin>();

    public DbSet<Pelajar> Pelajar => Set<Pelajar>();

    public DbSet<AduanPelajar> AduanPelajar => Set<AduanPelajar>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
    }
}

