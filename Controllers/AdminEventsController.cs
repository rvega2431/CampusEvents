using CampusEvents.Data;
using CampusEvents.Models;
using CampusEvents.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CampusEvents.Controllers;

[Authorize(Roles = RoleNames.Administrator)]
public class AdminEventsController : Controller
{
    private const int PageSize = 10;
    private readonly ApplicationDbContext _context;

    public AdminEventsController(ApplicationDbContext context)
    {
        _context = context;
    }

    [HttpGet]
    public async Task<IActionResult> Index(int page = 1)
    {
        var query = _context.Events.AsNoTracking();
        var totalCount = await query.CountAsync();
        var totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)PageSize));
        var currentPage = Math.Clamp(page, 1, totalPages);

        var events = await query
            .OrderBy(item => item.StartDateTime)
            .ThenBy(item => item.Id)
            .Skip((currentPage - 1) * PageSize)
            .Take(PageSize)
            .Select(item => new EventRow(
                item.Id,
                item.Title,
                item.Organizer.DisplayName,
                item.Category.Name,
                item.Status,
                item.StartDateTime))
            .ToListAsync();

        return View(new EventsPage(events, currentPage, totalPages));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Cancel(int id, int page = 1)
    {
        var now = DateTime.Now;
        var eventQuery = _context.Events.Where(item => item.Id == id);

        var updated = await eventQuery
            .Where(item => item.Status == EventStatus.Published &&
                           item.StartDateTime > now)
            .ExecuteUpdateAsync(setters =>
                setters.SetProperty(item => item.Status, EventStatus.Cancelled));

        if (updated == 0)
        {
            if (!await eventQuery.AnyAsync())
            {
                return NotFound();
            }

            TempData["ErrorMessage"] = "Only published events that have not started can be cancelled.";
        }
        else
        {
            TempData["StatusMessage"] = "Event cancelled.";
        }

        return RedirectToAction(nameof(Index), new { page });
    }

    public sealed record EventRow(
        int Id,
        string Title,
        string Organizer,
        string Category,
        EventStatus Status,
        DateTime StartsAt);

    public sealed record EventsPage(
        IReadOnlyList<EventRow> Events,
        int Page,
        int TotalPages);
}