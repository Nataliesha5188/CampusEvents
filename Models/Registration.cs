namespace CampusEvents.Models;

public class Registration
{
	public int Id { get; set; }

	public string ParticipantId { get; set; } = string.Empty;

	public ApplicationUser? Participant { get; set; }

	public int EventId { get; set; }

	public Event? Event { get; set; }

	public DateTime RegisteredAt { get; set; }
}