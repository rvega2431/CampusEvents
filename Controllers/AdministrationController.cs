using CampusEvents.Data;
using CampusEvents.Models;
using CampusEvents.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CampusEvents.Controllers;

[Authorize(Roles = RoleNames.Administrator)]
public class AdministrationController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;

    public AdministrationController(
        ApplicationDbContext context,
        UserManager<ApplicationUser> userManager)
    {
        _context = context;
        _userManager = userManager;
    }

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var accounts = await _userManager.Users
            .AsNoTracking()
            .OrderBy(user => user.DisplayName)
            .ThenBy(user => user.Id)
            .Select(user => new { user.Id, user.DisplayName, user.Email })
            .ToListAsync();

        var organizers = await _userManager.GetUsersInRoleAsync(RoleNames.Organizer);
        var organizerIds = organizers.Select(user => user.Id).ToHashSet();

        var users = accounts
            .Select(user => new UserRow(
                user.Id, user.DisplayName, user.Email, organizerIds.Contains(user.Id)))
            .ToList();

        var categories = await _context.Categories
            .AsNoTracking()
            .OrderBy(category => category.Name)
            .Select(category => new CategoryRow(
                category.Id, category.Name, category.Events.Any()))
            .ToListAsync();

        return View(new AdministrationPage(users, categories));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetOrganizer(string id, bool grant)
    {
        var user = await _userManager.FindByIdAsync(id);

        if (user is null)
        {
            return NotFound();
        }

        var isOrganizer = await _userManager.IsInRoleAsync(user, RoleNames.Organizer);

        if (grant != isOrganizer)
        {
            var result = grant
                ? await _userManager.AddToRoleAsync(user, RoleNames.Organizer)
                : await _userManager.RemoveFromRoleAsync(user, RoleNames.Organizer);

            if (!result.Succeeded)
            {
                TempData["ErrorMessage"] = string.Join(
                    " ", result.Errors.Select(error => error.Description));
                return RedirectToAction(nameof(Index));
            }

            var stampResult = await _userManager.UpdateSecurityStampAsync(user);
            if (!stampResult.Succeeded)
            {
                TempData["ErrorMessage"] =
                    "Membership changed, but the session could not be refreshed. Sign in again.";
                return RedirectToAction(nameof(Index));
            }
        }

        TempData["StatusMessage"] = grant ? "Organizer role granted." : "Organizer role removed.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveCategory(int? id, string? name)
    {
        var categoryName = name?.Trim();

        if (string.IsNullOrWhiteSpace(categoryName) || categoryName.Length > 100)
        {
            TempData["ErrorMessage"] = "Enter a category name between 1 and 100 characters.";
            return RedirectToAction(nameof(Index));
        }

        await using var transaction = await _context.Database
            .BeginTransactionAsync(System.Data.IsolationLevel.Serializable);

        var normalizedName = categoryName.ToUpperInvariant();
        var duplicate = await _context.Categories.AnyAsync(category =>
            (id == null || category.Id != id.Value) &&
            category.Name.ToUpper() == normalizedName);

        if (duplicate)
        {
            TempData["ErrorMessage"] = "A category with that name already exists.";
            return RedirectToAction(nameof(Index));
        }

        if (id is int categoryId)
        {
            var category = await _context.Categories.FindAsync(categoryId);

            if (category is null)
            {
                return NotFound();
            }

            category.Name = categoryName;
        }
        else
        {
            _context.Categories.Add(new Category { Name = categoryName });
        }

        await _context.SaveChangesAsync();
        await transaction.CommitAsync();

        TempData["StatusMessage"] = id.HasValue ? "Category updated." : "Category created.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteCategory(int id)
    {
        var category = await _context.Categories.FindAsync(id);

        if (category is null)
        {
            return NotFound();
        }

        if (await _context.Events.AnyAsync(item => item.CategoryId == id))
        {
            TempData["ErrorMessage"] = "This category is in use and cannot be deleted.";
            return RedirectToAction(nameof(Index));
        }

        _context.Categories.Remove(category);

        try
        {
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateException exception)
            when (exception.InnerException is Microsoft.Data.SqlClient.SqlException { Number: 547 })
        {
            TempData["ErrorMessage"] = "This category is in use and cannot be deleted.";
            return RedirectToAction(nameof(Index));
        }

        TempData["StatusMessage"] = "Category deleted.";
        return RedirectToAction(nameof(Index));
    }

    public sealed record UserRow(
        string Id, string DisplayName, string? Email, bool IsOrganizer);

    public sealed record CategoryRow(int Id, string Name, bool InUse);

    public sealed record AdministrationPage(
        IReadOnlyList<UserRow> Users,
        IReadOnlyList<CategoryRow> Categories);
}