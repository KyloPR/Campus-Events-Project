namespace CampusEvents.ViewModels;

public class ErrorPageViewModel
{
    public string Title { get; set; } = "Request cannot be completed";
    public string Message { get; set; } = string.Empty;
    public string? ReturnUrl { get; set; }
    public string? ReturnLabel { get; set; }
}
