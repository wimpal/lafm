using Lafm.Core.Settings;
using Lafm.Core.Subtitles;

namespace Lafm.App.Services;

public sealed class SubtitleWorkflowCoordinator
{
    private readonly SubtitleSearchService _searchService = new();
    private readonly SubtitleDurationProbeService _durationProbeService = new();
    private readonly SubtitleRelocateService _relocateService = new();

    public SubtitleSearchService SearchService => _searchService;
    public SubtitleDurationProbeService DurationProbeService => _durationProbeService;
    public SubtitleRelocateService RelocateService => _relocateService;
}
