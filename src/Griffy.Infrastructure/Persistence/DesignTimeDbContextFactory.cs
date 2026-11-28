using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Griffy.Infrastructure.Persistence;

/// <summary>Used only by dotnet-ef to create migrations. It never connects, so no credentials are needed.</summary>
internal sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<GriffyDbContext>
{
    public GriffyDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<GriffyDbContext>()
            .UseNpgsql("Host=localhost;Database=griffy_design_time", PersistenceSetup.ConfigureNpgsql)
            .Options;
        return new GriffyDbContext(options);
    }
}
