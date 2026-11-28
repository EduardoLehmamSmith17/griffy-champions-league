using Microsoft.EntityFrameworkCore;

namespace Griffy.Infrastructure.Persistence;

public sealed class GriffyDbContext(DbContextOptions<GriffyDbContext> options) : DbContext(options)
{
    public const string Schema = "griffy";

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(GriffyDbContext).Assembly);
    }
}
