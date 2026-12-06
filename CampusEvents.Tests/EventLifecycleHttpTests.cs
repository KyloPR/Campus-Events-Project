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

    [Fact]
    public async Task Register_DuplicateAndCancellation_UpdateAvailabilityAndMyRegistrations()
    {
        await using var app = await TestApplication.CreateAsync();
        var eventId = await app.CreateEventAsync(EventStatus.Published, TestApplication.Now.AddHours(2));
        using var participant = app.CreateClient();
        await app.SignInAsync(participant, TestApplication.ParticipantEmail);

        var details = await participant.GetAsync($"/Events/Details/{eventId}");
        var initialHtml = await details.Content.ReadAsStringAsync();
        Assert.Contains("name=\"__RequestVerificationToken\"", initialHtml);
        Assert.Matches(@"Current registrations</dt>\s*<dd>0</dd>", initialHtml);
        Assert.Matches(@"Remaining capacity</dt>\s*<dd>40</dd>", initialHtml);
        Assert.Contains(">Register</button>", initialHtml);

        var token = TestApplication.ReadAntiforgeryToken(initialHtml);
        var fields = new Dictionary<string, string> { ["__RequestVerificationToken"] = token };
        var register = await participant.PostAsync(
            $"/Registrations/Register/{eventId}",
            new FormUrlEncodedContent(fields));
        Assert.Equal($"/Events/Details/{eventId}", register.Headers.Location?.OriginalString);

        details = await participant.GetAsync($"/Events/Details/{eventId}");
        var registeredHtml = await details.Content.ReadAsStringAsync();
        Assert.Contains("Registration confirmed.", registeredHtml);
        Assert.Matches(@"Current registrations</dt>\s*<dd>1</dd>", registeredHtml);
        Assert.Matches(@"Remaining capacity</dt>\s*<dd>39</dd>", registeredHtml);
        Assert.Contains("You already have a current Registration", registeredHtml);
        Assert.Equal(
            TestApplication.Now,
            await app.RegistrationCreatedAtAsync(TestApplication.ParticipantEmail, eventId));

        token = TestApplication.ReadAntiforgeryToken(registeredHtml);
        var duplicate = await participant.PostAsync(
            $"/Registrations/Register/{eventId}",
            new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["__RequestVerificationToken"] = token
            }));
        Assert.Equal($"/Events/Details/{eventId}", duplicate.Headers.Location?.OriginalString);
        details = await participant.GetAsync($"/Events/Details/{eventId}");
        Assert.Contains("You are already registered for this Event.", await details.Content.ReadAsStringAsync());
        Assert.Equal(1, await app.RegistrationCountAsync(eventId));

        var mine = await participant.GetAsync("/Registrations/Mine");
        var mineHtml = await mine.Content.ReadAsStringAsync();
        Assert.Contains("My Registrations", mineHtml);
        Assert.Contains("Cancel My Registration", mineHtml);
        Assert.Contains("Test Published Event", mineHtml);

        var registrationId = await app.RegistrationIdAsync(
            TestApplication.ParticipantEmail,
            eventId);
        token = TestApplication.ReadAntiforgeryToken(mineHtml);
        var cancel = await participant.PostAsync(
            $"/Registrations/Cancel/{registrationId}",
            new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["__RequestVerificationToken"] = token
            }));
        Assert.Equal("/Registrations/Mine", cancel.Headers.Location?.OriginalString);

        mine = await participant.GetAsync("/Registrations/Mine");
        mineHtml = await mine.Content.ReadAsStringAsync();
        Assert.Contains("Your Registration was cancelled and the place is available again.", mineHtml);
        Assert.Contains("You do not currently have any Event Registrations.", mineHtml);
        details = await participant.GetAsync($"/Events/Details/{eventId}");
        Assert.Matches(@"Current registrations</dt>\s*<dd>0</dd>", await details.Content.ReadAsStringAsync());
        Assert.Equal(0, await app.RegistrationCountAsync(eventId));
    }

    [Fact]
    public async Task Registration_RequiresAuthenticationAndCancellationOwnership()
    {
        await using var app = await TestApplication.CreateAsync();
        var eventId = await app.CreateEventAsync(EventStatus.Published, TestApplication.Now.AddHours(2));
        var registrationId = await app.AddRegistrationAsync(TestApplication.OtherOrganizerEmail, eventId);
        using var anonymous = app.CreateClient();
        var anonymousPost = await anonymous.PostAsync(
            $"/Registrations/Register/{eventId}",
            new FormUrlEncodedContent(new Dictionary<string, string>()));
        Assert.Equal("/Account/Login", anonymousPost.Headers.Location?.AbsolutePath);

        using var participant = app.CreateClient();
        await app.SignInAsync(participant, TestApplication.ParticipantEmail);
        var noTokenPost = await participant.PostAsync(
            $"/Registrations/Register/{eventId}",
            new FormUrlEncodedContent(new Dictionary<string, string>()));
        Assert.Equal(HttpStatusCode.BadRequest, noTokenPost.StatusCode);

        var mine = await participant.GetAsync("/Registrations/Mine");
        Assert.Contains(
            "You do not currently have any Event Registrations.",
            await mine.Content.ReadAsStringAsync());
        var token = TestApplication.ReadAntiforgeryToken(await mine.Content.ReadAsStringAsync());
        var foreignCancellation = await participant.PostAsync(
            $"/Registrations/Cancel/{registrationId}",
            new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["__RequestVerificationToken"] = token
            }));

        Assert.Equal(HttpStatusCode.NotFound, foreignCancellation.StatusCode);
        Assert.Equal(1, await app.RegistrationCountAsync(eventId));
    }

    [Fact]
    public async Task Registration_RefusesDraftAndCancellationAtEventStart()
    {
        await using var app = await TestApplication.CreateAsync();
        var draftId = await app.CreateEventAsync(EventStatus.Draft, TestApplication.Now.AddHours(2));
        var cancelledId = await app.CreateEventAsync(EventStatus.Cancelled, TestApplication.Now.AddHours(3));
        var startedId = await app.CreateEventAsync(EventStatus.Published, TestApplication.Now);
        var startedRegistrationId = await app.AddRegistrationAsync(
            TestApplication.ParticipantEmail,
            startedId);
        using var participant = app.CreateClient();
        await app.SignInAsync(participant, TestApplication.ParticipantEmail);

        var details = await participant.GetAsync($"/Events/Details/{startedId}");
        var token = TestApplication.ReadAntiforgeryToken(await details.Content.ReadAsStringAsync());
        var unavailable = await participant.PostAsync(
            $"/Registrations/Register/{draftId}",
            new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["__RequestVerificationToken"] = token
            }));
        Assert.Equal("/Events", unavailable.Headers.Location?.OriginalString);
        var catalog = await participant.GetAsync(unavailable.Headers.Location!.OriginalString);
        Assert.Contains("Registration is unavailable for this Event.", await catalog.Content.ReadAsStringAsync());
        Assert.Equal(0, await app.RegistrationCountAsync(draftId));

        details = await participant.GetAsync($"/Events/Details/{startedId}");
        token = TestApplication.ReadAntiforgeryToken(await details.Content.ReadAsStringAsync());
        unavailable = await participant.PostAsync(
            $"/Registrations/Register/{cancelledId}",
            new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["__RequestVerificationToken"] = token
            }));
        Assert.Equal("/Events", unavailable.Headers.Location?.OriginalString);
        Assert.Equal(0, await app.RegistrationCountAsync(cancelledId));

        var mine = await participant.GetAsync("/Registrations/Mine");
        token = TestApplication.ReadAntiforgeryToken(await mine.Content.ReadAsStringAsync());
        var cancellation = await participant.PostAsync(
            $"/Registrations/Cancel/{startedRegistrationId}",
            new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["__RequestVerificationToken"] = token
            }));
        Assert.Equal("/Registrations/Mine", cancellation.Headers.Location?.OriginalString);
        mine = await participant.GetAsync("/Registrations/Mine");
        Assert.Contains("A Registration can be cancelled only before the Event begins.",
            await mine.Content.ReadAsStringAsync());
        Assert.Equal(1, await app.RegistrationCountAsync(startedId));
    }

    [Fact]
    public async Task Registration_WhenCapacityIsFullDoesNotPersistAnotherRow()
    {
        await using var app = await TestApplication.CreateAsync();
        var eventId = await app.CreateEventAsync(EventStatus.Published, TestApplication.Now.AddHours(2));
        await app.SetCapacityAsync(eventId, 1);
        await app.AddRegistrationAsync(TestApplication.OtherOrganizerEmail, eventId);
        using var participant = app.CreateClient();
        await app.SignInAsync(participant, TestApplication.ParticipantEmail);

        var details = await participant.GetAsync($"/Events/Details/{eventId}");
        var html = await details.Content.ReadAsStringAsync();
        Assert.Matches(@"Remaining capacity</dt>\s*<dd>0</dd>", html);
        var token = TestApplication.ReadAntiforgeryToken(html);
        var post = await participant.PostAsync(
            $"/Registrations/Register/{eventId}",
            new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["__RequestVerificationToken"] = token
            }));

        Assert.Equal($"/Events/Details/{eventId}", post.Headers.Location?.OriginalString);
        details = await participant.GetAsync($"/Events/Details/{eventId}");
        Assert.Contains("No places are currently available.", await details.Content.ReadAsStringAsync());
        Assert.Equal(1, await app.RegistrationCountAsync(eventId));
    }

    [Fact]
    public async Task OrganizerCannotLowerCapacityBelowCurrentRegistrationsOrDeleteRegisteredDraft()
    {
        await using var app = await TestApplication.CreateAsync();
        var publishedId = await app.CreateEventAsync(EventStatus.Published, TestApplication.Now.AddHours(2));
        var draftId = await app.CreateEventAsync(EventStatus.Draft, TestApplication.Now.AddHours(3));
        await app.AddRegistrationAsync(TestApplication.ParticipantEmail, publishedId);
        await app.AddRegistrationAsync(TestApplication.OtherOrganizerEmail, publishedId);
        await app.AddRegistrationAsync(TestApplication.ParticipantEmail, draftId);
        var beforeEdit = TestApplication.EventFields(await app.ReadEventAsync(publishedId));

        using var organizer = app.CreateClient();
        await app.SignInAsync(organizer, TestApplication.OrganizerEmail);
        var edit = await app.SubmitFormAsync(
            organizer,
            $"/Events/Edit/{publishedId}",
            new Dictionary<string, string>
            {
                ["Title"] = "Test Published Event",
                ["Description"] = "A test event",
                ["CategoryId"] = app.CategoryId.ToString(),
                ["Location"] = "Engineering Hall",
                ["StartDateTime"] = TestApplication.Now.AddHours(2).ToString("yyyy-MM-ddTHH:mm"),
                ["EndDateTime"] = TestApplication.Now.AddHours(4).ToString("yyyy-MM-ddTHH:mm"),
                ["Capacity"] = "1"
            });

        Assert.Equal(HttpStatusCode.OK, edit.StatusCode);
        Assert.Contains("Capacity cannot be lower than the current registration count (2)",
            await edit.Content.ReadAsStringAsync());
        Assert.Equal(beforeEdit, TestApplication.EventFields(await app.ReadEventAsync(publishedId)));

        var delete = await app.CommandAsync(organizer, $"/Events/DeleteConfirmed/{draftId}");
        Assert.Equal("/Events/Manage", delete.Headers.Location?.OriginalString);
        var manage = await organizer.GetAsync("/Events/Manage");
        Assert.Contains("This Draft Event cannot be deleted while current Registrations exist.",
            await manage.Content.ReadAsStringAsync());
        Assert.True(await app.EventExistsAsync(draftId));
        Assert.Equal(1, await app.RegistrationCountAsync(draftId));
    }

    [Fact]
    public async Task OrganizerRegistrationsRequireOwnershipAndAllowDualRoleAccess()
    {
        await using var app = await TestApplication.CreateAsync();
        var ownedEventId = await app.CreateEventAsync(EventStatus.Published, TestApplication.Now.AddHours(2));
        var foreignEventId = await app.CreateEventAsync(
            EventStatus.Published,
            TestApplication.Now.AddHours(3),
            ownedByOtherOrganizer: true);
        await app.AddRegistrationAsync(TestApplication.ParticipantEmail, ownedEventId);

        using var organizer = app.CreateClient();
        await app.SignInAsync(organizer, TestApplication.OrganizerEmail);

        var owned = await organizer.GetAsync($"/Events/Registrations/{ownedEventId}");
        Assert.Equal(HttpStatusCode.OK, owned.StatusCode);
        var ownedHtml = await owned.Content.ReadAsStringAsync();
        Assert.Contains("participant@example.test", ownedHtml);
        Assert.Matches(@"Current registrations</dt>\s*<dd>1</dd>", ownedHtml);

        var foreign = await organizer.GetAsync($"/Events/Registrations/{foreignEventId}");
        Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);

        await app.AddToRoleAsync(TestApplication.OrganizerEmail, RoleNames.Administrator);
        using var dualRole = app.CreateClient();
        await app.SignInAsync(dualRole, TestApplication.OrganizerEmail);

        var dualRoleView = await dualRole.GetAsync($"/Events/Registrations/{foreignEventId}");
        Assert.Equal(HttpStatusCode.OK, dualRoleView.StatusCode);
    }

    [Fact]
    public async Task AdministratorOversightRejectsInvalidPagesAndCancelsOnlyEligibleEvents()
    {
        await using var app = await TestApplication.CreateAsync();
        await app.AddToRoleAsync(TestApplication.ParticipantEmail, RoleNames.Administrator);

        for (var index = 0; index < 12; index++)
        {
            await app.CreateEventAsync(EventStatus.Published, TestApplication.Now.AddHours(index + 2));
        }

        using var administrator = app.CreateClient();
        await app.SignInAsync(administrator, TestApplication.ParticipantEmail);

        var list = await administrator.GetAsync("/Admin/Events?page=1&pageSize=25");
        Assert.Equal(HttpStatusCode.OK, list.StatusCode);
        Assert.Contains("Showing", await list.Content.ReadAsStringAsync());

        var invalidSize = await administrator.GetAsync("/Admin/Events?pageSize=15");
        Assert.Equal(HttpStatusCode.BadRequest, invalidSize.StatusCode);

        var publishedId = await app.CreateEventAsync(EventStatus.Published, TestApplication.Now.AddHours(5));
        var before = await app.ReadEventAsync(publishedId);
        var listHtml = await (await administrator.GetAsync("/Admin/Events?pageSize=10")).Content.ReadAsStringAsync();
        var token = TestApplication.ReadAntiforgeryToken(listHtml);

        var cancel = await administrator.PostAsync(
            $"/Admin/CancelEvent/{publishedId}?page=1&pageSize=10",
            new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["__RequestVerificationToken"] = token
            }));
        Assert.Equal("/Admin/Events?page=1&pageSize=10", cancel.Headers.Location?.OriginalString);

        var cancelled = await app.ReadEventAsync(publishedId);
        Assert.Equal(EventStatus.Cancelled, cancelled.Status);
        Assert.Equal(before.OrganizerId, cancelled.OrganizerId);

        var draftId = await app.CreateEventAsync(EventStatus.Draft, TestApplication.Now.AddHours(6));
        var refusal = await administrator.PostAsync(
            $"/Admin/CancelEvent/{draftId}?page=1&pageSize=10",
            new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["__RequestVerificationToken"] = token
            }));
        Assert.NotNull(refusal.Headers.Location);
        Assert.Equal(EventStatus.Draft, await app.ReadStatusAsync(draftId));

        using var ordinary = app.CreateClient();
        await app.SignInAsync(ordinary, TestApplication.OtherOrganizerEmail);
        Assert.Equal(HttpStatusCode.Redirect, (await ordinary.GetAsync("/Admin/Events")).StatusCode);
    }

    [Fact]
    public async Task AdministratorCanGrantAndRemoveOnlyOrganizerMembership()
    {
        await using var app = await TestApplication.CreateAsync();
        await app.AddToRoleAsync(TestApplication.ParticipantEmail, RoleNames.Administrator);

        using var administrator = app.CreateClient();
        await app.SignInAsync(administrator, TestApplication.ParticipantEmail);

        var index = await administrator.GetAsync("/AdminUsers");
        var indexHtml = await index.Content.ReadAsStringAsync();
        var token = TestApplication.ReadAntiforgeryToken(indexHtml);
        var participantId = await app.GetUserIdAsync(TestApplication.ParticipantEmail);

        var grant = await administrator.PostAsync(
            $"/AdminUsers/GrantOrganizer/{participantId}",
            new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["__RequestVerificationToken"] = token
            }));
        Assert.Equal("/AdminUsers", grant.Headers.Location?.OriginalString);
        Assert.True(await app.IsInRoleAsync(TestApplication.ParticipantEmail, RoleNames.Organizer));

        var refresh = await administrator.GetAsync("/AdminUsers");
        token = TestApplication.ReadAntiforgeryToken(await refresh.Content.ReadAsStringAsync());
        var remove = await administrator.PostAsync(
            $"/AdminUsers/RemoveOrganizer/{participantId}",
            new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["__RequestVerificationToken"] = token
            }));
        Assert.Equal("/AdminUsers", remove.Headers.Location?.OriginalString);
        Assert.False(await app.IsInRoleAsync(TestApplication.ParticipantEmail, RoleNames.Organizer));
    }

    [Fact]
    public async Task CategoriesRejectDuplicateNamesAndGuardReferencedDeletion()
    {
        await using var app = await TestApplication.CreateAsync();
        await app.AddToRoleAsync(TestApplication.ParticipantEmail, RoleNames.Administrator);

        using var administrator = app.CreateClient();
        await app.SignInAsync(administrator, TestApplication.ParticipantEmail);

        var create = await administrator.GetAsync("/AdminCategories/Create");
        var token = TestApplication.ReadAntiforgeryToken(await create.Content.ReadAsStringAsync());
        var duplicate = await administrator.PostAsync(
            "/AdminCategories/Create",
            new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["__RequestVerificationToken"] = token,
                ["Name"] = "engineering"
            }));
        Assert.Equal(HttpStatusCode.OK, duplicate.StatusCode);
        Assert.Contains("A Category with this name already exists", await duplicate.Content.ReadAsStringAsync());

        token = TestApplication.ReadAntiforgeryToken(
            await (await administrator.GetAsync("/AdminCategories/Create")).Content.ReadAsStringAsync());
        var created = await administrator.PostAsync(
            "/AdminCategories/Create",
            new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["__RequestVerificationToken"] = token,
                ["Name"] = "Arts"
            }));
        Assert.Equal("/AdminCategories", created.Headers.Location?.OriginalString);

        var artsId = await app.GetCategoryIdAsync("Arts");

        var inUseConfirmation = await administrator.GetAsync($"/AdminCategories/Delete/{app.CategoryId}");
        Assert.Equal(HttpStatusCode.OK, inUseConfirmation.StatusCode);
        Assert.Contains("cannot be deleted", await inUseConfirmation.Content.ReadAsStringAsync());

        var inUseDeleteToken = TestApplication.ReadAntiforgeryToken(
            await (await administrator.GetAsync("/AdminCategories/Create")).Content.ReadAsStringAsync());
        var deleteInUse = await administrator.PostAsync(
            $"/AdminCategories/DeleteConfirmed/{app.CategoryId}",
            new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["__RequestVerificationToken"] = inUseDeleteToken
            }));
        Assert.Equal("/AdminCategories", deleteInUse.Headers.Location?.OriginalString);
        Assert.True(await app.CategoryExistsAsync(app.CategoryId));

        var unusedConfirmation = await administrator.GetAsync($"/AdminCategories/Delete/{artsId}");
        var unusedToken = TestApplication.ReadAntiforgeryToken(await unusedConfirmation.Content.ReadAsStringAsync());
        var deleteUnused = await administrator.PostAsync(
            $"/AdminCategories/DeleteConfirmed/{artsId}",
            new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["__RequestVerificationToken"] = unusedToken
            }));
        Assert.Equal("/AdminCategories", deleteUnused.Headers.Location?.OriginalString);
        Assert.False(await app.CategoryExistsAsync(artsId));
    }

    [Fact]
    public async Task AccountLoginPostsReturn429AfterFixedWindowLimit()
    {
        await using var app = await TestApplication.CreateAsync();
        using var client = app.CreateClient();

        var login = await client.GetAsync("/Account/Login");
        var token = TestApplication.ReadAntiforgeryToken(await login.Content.ReadAsStringAsync());

        for (var attempt = 0; attempt < 5; attempt++)
        {
            var allowed = await client.PostAsync(
                "/Account/Login",
                new FormUrlEncodedContent(new Dictionary<string, string>
                {
                    ["__RequestVerificationToken"] = token,
                    ["Email"] = "nobody@example.test",
                    ["Password"] = "not-a-real-password",
                    ["RememberMe"] = "false"
                }));
            Assert.NotEqual(HttpStatusCode.TooManyRequests, allowed.StatusCode);
        }

        var rejected = await client.PostAsync(
            "/Account/Login",
            new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["__RequestVerificationToken"] = token,
                ["Email"] = "nobody@example.test",
                ["Password"] = "not-a-real-password",
                ["RememberMe"] = "false"
            }));

        Assert.Equal(HttpStatusCode.TooManyRequests, rejected.StatusCode);
        Assert.Contains("Retry-After", rejected.Headers.ToString());
        Assert.Contains("Too many attempts", await rejected.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task DirectErrorRouteReturnsGenericHttp500()
    {
        await using var app = await TestApplication.CreateAsync();
        using var client = app.CreateClient();

        var response = await client.GetAsync("/Home/Error");

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        var html = await response.Content.ReadAsStringAsync();
        Assert.Contains("Something went wrong", html);
        Assert.DoesNotContain("exception", html, StringComparison.OrdinalIgnoreCase);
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
        await roleManager.CreateAsync(new IdentityRole(RoleNames.Administrator));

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

    public async Task<int> AddRegistrationAsync(string email, int eventId)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var userId = await database.Users
            .Where(user => user.Email == email)
            .Select(user => user.Id)
            .SingleAsync();
        var registration = new Registration
        {
            UserId = userId,
            EventId = eventId,
            CreatedAt = Now
        };
        database.Registrations.Add(registration);
        await database.SaveChangesAsync();
        return registration.Id;
    }

    public async Task<int> RegistrationIdAsync(string email, int eventId)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await database.Registrations
            .Where(registration => registration.EventId == eventId && registration.User.Email == email)
            .Select(registration => registration.Id)
            .SingleAsync();
    }

    public async Task<int> RegistrationCountAsync(int eventId)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await database.Registrations.CountAsync(registration => registration.EventId == eventId);
    }

    public async Task<DateTime> RegistrationCreatedAtAsync(string email, int eventId)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await database.Registrations
            .Where(registration => registration.EventId == eventId && registration.User.Email == email)
            .Select(registration => registration.CreatedAt)
            .SingleAsync();
    }

    public async Task AddToRoleAsync(string email, string roleName)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = await userManager.FindByEmailAsync(email)
            ?? throw new InvalidOperationException($"User {email} was not found.");
        var result = await userManager.AddToRoleAsync(user, roleName);
        if (!result.Succeeded)
        {
            throw new InvalidOperationException(string.Join(", ", result.Errors.Select(error => error.Description)));
        }
    }

    public async Task<bool> IsInRoleAsync(string email, string roleName)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = await userManager.FindByEmailAsync(email)
            ?? throw new InvalidOperationException($"User {email} was not found.");
        return await userManager.IsInRoleAsync(user, roleName);
    }

    public async Task<string> GetUserIdAsync(string email)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await database.Users
            .Where(user => user.Email == email)
            .Select(user => user.Id)
            .SingleAsync();
    }

    public async Task<int> GetCategoryIdAsync(string name)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await database.Categories
            .Where(category => category.Name == name)
            .Select(category => category.Id)
            .SingleAsync();
    }

    public async Task<bool> CategoryExistsAsync(int id)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await database.Categories.AnyAsync(category => category.Id == id);
    }

    public async Task SetCapacityAsync(int eventId, int capacity)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var eventItem = await database.Events.SingleAsync(item => item.Id == eventId);
        eventItem.Capacity = capacity;
        await database.SaveChangesAsync();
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
