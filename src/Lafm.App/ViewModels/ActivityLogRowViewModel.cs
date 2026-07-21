using System.Collections.ObjectModel;
using System.Windows;
using Lafm.Core.Activity;

namespace Lafm.App.ViewModels;

public sealed class ActivityLogRowViewModel
{
    public ActivityLogRowViewModel(ActivityLogEntry entry)
    {
        Entry = entry;
        TimestampDisplay = entry.Timestamp.ToLocalTime().ToString("g");
        CategoryDisplay = entry.Category.ToString();
        LevelDisplay = entry.Level.ToString();
    }

    public ActivityLogEntry Entry { get; }
    public string TimestampDisplay { get; }
    public string CategoryDisplay { get; }
    public string LevelDisplay { get; }
    public string Message => Entry.Message;
    public string Detail => Entry.Detail ?? string.Empty;
    public string Path => Entry.Path ?? string.Empty;
}
