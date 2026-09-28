using CampusEvents.Data;
using CampusEvents.Models;
using CampusEvents.ViewModels;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CampusEvents.Controllers;

public class EventsController : Controller
{
    private const int PublicPageSize = 10;

    private readonly ILogger<EventsController> _logger;
    private readonly ApplicationDbContext _context;

    public EventsController(
        ILogger<EventsController> logger,
        ApplicationDbContext context)
    {
        _logger = logger;
        _context = context;
    }

    public async Task<IActionResult> Index(string? search, int? categoryId, int? page)
    {
        _logger.LogInformation(
            "Loading Published upcoming CEMS events with search='{Search}' and categoryId={CategoryId}.",
            search,
            categoryId);

        var now = DateTime.Now;
        var currentPage = page is > 0 ? page.Value : 1;

        var query = _context.Events
            .AsNoTracking()
            .Include(eventItem => eventItem.Category)
            .Where(eventItem =>
                eventItem.Status == EventStatus.Published &&
                eventItem.StartDateTime > now);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var trimmedSearch = search.Trim();
            query = query.Where(eventItem =>
                eventItem.Title.Contains(trimmedSearch) ||
                eventItem.Location.Contains(trimmedSearch));
        }

        if (categoryId.HasValue)
        {
            query = query.Where(eventItem => eventItem.CategoryId == categoryId.Value);
        }

        var totalCount = await query.CountAsync();
        var totalPages = totalCount == 0 ? 0 : (int)Math.Ceiling(totalCount / (double)PublicPageSize);

        if (totalPages > 0 && currentPage > totalPages)
        {
            currentPage = totalPages;
        }

        if (totalCount == 0)
        {
            currentPage = 1;
        }

        var events = await query
            .OrderBy(eventItem => eventItem.StartDateTime)
            .ThenBy(eventItem => eventItem.Id)
            .Skip((currentPage - 1) * PublicPageSize)
            .Take(PublicPageSize)
            .ToListAsync();

        var categories = await _context.Categories
            .AsNoTracking()
            .OrderBy(category => category.Name)
            .ToListAsync();

        var viewModel = new EventSearchViewModel
        {
            Events = events,
            Categories = categories,
            Search = search,
            CategoryId = categoryId,
            CurrentPage = currentPage,
            PageSize = PublicPageSize,
            TotalCount = totalCount,
            TotalPages = totalPages
        };

        return View(viewModel);
    }

    public async Task<IActionResult> Details(int id)
    {
        var query = _context.Events
            .AsNoTracking()
            .Include(item => item.Category)
            .Include(item => item.Organizer)
            .Where(item =>
                item.Id == id &&
                item.Status == EventStatus.Published);

        var eventItem = await query.SingleOrDefaultAsync();

        if (eventItem is null)
        {
            Response.StatusCode = StatusCodes.Status404NotFound;
            return View("EventNotFound");
        }

        return View(eventItem);
    }
}
