using CampusEvents.Models;
using CampusEvents.Security;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace CampusEvents.Data;

public static class DbInitializer
{
    private const string OrganizerId = "seed-organizer-001";

    public static async Task SeedOrganizerAccountAsync(
        UserManager<ApplicationUser> userManager,
        RoleManager<IdentityRole> roleManager,
        IConfiguration configuration)
    {
        var email = configuration["Organizer:Email"];
        var password = configuration["Organizer:Password"];

        if (string.IsNullOrWhiteSpace(email) && string.IsNullOrWhiteSpace(password))
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            throw new InvalidOperationException(
                "Both Organizer:Email and Organizer:Password must be configured to seed an organizer account.");
        }

        email = email.Trim();

        if (!await roleManager.RoleExistsAsync(RoleNames.Organizer))
        {
            var roleResult = await roleManager.CreateAsync(new IdentityRole(RoleNames.Organizer));
            EnsureSucceeded(roleResult, "create the Organizer role");
        }

        var user = await userManager.FindByEmailAsync(email);
        if (user is null)
        {
            user = new ApplicationUser
            {
                UserName = email,
                Email = email,
                DisplayName = "Campus Events Organizer"
            };

            var createResult = await userManager.CreateAsync(user, password);
            EnsureSucceeded(createResult, "create the configured organizer account");
        }
        else if (!await userManager.HasPasswordAsync(user))
        {
            var passwordResult = await userManager.AddPasswordAsync(user, password);
            EnsureSucceeded(passwordResult, "set the configured organizer account password");
        }

        if (!await userManager.IsInRoleAsync(user, RoleNames.Organizer))
        {
            var addRoleResult = await userManager.AddToRoleAsync(user, RoleNames.Organizer);
            EnsureSucceeded(addRoleResult, "assign the Organizer role");
        }
    }

    public static async Task SeedAsync(ApplicationDbContext context)
    {
        if (await context.Events.AnyAsync())
        {
            return;
        }

        var organizer = new ApplicationUser
        {
            Id = OrganizerId,
            UserName = "campus.events.office@campus.edu",
            Email = "campus.events.office@campus.edu",
            DisplayName = "Campus Events Office"
        };

        var academic = new Category
        {
            Name = "Academic"
        };

        var social = new Category
        {
            Name = "Social"
        };

        var career = new Category
        {
            Name = "Career"
        };

        context.Users.Add(organizer);
        context.Categories.AddRange(academic, social, career);

        await context.SaveChangesAsync();

        var createdAt = DateTime.Now;

        var libraryStart = DateTime.Today.AddDays(3).AddHours(18);
        var careerStart = DateTime.Today.AddDays(5).AddHours(12);
        var draftStart = DateTime.Today.AddDays(7).AddHours(15);
        var cancelledStart = DateTime.Today.AddDays(9).AddHours(20);
        var pastStart = DateTime.Today.AddDays(-10).AddHours(13);
        var workshopStart = DateTime.Today.AddDays(6).AddHours(16);


        var events = new[]
        {
            new Event
            {
                Title = "Library Research Night",
                Description = "An evening workshop on research databases and source evaluation.",
                Location = "Main Library, Room 204",
                StartDateTime = libraryStart,
                EndDateTime = libraryStart.AddHours(2),
                Capacity = 60,
                Status = EventStatus.Published,
                CreatedAt = createdAt,
                CategoryId = academic.Id,
                OrganizerId = organizer.Id
            },
            new Event
            {
                Title = "Career Networking Lunch",
                Description = "Meet local employers and practice short professional introductions.",
                Location = "Student Center Ballroom",
                StartDateTime = careerStart,
                EndDateTime = careerStart.AddHours(2),
                Capacity = 120,
                Status = EventStatus.Published,
                CreatedAt = createdAt,
                CategoryId = career.Id,
                OrganizerId = organizer.Id
            },
            new Event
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
                OrganizerId = organizer.Id
            },
            new Event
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
                OrganizerId = organizer.Id
            },
            new Event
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
                OrganizerId = organizer.Id
            },
            new Event
            {
		Title = "Study Skills Workshop",
		Description = "A practical session on planning, note-taking, and exam preparation.",
		Location = "Learning Commons, Room 110",
		StartDateTime = workshopStart,
		EndDateTime = workshopStart.AddHours(1),
		Capacity = 40,
		Status = EventStatus.Published,
		CreatedAt = createdAt,
		CategoryId = academic.Id,
		OrganizerId = organizer.Id
    }
        };

        context.Events.AddRange(events);

        await context.SaveChangesAsync();
    }

    private static void EnsureSucceeded(IdentityResult result, string operation)
    {
        if (!result.Succeeded)
        {
            var errors = string.Join("; ", result.Errors.Select(error => error.Description));
            throw new InvalidOperationException($"Could not {operation}: {errors}");
        }
    }
}
