using CampusEvents.Data;
using CampusEvents.Models;
using Microsoft.EntityFrameworkCore;

namespace CampusEvents.Services;

public enum RegistrationAttemptStatus
{
	Success,
	EventNotFound,
	Unavailable,
	Duplicate,
	Full
}

public class RegistrationService
{
	private readonly ApplicationDbContext _context;
	private readonly TimeProvider _timeProvider;

	public RegistrationService(
			ApplicationDbContext context,
			TimeProvider timeProvider)
	{
		_context = context;
		_timeProvider = timeProvider;
	}

	public async Task<RegistrationAttemptStatus> TryRegisterAsync(
			string participantId,
			int eventId)
	{
		await using var transaction = await _context.Database.BeginTransactionAsync();

		var eventItem = await _context.Events
				.FirstOrDefaultAsync(eventItem =>
						eventItem.Id == eventId);

		if (eventItem is null)
		{
			return RegistrationAttemptStatus.EventNotFound;
		}

		var now = _timeProvider.GetLocalNow().DateTime;

		if (eventItem.Status != EventStatus.Published ||
				eventItem.StartDateTime <= now)
		{
			return RegistrationAttemptStatus.Unavailable;
		}

		var alreadyRegistered =
				await _context.Registrations.AnyAsync(registration =>
						registration.ParticipantId == participantId &&
						registration.EventId == eventId);

		if (alreadyRegistered)
		{
			return RegistrationAttemptStatus.Duplicate;
		}

		var currentRegistrationCount =
				await _context.Registrations.CountAsync(registration =>
						registration.EventId == eventId);

		if (currentRegistrationCount >= eventItem.Capacity)
		{
			return RegistrationAttemptStatus.Full;
		}

		var registration = new Registration
		{
			ParticipantId = participantId,
			EventId = eventId,
			RegisteredAt = now
		};

		_context.Registrations.Add(registration);

		try
		{
			await _context.SaveChangesAsync();
			await transaction.CommitAsync();
			return RegistrationAttemptStatus.Success;
		}
		catch (DbUpdateException)
		{
			await transaction.RollbackAsync();
			return RegistrationAttemptStatus.Duplicate;
		}
	}
}