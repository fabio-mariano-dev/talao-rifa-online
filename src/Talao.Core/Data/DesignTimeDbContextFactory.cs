using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Talao.Core.Data;

internal sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<TalaoDbContext>
{
    public TalaoDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<TalaoDbContext>().UseSqlite("Data Source=design.db").Options);
}
