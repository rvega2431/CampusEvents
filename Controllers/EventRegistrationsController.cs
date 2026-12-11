using CampusEvents.Data;
using CampusEvents.Models;
using CampusEvents.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CampusEvents.Controllers;

[Authorize(Roles = RoleNames.Organizer)]
public class EventRegistrationsController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;

    public EventRegistrationsController(
        ApplicationDbContext context,
        UserManager<ApplicationUser> userManager)
    {
        _context = context;
        _userManager = userManager;
    }

    [HttpGet]
    public async Task<IActionResult> Index(int id)
    {
        var organizerId = _userManager.GetUserId(User);

        if (organizerId is null)
        {
            return Challenge();
        }

        var canViewOtherOrganizers = User.IsInRole(RoleNames.Administrator);

        var eventItem = await _context.Events
            .AsNoTracking()
            .Where(item => item.Id == id &&
                (item.OrganizerId == organizerId || canViewOtherOrganizers))
            .Select(item => new { item.Id, item.Title, item.Capacity })
            .SingleOrDefaultAsync();

        if (eventItem is null)
        {
            return NotFound();
        }

        var participants = await _context.Registrations
            .AsNoTracking()
            .Where(item => item.EventId == eventItem.Id)
            .OrderBy(item => item.CreatedAt)
            .ThenBy(item => item.Id)
            .Select(item => new ParticipantRow(item.User.DisplayName, item.CreatedAt))
            .ToListAsync();

        return View(new RosterModel(
            eventItem.Title,
            eventItem.Capacity,
            participants));
    }

    public sealed record ParticipantRow(string DisplayName, DateTime RegisteredAt);

    public sealed record RosterModel(
        string EventTitle,
        int Capacity,
        IReadOnlyList<ParticipantRow> Participants);
}