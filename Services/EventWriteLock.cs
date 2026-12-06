using CampusEvents.Data;
using CampusEvents.Models;
using Microsoft.EntityFrameworkCore;

namespace CampusEvents.Services;

public static class EventWriteLock
{
    public static Task<Event?> LoadAsync(ApplicationDbContext context, int eventId)
    {
        if (context.Database.IsSqlServer())
        {
            return context.Events.FromSqlInterpolated($@"
                SELECT * FROM [Events] WITH (UPDLOCK, HOLDLOCK)
                WHERE [Id] = {eventId}").SingleOrDefaultAsync();
        }

        return context.Events.SingleOrDefaultAsync(eventItem => eventItem.Id == eventId);
    }
}
