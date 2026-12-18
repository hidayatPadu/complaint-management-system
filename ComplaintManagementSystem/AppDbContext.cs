using Microsoft.EntityFrameworkCore;

namespace ComplaintManagementSystem;

public sealed class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options)
        : base(options)
    {
    }
}

