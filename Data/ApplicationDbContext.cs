using CampusEvents.Models;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace CampusEvents.Data;

public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
{
	public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
			: base(options)
	{
	}

	protected ApplicationDbContext(DbContextOptions options)
			: base(options)
	{
	}

	public DbSet<Event> Events { get; set; }

	public DbSet<Category> Categories { get; set; }

	public DbSet<Registration> Registrations { get; set; }

	protected override void OnModelCreating(ModelBuilder builder)
	{
		base.OnModelCreating(builder);

		builder.Entity<Category>(entity =>
		{
			var name = entity.Property(category => category.Name)
				.IsRequired()
				.HasMaxLength(100);
			if (Database.IsSqlite())
			{
				name.UseCollation("NOCASE");
			}
			else if (Database.IsSqlServer())
			{
				name.UseCollation("Latin1_General_100_CI_AS_SC");
			}
			entity.HasIndex(category => category.Name).IsUnique();
		});

		builder.Entity<Registration>()
				.HasOne(registration => registration.Participant)
				.WithMany(user => user.Registrations)
				.HasForeignKey(registration => registration.ParticipantId)
				.OnDelete(DeleteBehavior.Restrict);

		builder.Entity<Registration>()
				.HasOne(registration => registration.Event)
				.WithMany(eventItem => eventItem.Registrations)
				.HasForeignKey(registration => registration.EventId)
				.OnDelete(DeleteBehavior.Cascade);

		builder.Entity<Registration>()
				.HasIndex(
						registration => new
						{
							registration.EventId,
							registration.ParticipantId
						})
				.IsUnique();
	}
}