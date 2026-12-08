using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.RegularExpressions;
using CampusEvents.Data;
using CampusEvents.Models;
using CampusEvents.Security;
using CampusEvents.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Xunit;

namespace CampusEvents.Tests;

public class HttpSmokeTests : IClassFixture<WebApplicationFactory<Program>>, IDisposable
{
	private readonly string _databasePath = Path.Combine(
		Path.GetTempPath(),
		$"CampusEventsTests-{Guid.NewGuid():N}.db");
	private readonly WebApplicationFactory<Program> _factory;

	public HttpSmokeTests(WebApplicationFactory<Program> factory)
	{
		_factory = factory.WithWebHostBuilder(builder =>
		{
			builder.UseEnvironment("Testing");
			builder.ConfigureTestServices(services =>
			{
				services.RemoveAll<DbContextOptions<ApplicationDbContext>>();
				services.RemoveAll<ApplicationDbContext>();
				services.AddDbContext<ApplicationDbContext>(
					options => options.UseSqlite($"Data Source={_databasePath}"));

				services.AddAuthentication(options =>
				{
					options.DefaultAuthenticateScheme = TestAuthHandler.SchemeName;
					options.DefaultChallengeScheme = IdentityConstants.ApplicationScheme;
					options.DefaultForbidScheme = IdentityConstants.ApplicationScheme;
				}).AddScheme<AuthenticationSchemeOptions, TestAuthHandler>(
					TestAuthHandler.SchemeName,
					_ => { });
			});
		});
	}

	[Theory]
	[InlineData("/")]
	[InlineData("/Events")]
	[InlineData("/Events/999999")]
	[InlineData("/Home/Privacy")]
	public async Task PublicRoutes_ReturnExpectedHttpResponses(string path)
	{
		using var client = _factory.CreateClient();
		var response = await client.GetAsync(path);
		var expected = path == "/Events/999999"
			? System.Net.HttpStatusCode.NotFound
			: System.Net.HttpStatusCode.OK;

		Assert.Equal(expected, response.StatusCode);
	}

	[Fact]
	public async Task AdministratorRoutes_DenyParticipant()
	{
		using var client = AuthenticatedClient("participant-1", "Participant");

		var response = await client.GetAsync("/Admin/Events");

		Assert.Equal(System.Net.HttpStatusCode.Redirect, response.StatusCode);
		Assert.Equal("/Account/AccessDenied", response.Headers.Location?.AbsolutePath);
	}

	[Fact]
	public async Task AdministratorCanGrantAndRemoveOrganizerRole()
	{
		var runId = Guid.NewGuid().ToString("N");
		var user = await CreateIdentityUserAsync($"role-target-{runId}", "Role Target");
		using var client = AuthenticatedClient($"admin-{runId}", RoleNames.Administrator);

		var grantToken = await GetAntiforgeryTokenAsync(client, "/AdminUsers");
		var grantResponse = await PostWithTokenAsync(
			client,
			$"/AdminUsers/GrantOrganizer/{user.Id}",
			grantToken);

		Assert.Equal(System.Net.HttpStatusCode.Redirect, grantResponse.StatusCode);
		await using (var scope = _factory.Services.CreateAsyncScope())
		{
			var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
			var savedUser = await userManager.FindByIdAsync(user.Id);
			Assert.NotNull(savedUser);
			Assert.True(await userManager.IsInRoleAsync(savedUser, RoleNames.Organizer));
		}

		var removeToken = await GetAntiforgeryTokenAsync(client, "/AdminUsers");
		var removeResponse = await PostWithTokenAsync(
			client,
			$"/AdminUsers/RemoveOrganizer/{user.Id}",
			removeToken);

		Assert.Equal(System.Net.HttpStatusCode.Redirect, removeResponse.StatusCode);
		await using var verifyScope = _factory.Services.CreateAsyncScope();
		var verifyUserManager = verifyScope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
		var verifiedUser = await verifyUserManager.FindByIdAsync(user.Id);
		Assert.NotNull(verifiedUser);
		Assert.False(await verifyUserManager.IsInRoleAsync(verifiedUser, RoleNames.Organizer));
	}

	[Fact]
	public async Task AdministratorBootstrapCreatesNewAdminButRefusesToElevateExistingUser()
	{
		var runId = Guid.NewGuid().ToString("N");
		var email = $"bootstrap-admin-{runId}@test.local";
		const string password = "BootstrapPassword1!";

		await using (var scope = _factory.Services.CreateAsyncScope())
		{
			var bootstrapper = scope.ServiceProvider
				.GetRequiredService<AdministratorBootstrapper>();
			await bootstrapper.EnsureAdministratorAsync(
				email,
				password,
				"Bootstrap Administrator");
			await bootstrapper.EnsureAdministratorAsync(
				email,
				password,
				"Bootstrap Administrator");

			var userManager = scope.ServiceProvider
				.GetRequiredService<UserManager<ApplicationUser>>();
			var createdUser = await userManager.FindByEmailAsync(email);
			Assert.NotNull(createdUser);
			Assert.True(await userManager.CheckPasswordAsync(createdUser, password));
			Assert.True(await userManager.IsInRoleAsync(
				createdUser,
				RoleNames.Administrator));
		}

		var existingUser = await CreateIdentityUserAsync(
			$"existing-bootstrap-target-{runId}",
			"Existing User");
		await using var verifyScope = _factory.Services.CreateAsyncScope();
		var verifyBootstrapper = verifyScope.ServiceProvider
			.GetRequiredService<AdministratorBootstrapper>();
		var userManagerForVerify = verifyScope.ServiceProvider
			.GetRequiredService<UserManager<ApplicationUser>>();

		await Assert.ThrowsAsync<InvalidOperationException>(() =>
			verifyBootstrapper.EnsureAdministratorAsync(
				existingUser.Email!,
				password,
				"Existing User"));

		var verifiedExistingUser = await userManagerForVerify.FindByIdAsync(existingUser.Id);
		Assert.NotNull(verifiedExistingUser);
		Assert.False(await userManagerForVerify.IsInRoleAsync(
			verifiedExistingUser,
			RoleNames.Administrator));
	}

	[Fact]
	public async Task AdministratorCanManageCategoriesButCannotDeleteCategoryInUse()
	{
		var runId = Guid.NewGuid().ToString("N");
		using var client = AuthenticatedClient($"admin-{runId}", RoleNames.Administrator);
		var categoryName = $"Admin category {runId}";
		var createToken = await GetAntiforgeryTokenAsync(client, "/AdminCategories/Create");
		var createResponse = await PostWithTokenAsync(
			client,
			"/AdminCategories/Create",
			createToken,
			new Dictionary<string, string> { ["Name"] = $"  {categoryName}  " });

		Assert.Equal(System.Net.HttpStatusCode.Redirect, createResponse.StatusCode);
		int categoryId;
		await using (var scope = _factory.Services.CreateAsyncScope())
		{
			var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
			var createdCategory = await context.Categories.SingleAsync(item => item.Name == categoryName);
			categoryId = createdCategory.Id;
		}

		var editedName = $"Edited category {runId}";
		var editToken = await GetAntiforgeryTokenAsync(client, $"/AdminCategories/Edit/{categoryId}");
		var editResponse = await PostWithTokenAsync(
			client,
			$"/AdminCategories/Edit/{categoryId}",
			editToken,
			new Dictionary<string, string> { ["Name"] = editedName });
		Assert.Equal(System.Net.HttpStatusCode.Redirect, editResponse.StatusCode);

		await using (var scope = _factory.Services.CreateAsyncScope())
		{
			var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
			Assert.Equal(editedName,
				await context.Categories
					.Where(item => item.Id == categoryId)
					.Select(item => item.Name)
					.SingleAsync());
		}

		var deleteToken = await GetAntiforgeryTokenAsync(client, $"/AdminCategories/Delete/{categoryId}");
		var deleteResponse = await PostWithTokenAsync(
			client,
			$"/AdminCategories/DeleteConfirmed/{categoryId}",
			deleteToken);
		Assert.Equal(System.Net.HttpStatusCode.Redirect, deleteResponse.StatusCode);

		await using (var scope = _factory.Services.CreateAsyncScope())
		{
			var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
			Assert.False(await context.Categories.AnyAsync(item => item.Id == categoryId));
		}

		var seededEventId = await SeedEventAsync(
			$"category-owner-{runId}",
			$"category-foreign-{runId}",
			$"category-participant-{runId}");
		int inUseCategoryId;
		await using (var scope = _factory.Services.CreateAsyncScope())
		{
			var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
			inUseCategoryId = await context.Events
				.Where(item => item.Id == seededEventId)
				.Select(item => item.CategoryId)
				.SingleAsync();
		}

		var inUsePage = await client.GetAsync($"/AdminCategories/Delete/{inUseCategoryId}");
		Assert.Equal(System.Net.HttpStatusCode.OK, inUsePage.StatusCode);
		Assert.Contains("This Category is in use and cannot be deleted.",
			await inUsePage.Content.ReadAsStringAsync());

		var inUseDeleteToken = await GetAntiforgeryTokenAsync(client, "/AdminCategories/Create");
		var rejectedDeleteResponse = await PostWithTokenAsync(
			client,
			$"/AdminCategories/DeleteConfirmed/{inUseCategoryId}",
			inUseDeleteToken);
		Assert.Equal(System.Net.HttpStatusCode.Redirect, rejectedDeleteResponse.StatusCode);

		await using var verifyScope = _factory.Services.CreateAsyncScope();
		var verifyContext = verifyScope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
		Assert.True(await verifyContext.Categories.AnyAsync(item => item.Id == inUseCategoryId));
	}

	[Fact]
	public async Task AdministratorEventList_RejectsInvalidPageSize()
	{
		using var client = AuthenticatedClient("admin-1", RoleNames.Administrator);

		var response = await client.GetAsync("/Admin/Events?pageSize=17");

		Assert.Equal(System.Net.HttpStatusCode.BadRequest, response.StatusCode);
	}

	[Fact]
	public async Task AdministratorCanCancelForeignPublishedEventWithoutChangingOwner()
	{
		var runId = Guid.NewGuid().ToString("N");
		var ownerId = $"organizer-owner-{runId}";
		var foreignOwnerId = $"organizer-foreign-{runId}";
		var participantId = $"event-participant-{runId}";
		var eventId = await SeedEventAsync(ownerId, foreignOwnerId, participantId);
		using var client = AuthenticatedClient("admin-1", RoleNames.Administrator);

		var token = await GetAntiforgeryTokenAsync(client, "/Admin/Events");
		using var content = new FormUrlEncodedContent(new Dictionary<string, string>
		{
			["__RequestVerificationToken"] = token
		});
		var cancelResponse = await client.PostAsync(
			$"/Admin/CancelEvent/{eventId}?page=1&pageSize=10",
			content);

		Assert.Equal(System.Net.HttpStatusCode.Redirect, cancelResponse.StatusCode);
		Assert.StartsWith("/Admin/Events", cancelResponse.Headers.Location?.OriginalString);

		await using var scope = _factory.Services.CreateAsyncScope();
		var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
		var savedEvent = await context.Events.AsNoTracking().SingleAsync(item => item.Id == eventId);
		Assert.Equal(EventStatus.Cancelled, savedEvent.Status);
		Assert.Equal(ownerId, savedEvent.OrganizerId);
	}

	[Fact]
	public async Task ParticipantCanRegisterOnceAndCancelToReleaseCapacity()
	{
		var runId = Guid.NewGuid().ToString("N");
		var ownerId = $"organizer-owner-{runId}";
		var foreignOwnerId = $"organizer-foreign-{runId}";
		var existingParticipantId = $"event-participant-{runId}";
		var participantId = $"new-participant-{runId}";
		var eventId = await SeedEventAsync(ownerId, foreignOwnerId, existingParticipantId);

		await using (var scope = _factory.Services.CreateAsyncScope())
		{
			var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
			context.Users.Add(CreateUser(participantId, "New Participant"));
			await context.SaveChangesAsync();
		}

		using var client = AuthenticatedClient(participantId, "Participant");
		var eventToken = await GetAntiforgeryTokenAsync(client, $"/Events/Details/{eventId}");

		var registration = await PostWithTokenAsync(
			client,
			$"/Registrations/Register/{eventId}",
			eventToken);
		Assert.Equal(System.Net.HttpStatusCode.Redirect, registration.StatusCode);

		var duplicate = await PostWithTokenAsync(
			client,
			$"/Registrations/Register/{eventId}",
			eventToken);
		Assert.Equal(System.Net.HttpStatusCode.Redirect, duplicate.StatusCode);

		int registrationId;
		await using (var scope = _factory.Services.CreateAsyncScope())
		{
			var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
			var registrations = await context.Registrations
				.AsNoTracking()
				.Where(item => item.EventId == eventId)
				.ToListAsync();
			Assert.Equal(2, registrations.Count);
			registrationId = registrations.Single(item => item.ParticipantId == participantId).Id;
		}

		var mineToken = await GetAntiforgeryTokenAsync(client, "/Registrations/Mine");
		var cancellation = await PostWithTokenAsync(
			client,
			$"/Registrations/Cancel/{registrationId}",
			mineToken);
		Assert.Equal(System.Net.HttpStatusCode.Redirect, cancellation.StatusCode);

		await using var verifyScope = _factory.Services.CreateAsyncScope();
		var verifyContext = verifyScope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
		Assert.Equal(
			1,
			await verifyContext.Registrations.CountAsync(item => item.EventId == eventId));
	}

	[Fact]
	public async Task OrganizerCanCreatePublishEditCancelAndDeleteDraft()
	{
		var runId = Guid.NewGuid().ToString("N");
		var ownerId = $"organizer-owner-{runId}";
		var foreignOwnerId = $"organizer-foreign-{runId}";
		var participantId = $"event-participant-{runId}";
		var seededEventId = await SeedEventAsync(ownerId, foreignOwnerId, participantId);
		int categoryId;
		await using (var scope = _factory.Services.CreateAsyncScope())
		{
			var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
			categoryId = await context.Events
				.Where(item => item.Id == seededEventId)
				.Select(item => item.CategoryId)
				.SingleAsync();
		}

		using var client = AuthenticatedClient(ownerId, RoleNames.Organizer);
		var start = DateTime.Now.AddDays(14);
		var end = start.AddHours(2);
		var draftTitle = $"Organizer draft {runId}";
		var createToken = await GetAntiforgeryTokenAsync(client, "/Events/Create");
		var createResponse = await PostWithTokenAsync(
			client,
			"/Events/Create",
			createToken,
			EventForm(draftTitle, categoryId, start, end));
		Assert.Equal(System.Net.HttpStatusCode.Redirect, createResponse.StatusCode);

		int draftId;
		await using (var scope = _factory.Services.CreateAsyncScope())
		{
			var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
			var draft = await context.Events.SingleAsync(item => item.Title == draftTitle);
			Assert.Equal(ownerId, draft.OrganizerId);
			Assert.Equal(EventStatus.Draft, draft.Status);
			draftId = draft.Id;
		}

		var manageToken = await GetAntiforgeryTokenAsync(client, "/Events/Manage");
		var publishResponse = await PostWithTokenAsync(
			client,
			$"/Events/Publish/{draftId}",
			manageToken);
		Assert.Equal(System.Net.HttpStatusCode.Redirect, publishResponse.StatusCode);

		var editedTitle = $"Updated event {runId}";
		var editToken = await GetAntiforgeryTokenAsync(client, $"/Events/Edit/{draftId}");
		var editResponse = await PostWithTokenAsync(
			client,
			$"/Events/Edit/{draftId}",
			editToken,
			EventForm(editedTitle, categoryId, start, end));
		Assert.Equal(System.Net.HttpStatusCode.Redirect, editResponse.StatusCode);

		await using (var scope = _factory.Services.CreateAsyncScope())
		{
			var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
			var editedEvent = await context.Events.SingleAsync(item => item.Id == draftId);
			Assert.Equal(editedTitle, editedEvent.Title);
			Assert.Equal(EventStatus.Published, editedEvent.Status);
		}

		using (var foreignClient = AuthenticatedClient(foreignOwnerId, RoleNames.Organizer))
		{
			var foreignToken = await GetAntiforgeryTokenAsync(foreignClient, "/Events/Create");
			var foreignEditResponse = await PostWithTokenAsync(
				foreignClient,
				$"/Events/Edit/{draftId}",
				foreignToken,
				EventForm($"Unauthorized edit {runId}", categoryId, start, end));
			var foreignCancelResponse = await PostWithTokenAsync(
				foreignClient,
				$"/Events/Cancel/{draftId}",
				foreignToken);

			Assert.Equal(System.Net.HttpStatusCode.NotFound, foreignEditResponse.StatusCode);
			Assert.Equal(System.Net.HttpStatusCode.NotFound, foreignCancelResponse.StatusCode);
		}

		var cancelToken = await GetAntiforgeryTokenAsync(client, "/Events/Manage");
		var cancelResponse = await PostWithTokenAsync(
			client,
			$"/Events/Cancel/{draftId}",
			cancelToken);
		Assert.Equal(System.Net.HttpStatusCode.Redirect, cancelResponse.StatusCode);

		var secondDraftTitle = $"Draft to delete {runId}";
		var secondCreateToken = await GetAntiforgeryTokenAsync(client, "/Events/Create");
		var secondCreateResponse = await PostWithTokenAsync(
			client,
			"/Events/Create",
			secondCreateToken,
			EventForm(secondDraftTitle, categoryId, start, end));
		Assert.Equal(System.Net.HttpStatusCode.Redirect, secondCreateResponse.StatusCode);

		int secondDraftId;
		await using (var scope = _factory.Services.CreateAsyncScope())
		{
			var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
			secondDraftId = await context.Events
				.Where(item => item.Title == secondDraftTitle)
				.Select(item => item.Id)
				.SingleAsync();
		}

		var deleteToken = await GetAntiforgeryTokenAsync(client, $"/Events/Delete/{secondDraftId}");
		var deleteResponse = await PostWithTokenAsync(
			client,
			$"/Events/DeleteConfirmed/{secondDraftId}",
			deleteToken,
			new Dictionary<string, string> { ["Id"] = secondDraftId.ToString() });
		Assert.Equal(System.Net.HttpStatusCode.Redirect, deleteResponse.StatusCode);

		await using var verifyScope = _factory.Services.CreateAsyncScope();
		var verifyContext = verifyScope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
		var cancelledEvent = await verifyContext.Events.SingleAsync(item => item.Id == draftId);
		Assert.Equal(editedTitle, cancelledEvent.Title);
		Assert.Equal(EventStatus.Cancelled, cancelledEvent.Status);
		Assert.False(await verifyContext.Events.AnyAsync(item => item.Id == secondDraftId));
	}

	[Fact]
	public async Task OrganizerRoster_EnforcesOwnershipAndAllowsDualRoleException()
	{
		var runId = Guid.NewGuid().ToString("N");
		var ownerId = $"organizer-owner-{runId}";
		var foreignOwnerId = $"organizer-foreign-{runId}";
		var participantId = $"event-participant-{runId}";
		var eventId = await SeedEventAsync(ownerId, foreignOwnerId, participantId);

		using var ownerClient = AuthenticatedClient(ownerId, RoleNames.Organizer);
		var ownedResponse = await ownerClient.GetAsync($"/Events/Registrations/{eventId}");
		var ownedHtml = await ownedResponse.Content.ReadAsStringAsync();

		Assert.Equal(System.Net.HttpStatusCode.OK, ownedResponse.StatusCode);
		Assert.Contains("Owned event", ownedHtml);
		Assert.Contains("Test Participant", ownedHtml);
		Assert.Contains("Remaining capacity", ownedHtml);

		using var foreignClient = AuthenticatedClient(foreignOwnerId, RoleNames.Organizer);
		var foreignResponse = await foreignClient.GetAsync($"/Events/Registrations/{eventId}");
		Assert.Equal(System.Net.HttpStatusCode.NotFound, foreignResponse.StatusCode);

		using var dualRoleClient = AuthenticatedClient(
			foreignOwnerId,
			$"{RoleNames.Organizer},{RoleNames.Administrator}");
		var dualRoleResponse = await dualRoleClient.GetAsync($"/Events/Registrations/{eventId}");
		var dualRoleHtml = await dualRoleResponse.Content.ReadAsStringAsync();

		Assert.Equal(System.Net.HttpStatusCode.OK, dualRoleResponse.StatusCode);
		Assert.Contains("Owned event", dualRoleHtml);
	}

	private HttpClient AuthenticatedClient(string userId, string roles)
	{
		var client = _factory.CreateClient(new WebApplicationFactoryClientOptions
		{
			AllowAutoRedirect = false
		});
		client.DefaultRequestHeaders.Add("X-Test-User", userId);
		client.DefaultRequestHeaders.Add("X-Test-Roles", roles);
		return client;
	}

	private static async Task<string> GetAntiforgeryTokenAsync(HttpClient client, string path)
	{
		var response = await client.GetAsync(path);
		Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);
		var html = await response.Content.ReadAsStringAsync();
		var tokenMatch = Regex.Match(
			html,
			"name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"");
		Assert.True(tokenMatch.Success, $"{path} must include an anti-forgery token.");
		return tokenMatch.Groups[1].Value;
	}

	private static async Task<HttpResponseMessage> PostWithTokenAsync(
		HttpClient client,
		string path,
		string token,
		IReadOnlyDictionary<string, string>? fields = null)
	{
		var formFields = fields is null
			? new Dictionary<string, string>()
			: new Dictionary<string, string>(fields);
		formFields["__RequestVerificationToken"] = token;
		using var content = new FormUrlEncodedContent(formFields);
		return await client.PostAsync(path, content);
	}

	private static IReadOnlyDictionary<string, string> EventForm(
		string title,
		int categoryId,
		DateTime start,
		DateTime end)
	{
		return new Dictionary<string, string>
		{
			["Title"] = title,
			["Description"] = "Automated organizer lifecycle test event.",
			["CategoryId"] = categoryId.ToString(),
			["Location"] = "Test campus",
			["StartDateTime"] = start.ToString("yyyy-MM-ddTHH:mm"),
			["EndDateTime"] = end.ToString("yyyy-MM-ddTHH:mm"),
			["Capacity"] = "4"
		};
	}

	private async Task<int> SeedEventAsync(
		string ownerId,
		string foreignOwnerId,
		string participantId)
	{
		await using var scope = _factory.Services.CreateAsyncScope();
		var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
		Assert.Contains(_databasePath, context.Database.GetConnectionString());

		context.Users.AddRange(
			CreateUser(ownerId, "Owner Organizer"),
			CreateUser(foreignOwnerId, "Foreign Organizer"),
			CreateUser(participantId, "Test Participant"));

		var eventItem = new Event
		{
			Title = "Owned event",
			Description = "Test event",
			Location = "Campus",
			StartDateTime = DateTime.UtcNow.AddDays(2),
			EndDateTime = DateTime.UtcNow.AddDays(2).AddHours(1),
			Capacity = 3,
			Status = EventStatus.Published,
			Category = new Category { Name = $"Test-{Guid.NewGuid():N}" },
			OrganizerId = ownerId
		};
		context.Events.Add(eventItem);
		context.Registrations.Add(new Registration
		{
			ParticipantId = participantId,
			Event = eventItem,
			RegisteredAt = DateTime.UtcNow
		});
		await context.SaveChangesAsync();

		return eventItem.Id;
	}

	private static ApplicationUser CreateUser(string id, string displayName)
	{
		var userName = $"{id}-{Guid.NewGuid():N}@test.local";
		return new ApplicationUser
		{
			Id = id,
			UserName = userName,
			NormalizedUserName = userName.ToUpperInvariant(),
			Email = userName,
			NormalizedEmail = userName.ToUpperInvariant(),
			EmailConfirmed = true,
			DisplayName = displayName
		};
	}

	private async Task<ApplicationUser> CreateIdentityUserAsync(string id, string displayName)
	{
		await using var scope = _factory.Services.CreateAsyncScope();
		var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
		var user = CreateUser(id, displayName);
		var result = await userManager.CreateAsync(user, "TestPassword1!");
		Assert.True(result.Succeeded, string.Join("; ", result.Errors.Select(error => error.Description)));
		return user;
	}

	public void Dispose()
	{
		_factory.Dispose();
		SqliteConnection.ClearAllPools();
		foreach (var suffix in new[] { "", "-shm", "-wal" })
		{
			var path = _databasePath + suffix;
			if (File.Exists(path))
			{
				File.Delete(path);
			}
		}
	}
}

public sealed class TestAuthHandler : AuthenticationHandler<AuthenticationSchemeOptions>
{
	public const string SchemeName = "CemsTest";

	public TestAuthHandler(
		IOptionsMonitor<AuthenticationSchemeOptions> options,
		ILoggerFactory logger,
		UrlEncoder encoder)
		: base(options, logger, encoder)
	{
	}

	protected override Task<AuthenticateResult> HandleAuthenticateAsync()
	{
		var userId = Request.Headers["X-Test-User"].ToString();
		if (string.IsNullOrWhiteSpace(userId))
		{
			return Task.FromResult(AuthenticateResult.NoResult());
		}

		var claims = new List<Claim>
		{
			new(ClaimTypes.NameIdentifier, userId),
			new(ClaimTypes.Name, userId)
		};
		claims.AddRange(Request.Headers["X-Test-Roles"]
			.ToString()
			.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
			.Select(role => new Claim(ClaimTypes.Role, role)));

		var identity = new ClaimsIdentity(claims, SchemeName);
		var principal = new ClaimsPrincipal(identity);
		var ticket = new AuthenticationTicket(principal, SchemeName);
		return Task.FromResult(AuthenticateResult.Success(ticket));
	}
}
