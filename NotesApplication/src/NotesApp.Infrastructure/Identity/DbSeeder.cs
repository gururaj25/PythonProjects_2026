using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NotesApp.Domain.Entities;
using NotesApp.Infrastructure.Persistence;

namespace NotesApp.Infrastructure.Identity;

/// <summary>
/// Seeds roles, an administrator, and (optionally) demo data.
/// Development credentials are documented in README and used ONLY outside
/// Production unless an admin password is explicitly configured.
/// </summary>
public static class DbSeeder
{
    public static readonly string[] Roles = { "Administrator", "User" };

    public static async Task SeedAsync(IServiceProvider services, IConfiguration config,
        ILogger logger, bool isDevelopment, CancellationToken ct = default)
    {
        var roleManager = services.GetRequiredService<RoleManager<IdentityRole>>();
        var userManager = services.GetRequiredService<UserManager<ApplicationUser>>();
        var context = services.GetRequiredService<ApplicationDbContext>();

        foreach (var role in Roles)
            if (!await roleManager.RoleExistsAsync(role))
                await roleManager.CreateAsync(new IdentityRole(role));

        // ---- Administrator ----
        var adminPassword = config["Seed:AdminPassword"];
        if (string.IsNullOrWhiteSpace(adminPassword) && isDevelopment)
            adminPassword = "Admin123!"; // development default ONLY

        if (!string.IsNullOrWhiteSpace(adminPassword))
        {
            const string adminUserName = "admin";
            var admin = await userManager.FindByNameAsync(adminUserName);
            if (admin is null)
            {
                admin = new ApplicationUser
                {
                    UserName = adminUserName,
                    Email = config["Seed:AdminEmail"] ?? "admin@notesapp.local",
                    DisplayName = "Administrator",
                    EmailConfirmed = true
                };
                var result = await userManager.CreateAsync(admin, adminPassword);
                if (result.Succeeded)
                    await userManager.AddToRoleAsync(admin, "Administrator");
                else
                    logger.LogWarning("Admin seeding failed: {Errors}",
                        string.Join("; ", result.Errors.Select(e => e.Description)));
            }
        }

        // ---- Demo data (Development / explicitly enabled only) ----
        var seedDemo = isDevelopment || config.GetValue<bool>("Seed:DevelopmentData");
        if (!seedDemo) return;

        var demo = await userManager.FindByNameAsync("demo");
        if (demo is not null) return;

        demo = new ApplicationUser
        {
            UserName = "demo",
            Email = "demo@notesapp.local",
            DisplayName = "Demo User",
            EmailConfirmed = true
        };
        var demoResult = await userManager.CreateAsync(demo, "User123!");
        if (!demoResult.Succeeded)
        {
            logger.LogWarning("Demo user seeding failed: {Errors}",
                string.Join("; ", demoResult.Errors.Select(e => e.Description)));
            return;
        }
        await userManager.AddToRoleAsync(demo, "User");

        var scripture = new Category { UserId = demo.Id, Name = "Scripture", Description = "Study notes from sacred texts" };
        var programming = new Category { UserId = demo.Id, Name = "Programming", Description = "Software development notes" };
        var work = new Category { UserId = demo.Id, Name = "Work" };
        context.Categories.AddRange(scripture, programming, work);

        var tagKrishna = new Tag { UserId = demo.Id, Name = "krishna" };
        var tagBhakti = new Tag { UserId = demo.Id, Name = "bhakti" };
        var tagDotnet = new Tag { UserId = demo.Id, Name = "dotnet" };
        var tagArchitecture = new Tag { UserId = demo.Id, Name = "architecture" };
        context.Tags.AddRange(tagKrishna, tagBhakti, tagDotnet, tagArchitecture);

        context.Notes.AddRange(
            new Note
            {
                UserId = demo.Id, Title = "Bhagavad Gita Notes", Category = scripture,
                Content = "Chapter 2: The soul is eternal and can never be slain.\n\nKey points:\n- Do your duty without attachment to results\n- Equanimity in success and failure\n\nVerse 2.47: Your right is to action alone, never to its fruits.",
                IsPinned = true,
                NoteTags = { new NoteTag { Tag = tagKrishna }, new NoteTag { Tag = tagBhakti } }
            },
            new Note
            {
                UserId = demo.Id, Title = "ASP.NET Architecture Notes", Category = programming,
                Content = "Clean architecture layers:\n\nPresentation (Razor Pages)\n-> Application services\n-> Domain entities\n-> Infrastructure (EF Core)\n\nKeep controllers thin; business rules live in services.",
                NoteTags = { new NoteTag { Tag = tagDotnet }, new NoteTag { Tag = tagArchitecture } }
            },
            new Note
            {
                UserId = demo.Id, Title = "Python Tips", Category = programming,
                Content = "- Prefer comprehension over loops for simple transforms\n- Use dataclasses for plain data carriers\n- virtualenv + pip-tools for dependency locking"
            },
            new Note
            {
                UserId = demo.Id, Title = "Meeting Notes — Sprint Planning", Category = work,
                Content = "Attendees: team\n\n1. Reviewed backlog priorities\n2. Agreed on sprint goal\n3. Action items logged in tracker",
                IsArchived = true
            });

        await context.SaveChangesAsync(ct);
        logger.LogInformation("Development seed data created (user 'demo').");
    }
}
