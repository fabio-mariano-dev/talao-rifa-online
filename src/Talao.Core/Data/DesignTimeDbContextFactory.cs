using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Talao.Core.Data;

/// <summary>Lets "dotnet ef" create migrations without starting the web application.</summary>
internal sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<TalaoDbContext>
{
    public TalaoDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<TalaoDbContext>().UseSqlite("Data Source=design.db").Options);
}
