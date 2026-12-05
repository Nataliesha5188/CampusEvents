using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using CampusEvents.Data;
using CampusEvents.Models;
using Microsoft.AspNetCore.Authorization;
using CampusEvents.Security;
using CampusEvents.ViewModels;

namespace CampusEvents.Controllers
{
    public class EventsController : Controller
    {
        private readonly ILogger<EventsController> _logger;
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly TimeProvider _timeProvider;

        private static readonly int[] AllowedPageSizes =
 {
    10,
    25,
    50
};

        private const int DefaultPageSize = 10;

        public EventsController(
    ILogger<EventsController> logger,
    ApplicationDbContext context,
    UserManager<ApplicationUser> userManager,
    TimeProvider timeProvider)
        {
            _logger = logger;
            _context = context;
            _userManager = userManager;
            _timeProvider = timeProvider;
        }

        // GET: Events
        public async Task<IActionResult> Index(
    string? search,
    int? categoryId,
    int? page,
    int? pageSize)
        {
            _logger.LogInformation(
                "Loading Published upcoming CEMS events with public filters.");

            var now = _timeProvider.GetLocalNow().DateTime;


            var query = _context.Events
                .AsNoTracking()
                .Include(eventItem => eventItem.Category)
                .Where(eventItem =>
                    eventItem.Status == EventStatus.Published &&
                    eventItem.StartDateTime > now);

            if (!string.IsNullOrWhiteSpace(search))
            {
                var searchTerm = search.Trim();

                query = query.Where(eventItem =>
                    eventItem.Title.Contains(searchTerm) ||
                    eventItem.Location.Contains(searchTerm));
            }

            if (categoryId.HasValue)
            {
                query = query.Where(eventItem =>
                    eventItem.CategoryId == categoryId.Value);
            }

            var totalCount = await query.CountAsync();

            var selectedPageSize =
                           pageSize.GetValueOrDefault(DefaultPageSize);

            if (!AllowedPageSizes.Contains(selectedPageSize))
            {
                selectedPageSize = DefaultPageSize;
            }
            var totalPages =
    (int)Math.Ceiling(totalCount / (double)selectedPageSize);

            var currentPage = page.GetValueOrDefault(1);

            if (currentPage < 1)
            {
                currentPage = 1;
            }

            if (totalPages > 0 && currentPage > totalPages)
            {
                currentPage = totalPages;
            }

            if (totalPages == 0)
            {
                currentPage = 1;
            }

            var events = await query
                .OrderBy(eventItem => eventItem.StartDateTime)
                .ThenBy(eventItem => eventItem.Id)
                .Skip((currentPage - 1) * selectedPageSize)
.Take(selectedPageSize)
                .ToListAsync();

            var categories = await _context.Categories
                .AsNoTracking()
                .OrderBy(category => category.Name)
                .ToListAsync();

            var viewModel = new EventSearchViewModel
            {
                Events = events,
                Categories = categories,
                Search = search,
                CategoryId = categoryId,
                CurrentPage = currentPage,
                PageSize = selectedPageSize,
                PageSizeOptions = AllowedPageSizes,
                TotalCount = totalCount,
                TotalPages = totalPages
            };

            return View(viewModel);
        }
        [HttpGet]
        [Authorize(Roles = RoleNames.Organizer)]
        public async Task<IActionResult> Registrations(int id)
        {
            var organizer = await _userManager.GetUserAsync(User);
            if (organizer is null)
            {
                return Challenge();
            }

            var hasAdministratorAccess = User.IsInRole(RoleNames.Administrator);
            var eventInfo = await _context.Events
                .AsNoTracking()
                .Where(eventItem =>
                    eventItem.Id == id &&
                    (eventItem.OrganizerId == organizer.Id || hasAdministratorAccess))
                .Select(eventItem => new
                {
                    eventItem.Id,
                    eventItem.Title,
                    eventItem.Capacity
                })
                .SingleOrDefaultAsync();

            if (eventInfo is null)
            {
                return NotFound();
            }

            var participants = await _context.Registrations
                .AsNoTracking()
                .Where(registration => registration.EventId == eventInfo.Id)
                .Include(registration => registration.Participant)
                .OrderBy(registration => registration.RegisteredAt)
                .ThenBy(registration => registration.Id)
                .Select(registration => new OrganizerRegistrationParticipantViewModel
                {
                    DisplayName = registration.Participant!.DisplayName,
                    Email = registration.Participant!.Email ?? string.Empty,
                    RegisteredAt = registration.RegisteredAt
                })
                .ToListAsync();

            var model = new OrganizerRegistrationViewModel
            {
                EventId = eventInfo.Id,
                EventTitle = eventInfo.Title,
                Capacity = eventInfo.Capacity,
                CurrentRegistrationCount = participants.Count,
                RemainingCapacity = Math.Max(0, eventInfo.Capacity - participants.Count),
                Participants = participants
            };

            return View(model);
        }

        [HttpGet]
        [Authorize(Roles = RoleNames.Organizer)]
        public async Task<IActionResult> Manage()
        {
            var organizer = await _userManager.GetUserAsync(User);

            if (organizer is null)
            {
                return Challenge();
            }

            var events = await _context.Events
                .AsNoTracking()
                .Include(e => e.Category)
                .Where(e => e.OrganizerId == organizer.Id)
                .OrderBy(e => e.StartDateTime)
                .ThenBy(e => e.Id)
                .ToListAsync();

            return View(events);
        }

        [HttpPost]
        [Authorize(Roles = RoleNames.Organizer)]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Publish(int id)
        {
            var organizer = await _userManager.GetUserAsync(User);

            if (organizer is null)
            {
                return Challenge();
            }

            var eventItem = await _context.Events
                .FirstOrDefaultAsync(eventItem =>
                    eventItem.Id == id &&
                    eventItem.OrganizerId == organizer.Id);

            if (eventItem is null)
            {
                return NotFound();
            }

            if (eventItem.Status != EventStatus.Draft)
            {
                TempData["ErrorMessage"] =
                    "Only draft Events can be published.";

                return RedirectToAction(nameof(Manage));
            }

            eventItem.Status = EventStatus.Published;

            await _context.SaveChangesAsync();

            TempData["StatusMessage"] =
                $"Published '{eventItem.Title}'.";

            return RedirectToAction(nameof(Manage));
        }

        [HttpPost]
        [Authorize(Roles = RoleNames.Organizer)]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Cancel(int id)
        {
            var organizer = await _userManager.GetUserAsync(User);

            if (organizer is null)
            {
                return Challenge();
            }

            var eventItem = await _context.Events
                .FirstOrDefaultAsync(item =>
                    item.Id == id &&
                    item.OrganizerId == organizer.Id);

            if (eventItem is null)
            {
                return NotFound();
            }

            if (eventItem.Status != EventStatus.Published)
            {
                TempData["ErrorMessage"] =
                    "Only a Published Event can be cancelled.";

                return RedirectToAction(nameof(Manage));
            }

            var now = _timeProvider.GetLocalNow().DateTime;

            if (eventItem.StartDateTime <= now)
            {
                TempData["ErrorMessage"] =
                    "A Published Event can be cancelled only before it starts.";

                return RedirectToAction(nameof(Manage));
            }

            eventItem.Status = EventStatus.Cancelled;

            await _context.SaveChangesAsync();

            TempData["StatusMessage"] =
                $"{eventItem.Title} was cancelled.";

            return RedirectToAction(nameof(Manage));
        }

        // GET: Events/Details/5
        [HttpGet]
        public async Task<IActionResult> Details(int id)
        {
            var eventItem = await _context.Events
                .AsNoTracking()
                .Include(eventItem => eventItem.Category)
                .Include(eventItem => eventItem.Organizer)
                .FirstOrDefaultAsync(eventItem =>
                    eventItem.Id == id &&
                    (eventItem.Status == EventStatus.Published ||
                     eventItem.Status == EventStatus.Cancelled));

            if (eventItem is null)
            {
                return NotFound();
            }

            var currentRegistrationCount =
                await _context.Registrations.CountAsync(registration =>
                    registration.EventId == eventItem.Id);

            var isCurrentUserRegistered = false;

            if (User.Identity?.IsAuthenticated == true)
            {
                var currentUser = await _userManager.GetUserAsync(User);

                if (currentUser is not null)
                {
                    isCurrentUserRegistered =
                        await _context.Registrations.AnyAsync(registration =>
                            registration.EventId == eventItem.Id &&
                            registration.ParticipantId == currentUser.Id);
                }
            }

            var model = new EventDetailsViewModel
            {
                EventItem = eventItem,
                CurrentRegistrationCount = currentRegistrationCount,
                RemainingCapacity = Math.Max(
                    0,
                    eventItem.Capacity - currentRegistrationCount),
                IsCurrentUserRegistered = isCurrentUserRegistered
            };

            return View(model);
        }

        // GET: Events/Create
        [HttpGet]
        [Authorize(Roles = RoleNames.Organizer)]
        public async Task<IActionResult> Create()
        {
            var model = new EventInputModel();

            await PopulateCategoryOptionsAsync(model);

            return View(model);
        }

        // POST: Events/Create
        [HttpPost]
        [Authorize(Roles = RoleNames.Organizer)]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(EventInputModel model)
        {
            await ValidateCategoryAsync(model);

            if (!ModelState.IsValid)
            {
                await PopulateCategoryOptionsAsync(model);
                return View(model);
            }

            var organizer = await _userManager.GetUserAsync(User);

            if (organizer is null)
            {
                return Challenge();
            }

            var eventItem = new Event
            {
                Title = model.Title.Trim(),
                Description = model.Description.Trim(),
                CategoryId = model.CategoryId!.Value,
                Location = model.Location.Trim(),
                StartDateTime = model.StartDateTime!.Value,
                EndDateTime = model.EndDateTime!.Value,
                Capacity = model.Capacity!.Value,

                OrganizerId = organizer.Id,
                Status = EventStatus.Draft
            };

            _context.Events.Add(eventItem);
            await _context.SaveChangesAsync();

            return RedirectToAction(nameof(Manage));
        }

        [HttpGet]
        [Authorize(Roles = RoleNames.Organizer)]
        public async Task<IActionResult> Edit(int id)
        {
            var organizer = await _userManager.GetUserAsync(User);

            if (organizer is null)
            {
                return Challenge();
            }

            var eventItem = await _context.Events
                .AsNoTracking()
                .FirstOrDefaultAsync(item =>
                    item.Id == id &&
                    item.OrganizerId == organizer.Id);

            if (eventItem is null)
            {
                return NotFound();
            }

            if (eventItem.Status == EventStatus.Cancelled)
            {
                TempData["ErrorMessage"] =
                    "A Cancelled Event can no longer be edited.";

                return RedirectToAction(nameof(Manage));
            }

            if (eventItem.Status != EventStatus.Draft &&
                eventItem.Status != EventStatus.Published)
            {
                return NotFound();
            }

            var model = new EventInputModel
            {
                Title = eventItem.Title,
                Description = eventItem.Description,
                CategoryId = eventItem.CategoryId,
                Location = eventItem.Location,
                StartDateTime = eventItem.StartDateTime,
                EndDateTime = eventItem.EndDateTime,
                Capacity = eventItem.Capacity
            };

            await PopulateCategoryOptionsAsync(model);

            return View(model);
        }

        [HttpPost]
        [Authorize(Roles = RoleNames.Organizer)]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, EventInputModel model)
        {
            var organizer = await _userManager.GetUserAsync(User);

            if (organizer is null)
            {
                return Challenge();
            }

            var eventItem = await _context.Events
                .FirstOrDefaultAsync(item =>
                    item.Id == id &&
                    item.OrganizerId == organizer.Id);

            if (eventItem is null)
            {
                return NotFound();
            }

            if (eventItem.Status == EventStatus.Cancelled)
            {
                TempData["ErrorMessage"] =
                    "A Cancelled Event can no longer be edited.";

                return RedirectToAction(nameof(Manage));
            }

            if (eventItem.Status != EventStatus.Draft &&
                eventItem.Status != EventStatus.Published)
            {
                return NotFound();
            }

            await ValidateCategoryAsync(model);

            if (!ModelState.IsValid)
            {
                await PopulateCategoryOptionsAsync(model);
                return View(model);
            }
            if (eventItem.Status == EventStatus.Published)
            {
                var currentRegistrationCount =
                    await _context.Registrations.CountAsync(registration =>
                        registration.EventId == eventItem.Id);

                if (model.Capacity!.Value < currentRegistrationCount)
                {
                    ModelState.AddModelError(
                        nameof(model.Capacity),
                        $"Capacity cannot be lower than the current registration count ({currentRegistrationCount}).");

                    await PopulateCategoryOptionsAsync(model);

                    return View(model);
                }
            }

            eventItem.Title = model.Title.Trim();
            eventItem.Description = model.Description.Trim();
            eventItem.CategoryId = model.CategoryId!.Value;
            eventItem.Location = model.Location.Trim();
            eventItem.StartDateTime = model.StartDateTime!.Value;
            eventItem.EndDateTime = model.EndDateTime!.Value;
            eventItem.Capacity = model.Capacity!.Value;

            await _context.SaveChangesAsync();

            TempData["StatusMessage"] =
                $"{eventItem.Title} was updated.";

            return RedirectToAction(nameof(Manage));
        }

        // GET: Events/Delete/5
        [HttpGet]
        [Authorize(Roles = RoleNames.Organizer)]
        public async Task<IActionResult> Delete(int id)
        {
            var organizer = await _userManager.GetUserAsync(User);

            if (organizer is null)
            {
                return Challenge();
            }

            var eventItem = await _context.Events
                .AsNoTracking()
                .Include(item => item.Category)
                .FirstOrDefaultAsync(item =>
                    item.Id == id &&
                    item.OrganizerId == organizer.Id &&
                    item.Status == EventStatus.Draft);

            if (eventItem is null)
            {
                return NotFound();
            }

            return View(eventItem);
        }

        // POST: Events/Delete/5
        [HttpPost]
        [Authorize(Roles = RoleNames.Organizer)]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var organizer = await _userManager.GetUserAsync(User);

            if (organizer is null)
            {
                return Challenge();
            }

            var eventItem = await _context.Events
                .FirstOrDefaultAsync(item =>
                    item.Id == id &&
                    item.OrganizerId == organizer.Id);

            if (eventItem is null)
            {
                return NotFound();
            }

            if (eventItem.Status != EventStatus.Draft)
            {
                TempData["ErrorMessage"] =
                    "Only a Draft Event can be permanently deleted.";

                return RedirectToAction(nameof(Manage));
            }
            var registrationCount =
    await _context.Registrations.CountAsync(registration =>
        registration.EventId == eventItem.Id);

            if (registrationCount > 0)
            {
                TempData["ErrorMessage"] =
                    "This Draft Event cannot be deleted while current Registrations exist.";

                return RedirectToAction(nameof(Manage));
            }

            _context.Events.Remove(eventItem);

            await _context.SaveChangesAsync();

            TempData["StatusMessage"] =
                $"{eventItem.Title} was permanently deleted.";

            return RedirectToAction(nameof(Manage));
        }

        private async Task PopulateCategoryOptionsAsync(EventInputModel model)
        {
            var categories = await _context.Categories
                .AsNoTracking()
                .OrderBy(category => category.Name)
                .ToListAsync();

            model.CategoryOptions = categories
                .Select(category =>
                    new SelectListItem(
                        category.Name,
                        category.Id.ToString()))
                .ToList();
        }

        private async Task ValidateCategoryAsync(EventInputModel model)
        {
            if (!model.CategoryId.HasValue ||
                model.CategoryId.Value <= 0)
            {
                return;
            }

            var categoryExists = await _context.Categories
                .AnyAsync(category =>
                    category.Id == model.CategoryId.Value);

            if (!categoryExists)
            {
                ModelState.AddModelError(
                    nameof(model.CategoryId),
                    "Select an existing Category.");
            }
        }

        private bool EventExists(int id)
        {
            return _context.Events.Any(e => e.Id == id);
        }
    }
}