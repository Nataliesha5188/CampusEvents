using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Configuration;
using CampusEvents.Data;
using Xunit;

namespace CampusEvents.Tests;

public class HttpSmokeTests : IClassFixture<WebApplicationFactory<Program>>
{
	private readonly WebApplicationFactory<Program> _factory;

	public HttpSmokeTests(WebApplicationFactory<Program> factory)
	{
		_factory = factory.WithWebHostBuilder(builder =>
		{
			builder.UseEnvironment("Testing");
			builder.ConfigureAppConfiguration((_, config) =>
			{
				config.AddInMemoryCollection(new Dictionary<string, string?>
				{
					["ConnectionStrings:DefaultConnection"] =
						"Data Source=:memory:"
				});
			});
		});
	}

	[Theory]
	[InlineData("/")]
	[InlineData("/Events")]
	[InlineData("/Events/999999")]
	[InlineData("/Home/Privacy")]
	public async Task PublicRoutes_ReturnControlledHttpResponses(string path)
	{
		await using var scope = _factory.Services.CreateAsyncScope();
		var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
		await context.Database.OpenConnectionAsync();
		await context.Database.MigrateAsync();

		using var client = _factory.CreateClient();
		var response = await client.GetAsync(path);

		Assert.True(
			response.StatusCode is System.Net.HttpStatusCode.OK
				or System.Net.HttpStatusCode.NotFound,
			$"{path} returned {response.StatusCode}");
	}
}
