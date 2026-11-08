using System.ComponentModel.DataAnnotations;

namespace CampusEvents.Models;

public class Event
{
	public int Id { get; set; }

	[Required]
	public string Title { get; set; } = string.Empty;

	[Required]
	public string Description { get; set; } = string.Empty;

	[Required]
	public string Location { get; set; } = string.Empty;

	public DateTime StartDateTime { get; set; }

	public DateTime EndDateTime { get; set; }

	public int Capacity { get; set; }

	public EventStatus Status { get; set; }

	public int CategoryId { get; set; }

	public Category? Category { get; set; }

	public string OrganizerId { get; set; } = string.Empty;

	public ApplicationUser? Organizer { get; set; }

	public ICollection<Registration>? Registrations { get; set; }
}