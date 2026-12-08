using CampusEvents.Data;
using CampusEvents.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Xunit;

namespace CampusEvents.Tests;

public class DatabaseProviderTests
{
	[Fact]
	public void SqliteAndSqlServerHaveSeparateMigrationSetsAndCategoryCollations()
	{
		var sqliteOptions = new DbContextOptionsBuilder<ApplicationDbContext>()
			.UseSqlite("Data Source=:memory:")
			.Options;
		using var sqliteContext = new ApplicationDbContext(sqliteOptions);

		var sqlServerOptions = new DbContextOptionsBuilder<SqlServerApplicationDbContext>()
			.UseSqlServer(
				"Server=localhost;Database=CampusEventsTests;User Id=test;Password=test;TrustServerCertificate=True")
			.Options;
		using var sqlServerContext = new SqlServerApplicationDbContext(sqlServerOptions);

		var sqliteMigrations = sqliteContext.Database.GetMigrations().ToArray();
		var sqlServerMigrations = sqlServerContext.Database.GetMigrations().ToArray();
		var sqliteCategoryName = sqliteContext.GetService<IDesignTimeModel>().Model
			.FindEntityType(typeof(Category))!
			.FindProperty(nameof(Category.Name))!;
		var sqlServerCategoryName = sqlServerContext.GetService<IDesignTimeModel>().Model
			.FindEntityType(typeof(Category))!
			.FindProperty(nameof(Category.Name))!;

		Assert.Contains(
			"00000000000000_CreateIdentitySchema",
			sqliteMigrations);
		Assert.DoesNotContain(
			sqliteMigrations,
			migration => migration.EndsWith(
				"_InitialSqlServer",
				StringComparison.Ordinal));
		Assert.Equal("NOCASE", sqliteCategoryName.GetCollation());

		Assert.Contains(
			sqlServerMigrations,
			migration => migration.EndsWith(
				"_InitialSqlServer",
				StringComparison.Ordinal));
		Assert.DoesNotContain(
			"00000000000000_CreateIdentitySchema",
			sqlServerMigrations);
		Assert.Equal(
			"Latin1_General_100_CI_AS_SC",
			sqlServerCategoryName.GetCollation());
		Assert.Equal("nvarchar(100)", sqlServerCategoryName.GetColumnType());
	}
}
