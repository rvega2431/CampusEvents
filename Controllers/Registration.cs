using CampusEvents.Data;
using CampusEvents.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace CampusEvents.Controllers;

[Authorize]
public class RegistrationsController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;

    public RegistrationsController(
        ApplicationDbContext context,
        UserManager<ApplicationUser> userManager)
    {
        _context = context;
        _userManager = userManager;
    }

    [HttpGet]
    public async Task<IActionResult> Mine()
    {
        var userId = _userManager.GetUserId(User);

        if (userId is null)
        {
            return Challenge();
        }

        var registrations = await _context.Registrations
            .AsNoTracking()
            .Include(item => item.Event)
            .Where(item => item.UserId == userId)
            .OrderBy(item => item.Event.StartDateTime)
            .ThenBy(item => item.Id)
            .ToListAsync();

        return View(registrations);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(int id)
    {
        var userId = _userManager.GetUserId(User);

        if (userId is null)
        {
            return Challenge();
        }

        await using var transaction = await _context.Database.BeginTransactionAsync();
        var eventItem = await LockEventAsync(id);
        var now = DateTime.Now;

        if (eventItem is null || eventItem.Status != EventStatus.Published)
        {
            return NotFound();
        }

        if (eventItem.StartDateTime <= now)
        {
            TempData["ErrorMessage"] = "This event has already started.";
            return RedirectToAction("Details", "Events", new { id });
        }

        var registrations = _context.Registrations.Where(item => item.EventId == id);

        if (await registrations.AnyAsync(item => item.UserId == userId))
        {
            TempData["ErrorMessage"] = "You are already registered for this event.";
            return RedirectToAction("Details", "Events", new { id });
        }

        if (await registrations.CountAsync() >= eventItem.Capacity)
        {
            TempData["ErrorMessage"] = "No places are available.";
            return RedirectToAction("Details", "Events", new { id });
        }

        _context.Registrations.Add(new Registration
        {
            UserId = userId,
            EventId = id,
            CreatedAt = now
        });

        try
        {
            await _context.SaveChangesAsync();
            await transaction.CommitAsync();
        }
        catch (DbUpdateException exception)
            when (exception.InnerException is SqlException { Number: 2601 or 2627 })
        {
            await transaction.RollbackAsync();
            TempData["ErrorMessage"] = "You are already registered for this event.";
            return RedirectToAction("Details", "Events", new { id });
        }

        TempData["StatusMessage"] = "Registration saved.";
        return RedirectToAction("Details", "Events", new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Cancel(int id)
    {
        var userId = _userManager.GetUserId(User);

        if (userId is null)
        {
            return Challenge();
        }

        var ownedRegistration = _context.Registrations
            .Where(item => item.Id == id && item.UserId == userId);

        var eventId = await ownedRegistration
            .Select(item => (int?)item.EventId)
            .SingleOrDefaultAsync();

        if (eventId is null)
        {
            return NotFound();
        }

        await using var transaction = await _context.Database.BeginTransactionAsync();
        var eventItem = await LockEventAsync(eventId.Value);

        if (eventItem is null)
        {
            return NotFound();
        }

        if (eventItem.StartDateTime <= DateTime.Now)
        {
            TempData["ErrorMessage"] = "Registration can only be cancelled before the event starts.";
            return RedirectToAction(nameof(Mine));
        }

        if (await ownedRegistration.ExecuteDeleteAsync() == 0)
        {
            return NotFound();
        }

        await transaction.CommitAsync();

        TempData["StatusMessage"] = "Registration cancelled.";
        return RedirectToAction(nameof(Mine));
    }

    private Task<Event?> LockEventAsync(int eventId)
    {
        return _context.Events
            .FromSqlInterpolated($"""
                SELECT * FROM [Events] WITH (UPDLOCK, HOLDLOCK)
                WHERE [Id] = {eventId}
                """)
            .AsNoTracking()
            .SingleOrDefaultAsync();
    }
}