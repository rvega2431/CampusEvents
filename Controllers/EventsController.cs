using CampusEvents.Data;
using CampusEvents.Models;
using CampusEvents.Security;
using CampusEvents.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace CampusEvents.Controllers;

public class EventsController : Controller
{
    private const int PublicPageSize = 10;

    private readonly ILogger<EventsController> _logger;
    private readonly ApplicationDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;

    public EventsController(
        ILogger<EventsController> logger,
        ApplicationDbContext context,
        UserManager<ApplicationUser> userManager)
    {
        _logger = logger;
        _context = context;
        _userManager = userManager;
    }

    public async Task<IActionResult> Index(string? search, int? categoryId, int? page)
    {
        _logger.LogInformation("Loading published upcoming events.");

        var now = DateTime.Now;
        var query = _context.Events
            .AsNoTracking()
            .Include(item => item.Category)
            .Where(item => item.Status == EventStatus.Published &&
                           item.StartDateTime > now);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(item =>
                item.Title.Contains(term) || item.Location.Contains(term));
        }

        if (categoryId.HasValue)
        {
            query = query.Where(item => item.CategoryId == categoryId.Value);
        }

        var totalCount = await query.CountAsync();
        var totalPages = (int)Math.Ceiling(totalCount / (double)PublicPageSize);
        var currentPage = Math.Clamp(
            page.GetValueOrDefault(1), 1, Math.Max(1, totalPages));

        var events = await query
            .OrderBy(item => item.StartDateTime)
            .ThenBy(item => item.Id)
            .Skip((currentPage - 1) * PublicPageSize)
            .Take(PublicPageSize)
            .ToListAsync();

        var categories = await _context.Categories
            .AsNoTracking()
            .OrderBy(category => category.Name)
            .ToListAsync();

        return View(new EventSearchViewModel
        {
            Events = events,
            Categories = categories,
            Search = search,
            CategoryId = categoryId,
            CurrentPage = currentPage,
            PageSize = PublicPageSize,
            TotalCount = totalCount,
            TotalPages = totalPages
        });
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id)
    {
        var eventItem = await _context.Events
            .AsNoTracking()
            .Include(item => item.Category)
            .Include(item => item.Organizer)
            .SingleOrDefaultAsync(item => item.Id == id &&
                (item.Status == EventStatus.Published ||
                 item.Status == EventStatus.Cancelled));

        if (eventItem is null)
        {
            return EventNotFound();
        }

        return View(eventItem);
    }

    [HttpGet]
    [Authorize(Roles = RoleNames.Organizer)]
    public async Task<IActionResult> Manage()
    {
        var organizerId = _userManager.GetUserId(User);
        if (organizerId is null)
        {
            return Challenge();
        }

        var events = await OwnedEvents(organizerId)
            .AsNoTracking()
            .Include(item => item.Category)
            .OrderBy(item => item.StartDateTime)
            .ThenBy(item => item.Id)
            .ToListAsync();

        return View(events);
    }

    [HttpGet]
    [Authorize(Roles = RoleNames.Organizer)]
    public async Task<IActionResult> Create()
    {
        var model = new EventInputModel();
        await PopulateCategoryOptionsAsync(model);
        return View(model);
    }

    [HttpPost]
    [Authorize(Roles = RoleNames.Organizer)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(EventInputModel model)
    {
        var organizerId = _userManager.GetUserId(User);
        if (organizerId is null)
        {
            return Challenge();
        }

        await ValidateCategoryAsync(model);
        if (!ModelState.IsValid)
        {
            await PopulateCategoryOptionsAsync(model);
            return View(model);
        }

        var eventItem = new Event
        {
            OrganizerId = organizerId,
            Status = EventStatus.Draft,
            CreatedAt = DateTime.Now,
            Title = model.Title.Trim(),
            Description = model.Description.Trim(),
            Location = model.Location.Trim(),
            CategoryId = model.CategoryId!.Value,
            StartDateTime = model.StartDateTime!.Value,
            EndDateTime = model.EndDateTime!.Value,
            Capacity = model.Capacity!.Value
        };

        _context.Events.Add(eventItem);
        await _context.SaveChangesAsync();

        TempData["StatusMessage"] = "Draft saved.";
        return RedirectToAction(nameof(Manage));
    }

    [HttpGet]
    [Authorize(Roles = RoleNames.Organizer)]
    public async Task<IActionResult> Edit(int id)
    {
        var organizerId = _userManager.GetUserId(User);
        if (organizerId is null)
        {
            return Challenge();
        }

        var eventItem = await EditableEvents(organizerId)
            .AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == id);

        if (eventItem is null)
        {
            return EventNotFound();
        }

        var model = new EventInputModel
        {
            Title = eventItem.Title,
            Description = eventItem.Description,
            Location = eventItem.Location,
            CategoryId = eventItem.CategoryId,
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
        var organizerId = _userManager.GetUserId(User);
        if (organizerId is null)
        {
            return Challenge();
        }

        var editableEvent = EditableEvents(organizerId).Where(item => item.Id == id);
        await using var transaction = await _context.Database.BeginTransactionAsync();

        var lockedEvent = await _context.Events
            .FromSqlInterpolated($"""
                SELECT * FROM [Events] WITH (UPDLOCK, HOLDLOCK)
                WHERE [Id] = {id} AND [OrganizerId] = {organizerId}
                """)
            .AsNoTracking()
            .SingleOrDefaultAsync();

        if (lockedEvent is null ||
            (lockedEvent.Status != EventStatus.Draft &&
             lockedEvent.Status != EventStatus.Published))
        {
            return EventNotFound();
        }

        await ValidateCategoryAsync(model);
        if (!ModelState.IsValid)
        {
            await PopulateCategoryOptionsAsync(model);
            return View(model);
        }

        var registrationCount = await _context.Registrations
            .CountAsync(item => item.EventId == id);

        if (model.Capacity!.Value < registrationCount)
        {
            ModelState.AddModelError(
                nameof(EventInputModel.Capacity),
                $"Capacity cannot be lower than the current registration count ({registrationCount}).");

            await PopulateCategoryOptionsAsync(model);
            return View(model);
        }

        var updated = await editableEvent.ExecuteUpdateAsync(setters => setters
            .SetProperty(item => item.Title, model.Title.Trim())
            .SetProperty(item => item.Description, model.Description.Trim())
            .SetProperty(item => item.Location, model.Location.Trim())
            .SetProperty(item => item.CategoryId, model.CategoryId!.Value)
            .SetProperty(item => item.StartDateTime, model.StartDateTime!.Value)
            .SetProperty(item => item.EndDateTime, model.EndDateTime!.Value)
            .SetProperty(item => item.Capacity, model.Capacity!.Value));

        if (updated == 0)
        {
            return EventNotFound();
        }

        await transaction.CommitAsync();

        TempData["StatusMessage"] = "Changes saved.";
        return RedirectToAction(nameof(Manage));
    }

    [HttpPost]
    [Authorize(Roles = RoleNames.Organizer)]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> Publish(int id)
    {
        return ChangeStatusAsync(id, EventStatus.Draft, EventStatus.Published);
    }

    [HttpPost]
    [Authorize(Roles = RoleNames.Organizer)]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> Cancel(int id)
    {
        return ChangeStatusAsync(id, EventStatus.Published, EventStatus.Cancelled);
    }

    [HttpGet]
    [Authorize(Roles = RoleNames.Organizer)]
    public async Task<IActionResult> Delete(int id)
    {
        var organizerId = _userManager.GetUserId(User);
        if (organizerId is null)
        {
            return Challenge();
        }

        var eventItem = await OwnedEvents(organizerId)
            .AsNoTracking()
            .SingleOrDefaultAsync(item =>
                item.Id == id && item.Status == EventStatus.Draft);

        if (eventItem is null)
        {
            return EventNotFound();
        }

        return View(eventItem);
    }

    [HttpPost]
    [Authorize(Roles = RoleNames.Organizer)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var organizerId = _userManager.GetUserId(User);
        if (organizerId is null)
        {
            return Challenge();
        }

        var deleted = await OwnedEvents(organizerId)
            .Where(item => item.Id == id && item.Status == EventStatus.Draft)
            .ExecuteDeleteAsync();

        if (deleted == 0)
        {
            return EventNotFound();
        }

        TempData["StatusMessage"] = "Draft deleted.";
        return RedirectToAction(nameof(Manage));
    }

    private async Task<IActionResult> ChangeStatusAsync(
        int id, EventStatus currentStatus, EventStatus nextStatus)
    {
        var organizerId = _userManager.GetUserId(User);
        if (organizerId is null)
        {
            return Challenge();
        }

        var ownedEvent = OwnedEvents(organizerId).Where(item => item.Id == id);
        var now = DateTime.Now;
        var updated = await ownedEvent
            .Where(item => item.Status == currentStatus && item.StartDateTime > now)
            .ExecuteUpdateAsync(setters => setters.SetProperty(item => item.Status, nextStatus));

        if (updated == 0)
        {
            if (!await ownedEvent.AnyAsync())
            {
                return EventNotFound();
            }

            TempData["ErrorMessage"] =
                "This action is unavailable for the current status or start time.";
        }
        else
        {
            TempData["StatusMessage"] = $"Event {nextStatus.ToString().ToLowerInvariant()}.";
        }

        return RedirectToAction(nameof(Manage));
    }

    private IQueryable<Event> OwnedEvents(string organizerId)
    {
        return _context.Events.Where(item => item.OrganizerId == organizerId);
    }

    private IQueryable<Event> EditableEvents(string organizerId)
    {
        return OwnedEvents(organizerId).Where(item =>
            item.Status == EventStatus.Draft || item.Status == EventStatus.Published);
    }

    private async Task PopulateCategoryOptionsAsync(EventInputModel model)
    {
        var categories = await _context.Categories
            .AsNoTracking()
            .OrderBy(category => category.Name)
            .ToListAsync();

        model.CategoryOptions = categories
            .Select(category => new SelectListItem(category.Name, category.Id.ToString()))
            .ToList();
    }

    private async Task ValidateCategoryAsync(EventInputModel model)
    {
        if (model.CategoryId is int categoryId && categoryId > 0 &&
            !await _context.Categories.AnyAsync(category => category.Id == categoryId))
        {
            ModelState.AddModelError(
                nameof(EventInputModel.CategoryId), "Select an existing category.");
        }
    }

    private IActionResult EventNotFound()
    {
        Response.StatusCode = StatusCodes.Status404NotFound;
        return View("EventNotFound");
    }
}