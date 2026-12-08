using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace CampusEvents.Data;

public sealed class SqlServerApplicationDbContext : ApplicationDbContext
{
	public SqlServerApplicationDbContext(
		DbContextOptions<SqlServerApplicationDbContext> options)
		: base(options)
	{
	}
}

public sealed class SqlServerApplicationDbContextFactory
	: IDesignTimeDbContextFactory<SqlServerApplicationDbContext>
{
	public SqlServerApplicationDbContext CreateDbContext(string[] args)
	{
		var connectionString =
			Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection")
			?? "Server=localhost;Database=CampusEventsDesignTime;Integrated Security=True;TrustServerCertificate=True";
		var options = new DbContextOptionsBuilder<SqlServerApplicationDbContext>()
			.UseSqlServer(connectionString)
			.Options;
		return new SqlServerApplicationDbContext(options);
	}
}
