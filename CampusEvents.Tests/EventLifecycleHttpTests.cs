using System.Net;
using System.Text.RegularExpressions;
using CampusEvents.Data;
using CampusEvents.Models;
using CampusEvents.Security;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace CampusEvents.Tests;

public sealed class EventLifecycleHttpTests
{
    [Fact]
    public async Task PublishAndCancel_UpdatePersistenceAndPublicDiscovery()
    {
        await using var app = await TestApplication.CreateAsync();
        using var organizer = app.CreateClient();
        using var visitor = app.CreateClient();
        var eventId = app.DraftEventId;
        await app.SignInAsync(organizer, TestApplication.OrganizerEmail);

        var query = "/Events?search=Lifecycle+Forum";
        var before = await visitor.GetAsync(query);
        Assert.DoesNotContain("event-card-title", await before.Content.ReadAsStringAsync());

        var publish = await app.CommandAsync(organizer, $"/Events/Publish/{eventId}");
        Assert.Equal("/Events/Manage", publish.Headers.Location?.OriginalString);
        Assert.Equal(EventStatus.Published, await app.ReadStatusAsync(eventId));
        var publishedCatalog = await (await visitor.GetAsync(query)).Content.ReadAsStringAsync();
        Assert.Contains("event-card-title", publishedCatalog);
        Assert.Contains("Lifecycle Forum", publishedCatalog);

        var cancel = await app.CommandAsync(organizer, $"/Events/Cancel/{eventId}");
        Assert.Equal("/Events/Manage", cancel.Headers.Location?.OriginalString);
        Assert.Equal(EventStatus.Cancelled, await app.ReadStatusAsync(eventId));
        Assert.DoesNotContain("event-card-title", await (await visitor.GetAsync(query)).Content.ReadAsStringAsync());

        var details = await visitor.GetAsync($"/Events/Details/{eventId}");
        Assert.Equal(HttpStatusCode.OK, details.StatusCode);
        Assert.Contains("This Event has been cancelled", await details.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Publish_AtStartTimeIsRefusedWithoutMutation()
    {
        await using var app = await TestApplication.CreateAsync();
        var eventId = await app.CreateEventAsync(EventStatus.Draft, TestApplication.Now);
        using var organizer = app.CreateClient();
        await app.SignInAsync(organizer, TestApplication.OrganizerEmail);

        var response = await app.CommandAsync(organizer, $"/Events/Publish/{eventId}");

        Assert.Equal("/Events/Manage", response.Headers.Location?.OriginalString);
        Assert.Equal(EventStatus.Draft, await app.ReadStatusAsync(eventId));
        var manage = await organizer.GetAsync("/Events/Manage");
        Assert.Contains("error-message", await manage.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData(EventStatus.Published)]
    [InlineData(EventStatus.Cancelled)]
    public async Task Publish_RefusesNonDraftStates(EventStatus status)
    {
        await using var app = await TestApplication.CreateAsync();
        var eventId = await app.CreateEventAsync(status, TestApplication.Now.AddHours(2));
        using var organizer = app.CreateClient();
        await app.SignInAsync(organizer, TestApplication.OrganizerEmail);

        var response = await app.CommandAsync(organizer, $"/Events/Publish/{eventId}");

        Assert.Equal("/Events/Manage", response.Headers.Location?.OriginalString);
        Assert.Equal(status, await app.ReadStatusAsync(eventId));
    }

    [Theory]
    [InlineData(EventStatus.Draft, 2)]
    [InlineData(EventStatus.Published, 0)]
    [InlineData(EventStatus.Published, -1)]
    [InlineData(EventStatus.Cancelled, 2)]
    public async Task Cancel_RefusesIneligibleStateOrStart(EventStatus status, int hoursFromNow)
    {
        await using var app = await TestApplication.CreateAsync();
        var eventId = await app.CreateEventAsync(status, TestApplication.Now.AddHours(hoursFromNow));
        using var organizer = app.CreateClient();
        await app.SignInAsync(organizer, TestApplication.OrganizerEmail);

        var response = await app.CommandAsync(organizer, $"/Events/Cancel/{eventId}");

        Assert.Equal("/Events/Manage", response.Headers.Location?.OriginalString);
        Assert.Equal(status, await app.ReadStatusAsync(eventId));
    }

    [Theory]
    [InlineData("Publish", EventStatus.Draft)]
    [InlineData("Cancel", EventStatus.Published)]
    public async Task ForeignOrganizerCannotChangeAnotherOrganizersEvent(string action, EventStatus status)
    {
        await using var app = await TestApplication.CreateAsync();
        var eventId = await app.CreateEventAsync(
            status,
            TestApplication.Now.AddHours(2),
            ownedByOtherOrganizer: true);
        using var organizer = app.CreateClient();
        await app.SignInAsync(organizer, TestApplication.OrganizerEmail);

        var response = await app.CommandAsync(organizer, $"/Events/{action}/{eventId}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(status, await app.ReadStatusAsync(eventId));
    }

    [Theory]
    [InlineData(EventStatus.Published, false)]
    [InlineData(EventStatus.Cancelled, false)]
    [InlineData(EventStatus.Draft, true)]
    public async Task Delete_OnlyAllowsOwnedDrafts(EventStatus status, bool foreign)
    {
        await using var app = await TestApplication.CreateAsync();
        var eventId = await app.CreateEventAsync(
            status,
            TestApplication.Now.AddHours(2),
            foreign);
        using var organizer = app.CreateClient();
        await app.SignInAsync(organizer, TestApplication.OrganizerEmail);

        var confirmation = await organizer.GetAsync($"/Events/Delete/{eventId}");
        Assert.Equal(HttpStatusCode.NotFound, confirmation.StatusCode);

        var response = await app.CommandAsync(organizer, $"/Events/DeleteConfirmed/{eventId}");
        if (foreign)
        {
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        }
        else
        {
            Assert.Equal("/Events/Manage", response.Headers.Location?.OriginalString);
        }

        Assert.True(await app.EventExistsAsync(eventId));
    }

    [Fact]
    public async Task DeleteConfirmationIsReadOnlyAndPostDeletesDraft()
    {
        await using var app = await TestApplication.CreateAsync();
        using var organizer = app.CreateClient();
        await app.SignInAsync(organizer, TestApplication.OrganizerEmail);

        var confirmation = await organizer.GetAsync($"/Events/Delete/{app.DraftEventId}");
        Assert.Equal(HttpStatusCode.OK, confirmation.StatusCode);
        Assert.Contains("Permanently Delete Draft", await confirmation.Content.ReadAsStringAsync());
        Assert.Equal(EventStatus.Draft, await app.ReadStatusAsync(app.DraftEventId));

        var safeGet = await organizer.GetAsync($"/Events/DeleteConfirmed/{app.DraftEventId}");
        Assert.Equal(HttpStatusCode.MethodNotAllowed, safeGet.StatusCode);

        var delete = await app.SubmitFormAsync(
            organizer,
            $"/Events/DeleteConfirmed/{app.DraftEventId}",
            new Dictionary<string, string>());
        Assert.Equal("/Events/Manage", delete.Headers.Location?.OriginalString);
        Assert.False(await app.EventExistsAsync(app.DraftEventId));
    }

    [Fact]
    public async Task PublishedEditPreservesServerManagedFieldsAndCancelledEditIsRefused()
    {
        await using var app = await TestApplication.CreateAsync();
        var publishedId = await app.CreateEventAsync(EventStatus.Published, TestApplication.Now.AddHours(2));
        var cancelledId = await app.CreateEventAsync(EventStatus.Cancelled, TestApplication.Now.AddHours(3));
        using var organizer = app.CreateClient();
        await app.SignInAsync(organizer, TestApplication.OrganizerEmail);

        var editPage = await organizer.GetAsync($"/Events/Edit/{publishedId}");
        var token = TestApplication.ReadAntiforgeryToken(await editPage.Content.ReadAsStringAsync());
        var fields = new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token,
            ["Title"] = "Updated Published Forum",
            ["Description"] = "Updated description",
            ["CategoryId"] = app.CategoryId.ToString(),
            ["Location"] = "New Hall",
            ["StartDateTime"] = TestApplication.Now.AddHours(4).ToString("yyyy-MM-ddTHH:mm"),
            ["EndDateTime"] = TestApplication.Now.AddHours(6).ToString("yyyy-MM-ddTHH:mm"),
            ["Capacity"] = "55",
            ["OrganizerId"] = app.OtherOrganizerId,
            ["Status"] = nameof(EventStatus.Cancelled),
            ["CreatedAt"] = "2000-01-01T00:00:00"
        };

        var update = await organizer.PostAsync($"/Events/Edit/{publishedId}", new FormUrlEncodedContent(fields));
        Assert.Equal("/Events/Manage", update.Headers.Location?.OriginalString);

        var saved = await app.ReadEventAsync(publishedId);
        Assert.Equal("Updated Published Forum", saved.Title);
        Assert.Equal("Updated description", saved.Description);
        Assert.Equal("New Hall", saved.Location);
        Assert.Equal(EventStatus.Published, saved.Status);
        Assert.Equal(app.OrganizerId, saved.OrganizerId);
        Assert.Equal(TestApplication.Now, saved.CreatedAt);

        var invalidToken = TestApplication.ReadAntiforgeryToken(
            await (await organizer.GetAsync($"/Events/Edit/{publishedId}")).Content.ReadAsStringAsync());
        fields["__RequestVerificationToken"] = invalidToken;
        fields["CategoryId"] = "999999";
        fields["Title"] = "Invalid Update";
        var invalidUpdate = await organizer.PostAsync(
            $"/Events/Edit/{publishedId}",
            new FormUrlEncodedContent(fields));
        Assert.Equal(HttpStatusCode.OK, invalidUpdate.StatusCode);
        Assert.Equal(
            TestApplication.EventFields(saved),
            TestApplication.EventFields(await app.ReadEventAsync(publishedId)));

        var cancelledGet = await organizer.GetAsync($"/Events/Edit/{cancelledId}");
        Assert.Equal("/Events/Manage", cancelledGet.Headers.Location?.OriginalString);
        var cancelledPost = await app.SubmitFormAsync(
            organizer,
            $"/Events/Edit/{cancelledId}",
            new Dictionary<string, string>
            {
                ["Title"] = "Rejected Cancelled Edit",
                ["Description"] = "Must not change",
                ["CategoryId"] = app.CategoryId.ToString(),
                ["Location"] = "Nowhere",
                ["StartDateTime"] = TestApplication.Now.AddHours(4).ToString("yyyy-MM-ddTHH:mm"),
                ["EndDateTime"] = TestApplication.Now.AddHours(6).ToString("yyyy-MM-ddTHH:mm"),
                ["Capacity"] = "55"
            });
        Assert.Equal("/Events/Manage", cancelledPost.Headers.Location?.OriginalString);
        Assert.Equal(EventStatus.Cancelled, await app.ReadStatusAsync(cancelledId));
    }

    [Fact]
    public async Task LifecyclePostWithoutAntiforgeryTokenDoesNotMutate()
    {
        await using var app = await TestApplication.CreateAsync();
        using var organizer = app.CreateClient();
        await app.SignInAsync(organizer, TestApplication.OrganizerEmail);

        var response = await organizer.PostAsync(
            $"/Events/Publish/{app.DraftEventId}",
            new FormUrlEncodedContent(new Dictionary<string, string>()));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(EventStatus.Draft, await app.ReadStatusAsync(app.DraftEventId));
    }

    [Fact]
    public async Task LifecyclePostRequiresOrganizerRole()
    {
        await using var app = await TestApplication.CreateAsync();
        using var anonymous = app.CreateClient();
        var anonymousResponse = await anonymous.PostAsync(
            $"/Events/Publish/{app.DraftEventId}",
            new FormUrlEncodedContent(new Dictionary<string, string>()));
        Assert.Equal(HttpStatusCode.Redirect, anonymousResponse.StatusCode);

        using var participant = app.CreateClient();
        var token = await app.SignInAsync(participant, TestApplication.ParticipantEmail);
        var forbidden = await participant.PostAsync(
            $"/Events/Publish/{app.DraftEventId}",
            new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["__RequestVerificationToken"] = token
            }));

        Assert.Equal(HttpStatusCode.Redirect, forbidden.StatusCode);
        Assert.Equal("/Account/Login", forbidden.Headers.Location?.AbsolutePath);
        Assert.Equal(EventStatus.Draft, await app.ReadStatusAsync(app.DraftEventId));
    }
}

internal sealed class TestApplication : IAsyncDisposable
{
    public const string OrganizerEmail = "organizer@example.test";
    public const string OtherOrganizerEmail = "other@example.test";
    public const string ParticipantEmail = "participant@example.test";
    public static readonly DateTime Now = new(2026, 5, 8, 9, 0, 0);

    private readonly SqliteConnection _connection = new("Data Source=:memory:");
    private readonly TestWebApplicationFactory _factory;

    private TestApplication()
    {
        _factory = new TestWebApplicationFactory(_connection);
    }

    public int DraftEventId { get; private set; }

    public int CategoryId { get; private set; }

    public string OrganizerId { get; private set; } = string.Empty;

    public string OtherOrganizerId { get; private set; } = string.Empty;

    public static async Task<TestApplication> CreateAsync()
    {
        var app = new TestApplication();
        await app.InitializeAsync();
        return app;
    }

    public HttpClient CreateClient() =>
        _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });

    public async Task InitializeAsync()
    {
        await _connection.OpenAsync();
        const string connectionEnvironmentVariable = "ConnectionStrings__DefaultConnection";
        var previousConnectionString = Environment.GetEnvironmentVariable(connectionEnvironmentVariable);
        Environment.SetEnvironmentVariable(connectionEnvironmentVariable, "Server=localhost;Database=Unused;User Id=test;Password=test");
        try
        {
            using var client = CreateClient();
        }
        finally
        {
            Environment.SetEnvironmentVariable(connectionEnvironmentVariable, previousConnectionString);
        }

        await using var scope = _factory.Services.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var database = services.GetRequiredService<ApplicationDbContext>();
        await database.Database.EnsureCreatedAsync();

        var roleManager = services.GetRequiredService<RoleManager<IdentityRole>>();
        await roleManager.CreateAsync(new IdentityRole(RoleNames.Organizer));

        var userManager = services.GetRequiredService<UserManager<ApplicationUser>>();
        var organizer = await CreateUserAsync(userManager, OrganizerEmail);
        var otherOrganizer = await CreateUserAsync(userManager, OtherOrganizerEmail);
        await CreateUserAsync(userManager, ParticipantEmail);
        await userManager.AddToRoleAsync(organizer, RoleNames.Organizer);
        await userManager.AddToRoleAsync(otherOrganizer, RoleNames.Organizer);
        OrganizerId = organizer.Id;
        OtherOrganizerId = otherOrganizer.Id;

        var category = new Category { Name = "Engineering" };
        database.Categories.Add(category);
        await database.SaveChangesAsync();
        CategoryId = category.Id;
        DraftEventId = await AddEventAsync(database, organizer.Id, EventStatus.Draft, Now.AddHours(2));
    }

    public async Task<string> SignInAsync(HttpClient client, string email)
    {
        var page = await client.GetAsync("/Account/Login");
        var token = ReadAntiforgeryToken(await page.Content.ReadAsStringAsync());
        var response = await client.PostAsync(
            "/Account/Login",
            new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["__RequestVerificationToken"] = token,
                ["Email"] = email,
                ["Password"] = "TestPassword123!",
                ["RememberMe"] = "false"
            }));

        if (response.StatusCode != HttpStatusCode.Redirect)
        {
            throw new InvalidOperationException($"Test login failed with HTTP {(int)response.StatusCode}.");
        }

        return token;
    }

    public async Task<HttpResponseMessage> CommandAsync(HttpClient client, string path) =>
        await SubmitFormAsync(client, path, new Dictionary<string, string>());

    public async Task<HttpResponseMessage> SubmitFormAsync(
        HttpClient client,
        string path,
        Dictionary<string, string> fields)
    {
        var tokenPage = await client.GetAsync("/Events/Create");
        fields["__RequestVerificationToken"] = ReadAntiforgeryToken(await tokenPage.Content.ReadAsStringAsync());
        return await client.PostAsync(path, new FormUrlEncodedContent(fields));
    }

    public async Task<int> CreateEventAsync(EventStatus status, DateTime start, bool ownedByOtherOrganizer = false)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await AddEventAsync(
            database,
            ownedByOtherOrganizer ? OtherOrganizerId : OrganizerId,
            status,
            start);
    }

    public async Task<EventStatus> ReadStatusAsync(int id) =>
        (await ReadEventAsync(id)).Status;

    public async Task<Event> ReadEventAsync(int id)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await database.Events.AsNoTracking().SingleAsync(item => item.Id == id);
    }

    public async Task<bool> EventExistsAsync(int id)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await database.Events.AnyAsync(item => item.Id == id);
    }

    public async ValueTask DisposeAsync()
    {
        await _factory.DisposeAsync();
        await _connection.DisposeAsync();
    }

    public static string ReadAntiforgeryToken(string html)
    {
        var input = Regex.Match(html, "<input[^>]*name=\"__RequestVerificationToken\"[^>]*>");
        if (!input.Success)
        {
            throw new InvalidOperationException("The response did not contain an antiforgery token.");
        }

        var value = Regex.Match(input.Value, "value=\"([^\"]+)\"");
        return value.Success
            ? WebUtility.HtmlDecode(value.Groups[1].Value)
            : throw new InvalidOperationException("The antiforgery input did not contain a token value.");
    }

    public static IReadOnlyList<object?> EventFields(Event eventItem) =>
    [
        eventItem.Title,
        eventItem.Description,
        eventItem.Location,
        eventItem.StartDateTime,
        eventItem.EndDateTime,
        eventItem.Capacity,
        eventItem.Status,
        eventItem.CreatedAt,
        eventItem.CategoryId,
        eventItem.OrganizerId
    ];

    private async Task<ApplicationUser> CreateUserAsync(
        UserManager<ApplicationUser> userManager,
        string email)
    {
        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            DisplayName = email
        };
        var result = await userManager.CreateAsync(user, "TestPassword123!");
        if (!result.Succeeded)
        {
            throw new InvalidOperationException(
                $"Could not create test user: {string.Join(", ", result.Errors.Select(error => error.Description))}");
        }

        return user;
    }

    private async Task<int> AddEventAsync(
        ApplicationDbContext database,
        string organizerId,
        EventStatus status,
        DateTime start)
    {
        var eventItem = new Event
        {
            Title = status == EventStatus.Draft ? "Lifecycle Forum" : $"Test {status} Event",
            Description = "A test event",
            Location = "Engineering Hall",
            StartDateTime = start,
            EndDateTime = start.AddHours(2),
            Capacity = 40,
            Status = status,
            CreatedAt = Now,
            CategoryId = CategoryId,
            OrganizerId = organizerId
        };
        database.Events.Add(eventItem);
        await database.SaveChangesAsync();
        return eventItem.Id;
    }

    private sealed class TestWebApplicationFactory(SqliteConnection connection) : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Testing");
            builder.UseContentRoot(Path.GetFullPath(
                Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..")));
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<ApplicationDbContext>();
                services.RemoveAll<DbContextOptions<ApplicationDbContext>>();
                services.RemoveAll<IDbContextOptionsConfiguration<ApplicationDbContext>>();
                services.AddDbContext<ApplicationDbContext>(options => options.UseSqlite(connection));
                services.RemoveAll<TimeProvider>();
                services.AddSingleton<TimeProvider>(new FixedTimeProvider(Now));
            });
        }
    }

    private sealed class FixedTimeProvider(DateTime now) : TimeProvider
    {
        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;

        public override DateTimeOffset GetUtcNow() => new(DateTime.SpecifyKind(now, DateTimeKind.Utc));
    }
}
