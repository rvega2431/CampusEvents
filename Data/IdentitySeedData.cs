using CampusEvents.Models;
using CampusEvents.Security;
using Microsoft.AspNetCore.Identity;

namespace CampusEvents.Data;

public static class IdentitySeedData
{
    public static async Task SeedAsync(
        IServiceProvider services,
        IConfiguration configuration)
    {
        var userManager = services.GetRequiredService<UserManager<ApplicationUser>>();
        var roleManager = services.GetRequiredService<RoleManager<IdentityRole>>();

        await EnsureAccountAsync(
            userManager, roleManager, configuration,
            RoleNames.Organizer, "seed-organizer-001", "Campus Events Office");

        await EnsureAccountAsync(
            userManager, roleManager, configuration,
            RoleNames.Administrator, "seed-administrator-001", "CEMS Administrator");
    }

    private static async Task EnsureAccountAsync(
        UserManager<ApplicationUser> userManager,
        RoleManager<IdentityRole> roleManager,
        IConfiguration configuration,
        string role,
        string userId,
        string displayName)
    {
        var email = configuration[$"SeedAccounts:{role}:Email"]?.Trim();
        var password = configuration[$"SeedAccounts:{role}:Password"];

        if (!await roleManager.RoleExistsAsync(role))
        {
            EnsureSucceeded(await roleManager.CreateAsync(new IdentityRole(role)));
        }

        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            return;
        }

        var emailOwner = await userManager.FindByEmailAsync(email);
        var nameOwner = await userManager.FindByNameAsync(email);

        if ((emailOwner is not null && emailOwner.Id != userId) ||
            (nameOwner is not null && nameOwner.Id != userId))
        {
            throw new InvalidOperationException(
                $"The configured {role} account conflicts with an existing user.");
        }

        var user = await userManager.FindByIdAsync(userId);

        if (user is null)
        {
            user = new ApplicationUser
            {
                Id = userId,
                UserName = email,
                Email = email,
                DisplayName = displayName
            };

            EnsureSucceeded(await userManager.CreateAsync(user, password));
        }
        else
        {
            user.UserName = email;
            user.Email = email;

            if (string.IsNullOrEmpty(user.SecurityStamp))
            {
                user.SecurityStamp = Guid.NewGuid().ToString();
            }

            EnsureSucceeded(await userManager.UpdateAsync(user));

            if (!await userManager.HasPasswordAsync(user))
            {
                EnsureSucceeded(await userManager.AddPasswordAsync(user, password));
            }
        }

        if (!await userManager.IsInRoleAsync(user, role))
        {
            EnsureSucceeded(await userManager.AddToRoleAsync(user, role));
        }
    }

    private static void EnsureSucceeded(IdentityResult result)
    {
        if (!result.Succeeded)
        {
            var errors = string.Join(", ", result.Errors.Select(error => error.Code));
            throw new InvalidOperationException($"Identity setup failed ({errors}).");
        }
    }
}