using CampusEvents.Models;
using Microsoft.EntityFrameworkCore;

namespace CampusEvents.Data;

public static class DbInitializer
{
    private const string OrganizerId = "seed-organizer-001";

    public static async Task SeedAsync(ApplicationDbContext context)
    {
        var organizer = await context.Users
            .FirstOrDefaultAsync(user => user.Id == OrganizerId);

        if (organizer is null)
        {
            organizer = new ApplicationUser
            {
                Id = OrganizerId,
                DisplayName = "Campus Events Office"
            };

            context.Users.Add(organizer);
        }

        var academic = await GetOrCreateCategoryAsync(
            context, "Academic");

        var social = await GetOrCreateCategoryAsync(
            context, "Social");

        var career = await GetOrCreateCategoryAsync(
            context, "Career");

        await context.SaveChangesAsync();

        // This marker prevents refreshing dates on every startup.
        var testDataExists = await context.Events.AnyAsync(eventItem =>
            eventItem.OrganizerId == OrganizerId &&
            eventItem.Title == "Pagination Test Event 01");

        if (testDataExists)
        {
            return;
        }

        var createdAt = DateTime.Now;

        var libraryStart = DateTime.Today.AddDays(3).AddHours(18);
        var careerStart = DateTime.Today.AddDays(5).AddHours(12);
        var draftStart = DateTime.Today.AddDays(7).AddHours(15);
        var cancelledStart = DateTime.Today.AddDays(9).AddHours(20);
        var pastStart = DateTime.Today.AddDays(-10).AddHours(13);

        await AddOrRefreshPublicEventAsync(
            context,
            "Library Research Night",
            "An evening workshop on research databases and source evaluation.",
            "Main Library, Room 204",
            libraryStart,
            2,
            60,
            academic.Id,
            createdAt);

        await AddOrRefreshPublicEventAsync(
            context,
            "Career Networking Lunch",
            "Meet local employers and practice short professional introductions.",
            "Student Center Ballroom",
            careerStart,
            2,
            120,
            career.Id,
            createdAt);

        await AddEventIfMissingAsync(context, new Event
        {
            Title = "Welcome Mixer Planning Draft",
            Description = "A draft event used to demonstrate that Draft Events are not public.",
            Location = "Student Center Patio",
            StartDateTime = draftStart,
            EndDateTime = draftStart.AddHours(2),
            Capacity = 80,
            Status = EventStatus.Draft,
            CreatedAt = createdAt,
            CategoryId = social.Id,
            OrganizerId = OrganizerId
        });

        await AddEventIfMissingAsync(context, new Event
        {
            Title = "Outdoor Movie Night",
            Description = "A cancelled event retained in the database for lifecycle examples.",
            Location = "Campus Green",
            StartDateTime = cancelledStart,
            EndDateTime = cancelledStart.AddHours(3),
            Capacity = 200,
            Status = EventStatus.Cancelled,
            CreatedAt = createdAt,
            CategoryId = social.Id,
            OrganizerId = OrganizerId
        });

        await AddEventIfMissingAsync(context, new Event
        {
            Title = "Alumni Panel Archive",
            Description = "A past Published event used to demonstrate upcoming-event filtering.",
            Location = "Business Building Auditorium",
            StartDateTime = pastStart,
            EndDateTime = pastStart.AddHours(2),
            Capacity = 100,
            Status = EventStatus.Published,
            CreatedAt = createdAt,
            CategoryId = career.Id,
            OrganizerId = OrganizerId
        });

        // Twelve Academic and twelve Career events allow filtered paging.
        // Social remains without public results for the no-results test.
        for (var number = 1; number <= 24; number++)
        {
            var isAcademic = number % 2 == 1;
            var start = DateTime.Today.AddDays(10 + number).AddHours(14);

            await AddEventIfMissingAsync(context, new Event
            {
                Title = $"Pagination Test Event {number:D2}",
                Description = "A Development event for search, category, and pagination tests.",
                Location = isAcademic
                    ? "Main Library, Room 204"
                    : "Student Center Ballroom",
                StartDateTime = start,
                EndDateTime = start.AddHours(2),
                Capacity = 50,
                Status = EventStatus.Published,
                CreatedAt = createdAt,
                CategoryId = isAcademic ? academic.Id : career.Id,
                OrganizerId = OrganizerId
            });
        }

        await context.SaveChangesAsync();
    }

    private static async Task<Category> GetOrCreateCategoryAsync(
        ApplicationDbContext context,
        string name)
    {
        var category = await context.Categories
            .FirstOrDefaultAsync(item => item.Name == name);

        if (category is null)
        {
            category = new Category
            {
                Name = name
            };

            context.Categories.Add(category);
        }

        return category;
    }

    private static async Task AddOrRefreshPublicEventAsync(
        ApplicationDbContext context,
        string title,
        string description,
        string location,
        DateTime start,
        int durationHours,
        int capacity,
        int categoryId,
        DateTime createdAt)
    {
        var existingEvent = await context.Events
            .FirstOrDefaultAsync(eventItem =>
                eventItem.OrganizerId == OrganizerId &&
                eventItem.Title == title);

        if (existingEvent is null)
        {
            context.Events.Add(new Event
            {
                Title = title,
                Description = description,
                Location = location,
                StartDateTime = start,
                EndDateTime = start.AddHours(durationHours),
                Capacity = capacity,
                Status = EventStatus.Published,
                CreatedAt = createdAt,
                CategoryId = categoryId,
                OrganizerId = OrganizerId
            });

            return;
        }

        if (existingEvent.Status == EventStatus.Published &&
            existingEvent.StartDateTime <= DateTime.Now)
        {
            existingEvent.StartDateTime = start;
            existingEvent.EndDateTime = start.AddHours(durationHours);
        }
    }

    private static async Task AddEventIfMissingAsync(
        ApplicationDbContext context,
        Event eventItem)
    {
        var exists = await context.Events.AnyAsync(existingEvent =>
            existingEvent.OrganizerId == OrganizerId &&
            existingEvent.Title == eventItem.Title);

        if (!exists)
        {
            context.Events.Add(eventItem);
        }
    }
}