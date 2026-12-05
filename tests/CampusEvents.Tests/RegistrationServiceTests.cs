using CampusEvents.Data;
using CampusEvents.Models;
using CampusEvents.Services;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace CampusEvents.Tests;

public class RegistrationServiceTests
{
	private static ApplicationDbContext CreateContext()
	{
		var options = new DbContextOptionsBuilder<ApplicationDbContext>()
			.UseSqlite("Data Source=:memory:")
			.Options;
		var context = new ApplicationDbContext(options);
		context.Database.OpenConnection();
		context.Database.EnsureCreated();
		return context;
	}

	[Fact]
	public async Task Register_RejectsDuplicateRegistration()
	{
		await using var context = CreateContext();
		var category = new Category { Name = "Test" };
		var organizer = new ApplicationUser { Id = "owner", UserName = "owner@test.local", DisplayName = "Owner" };
		var participant = new ApplicationUser { Id = "participant", UserName = "participant@test.local", DisplayName = "Participant" };
		context.Users.AddRange(organizer, participant);
		var eventItem = new Event
		{
			Title = "Future",
			Description = "Test",
			Location = "Hall",
			StartDateTime = DateTime.UtcNow.AddDays(1),
			EndDateTime = DateTime.UtcNow.AddDays(1).AddHours(1),
			Capacity = 2,
			Status = EventStatus.Published,
			Category = category,
			OrganizerId = "owner"
		};
		context.Events.Add(eventItem);
		await context.SaveChangesAsync();

		var service = new RegistrationService(context, TimeProvider.System);
		var first = await service.TryRegisterAsync("participant", eventItem.Id);
		var second = await service.TryRegisterAsync("participant", eventItem.Id);

		Assert.Equal(RegistrationAttemptStatus.Success, first);
		Assert.Equal(RegistrationAttemptStatus.Duplicate, second);
		Assert.Equal(1, await context.Registrations.CountAsync());
	}

	[Fact]
	public async Task Register_RejectsFullEvent()
	{
		await using var context = CreateContext();
		var organizer = new ApplicationUser { Id = "owner", UserName = "owner@test.local", DisplayName = "Owner" };
		var participant1 = new ApplicationUser { Id = "participant-1", UserName = "participant1@test.local", DisplayName = "Participant 1" };
		var participant2 = new ApplicationUser { Id = "participant-2", UserName = "participant2@test.local", DisplayName = "Participant 2" };
		context.Users.AddRange(organizer, participant1, participant2);
		var eventItem = new Event
		{
			Title = "Full",
			Description = "Test",
			Location = "Hall",
			StartDateTime = DateTime.UtcNow.AddDays(1),
			EndDateTime = DateTime.UtcNow.AddDays(1).AddHours(1),
			Capacity = 1,
			Status = EventStatus.Published,
			Category = new Category { Name = "Test" },
			OrganizerId = "owner"
		};
		context.Events.Add(eventItem);
		await context.SaveChangesAsync();

		var service = new RegistrationService(context, TimeProvider.System);
		Assert.Equal(RegistrationAttemptStatus.Success,
			await service.TryRegisterAsync("participant-1", eventItem.Id));
		Assert.Equal(RegistrationAttemptStatus.Full,
			await service.TryRegisterAsync("participant-2", eventItem.Id));
	}

	[Fact]
	public async Task CategoryNames_AreCaseInsensitiveUnique()
	{
		await using var context = CreateContext();
		context.Categories.Add(new Category { Name = "Academic" });
		await context.SaveChangesAsync();
		context.Categories.Add(new Category { Name = "academic" });

		await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
	}
}
