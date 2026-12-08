using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace CampusEvents.Data;

public sealed class ApplicationDbContextFactory
	: IDesignTimeDbContextFactory<ApplicationDbContext>
{
	public ApplicationDbContext CreateDbContext(string[] args)
	{
		var options = new DbContextOptionsBuilder<ApplicationDbContext>()
			.UseSqlite("Data Source=:memory:")
			.Options;
		return new ApplicationDbContext(options);
	}
}
