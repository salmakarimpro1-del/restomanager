using Microsoft.AspNetCore.Identity;
using RestoManager.Models;

namespace RestoManager.Data;

public static class DbSeeder
{
    // Crée les 4 rôles et un administrateur (identifiants lus dans User Secrets : Seed:AdminEmail / Seed:AdminPassword).
    public static async Task SeedAsync(IServiceProvider sp, IConfiguration config)
    {
        var roleManager = sp.GetRequiredService<RoleManager<IdentityRole>>();
        foreach (var role in Roles.All)
            if (!await roleManager.RoleExistsAsync(role))
                await roleManager.CreateAsync(new IdentityRole(role));

        var email = config["Seed:AdminEmail"];
        var password = config["Seed:AdminPassword"];
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password)) return;

        var userManager = sp.GetRequiredService<UserManager<ApplicationUser>>();
        if (await userManager.FindByEmailAsync(email) is not null) return;

        var admin = new ApplicationUser
        {
            UserName = email, Email = email, EmailConfirmed = true,
            FullName = "Administrateur", IsActive = true
        };
        var result = await userManager.CreateAsync(admin, password);
        if (result.Succeeded) await userManager.AddToRoleAsync(admin, Roles.Admin);
    }
}
