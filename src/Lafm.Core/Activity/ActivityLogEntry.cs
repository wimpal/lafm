namespace Lafm.Core.Activity;

public sealed class ActivityLogEntry
{
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;
    public ActivityCategory Category { get; set; }
    public ActivityLevel Level { get; set; }
    public string Message { get; set; } = string.Empty;
    public string? Detail { get; set; }
    public string? Path { get; set; }
}
