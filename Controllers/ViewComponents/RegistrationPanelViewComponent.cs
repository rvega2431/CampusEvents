using System.Security.Claims;
using CampusEvents.Data;
using CampusEvents.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CampusEvents.ViewComponents;

public class RegistrationPanelViewComponent : ViewComponent
{
    private readonly ApplicationDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;

    public RegistrationPanelViewComponent(
        ApplicationDbContext context,
        UserManager<ApplicationUser> userManager)
    {
        _context = context;
        _userManager = userManager;
    }

    public async Task<IViewComponentResult> InvokeAsync(Event eventItem)
    {
        var userId = _userManager.GetUserId((ClaimsPrincipal)User);
        var registrations = _context.Registrations
            .Where(item => item.EventId == eventItem.Id);

        var count = await registrations.CountAsync();
        var alreadyRegistered = userId is not null &&
            await registrations.AnyAsync(item => item.UserId == userId);

        return View(new RegistrationPanelModel(
            eventItem.Id,
            count,
            Math.Max(0, eventItem.Capacity - count),
            eventItem.Status == EventStatus.Published &&
                eventItem.StartDateTime > DateTime.Now,
            userId is not null,
            alreadyRegistered));
    }

    public record RegistrationPanelModel(
        int EventId,
        int RegistrationCount,
        int PlacesAvailable,
        bool IsOpen,
        bool IsSignedIn,
        bool AlreadyRegistered);
}