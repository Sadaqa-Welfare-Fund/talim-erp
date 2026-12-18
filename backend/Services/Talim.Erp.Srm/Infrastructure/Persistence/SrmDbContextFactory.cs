using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Talim.Erp.Srm.Infrastructure.Persistence;

/// <summary>
/// Design-time factory so EF Core tooling (migrations) can construct the context without booting the host.
/// The connection string is a placeholder — migrations are generated, not executed, at design time.
/// </summary>
public sealed class SrmDbContextFactory : IDesignTimeDbContextFactory<SrmDbContext>
{
    public SrmDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<SrmDbContext>()
            .UseNpgsql("Host=localhost;Database=srmdb;Username=postgres;Password=postgres")
            .Options;

        return new SrmDbContext(options);
    }
}
