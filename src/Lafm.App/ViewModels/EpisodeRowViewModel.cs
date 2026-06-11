using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using Lafm.Core.Naming;
using Lafm.Core.Parsing;

namespace Lafm.App.ViewModels;

public sealed partial class EpisodeRowViewModel : ObservableObject
{
    public string SourcePath { get; }
    public string OriginalFileName { get; }

    private string _showName = string.Empty;

    [ObservableProperty]
    private string _episodeTitle = string.Empty;

    partial void OnEpisodeTitleChanged(string value) => RefreshPreview(_showName);

    public void SetShowName(string showName)
    {
        _showName = showName;
        RefreshPreview(showName);
    }

    [ObservableProperty]
    private bool _isPinned;

    [ObservableProperty]
    private string _previewName = string.Empty;

    public List<Token> Tokens { get; }

    public EpisodeRowViewModel(string sourcePath, List<Token> tokens)
    {
        SourcePath = sourcePath;
        OriginalFileName = Path.GetFileName(sourcePath);
        Tokens = tokens;
    }

    public void RefreshPreview(string showName)
    {
        var code = TvNamingBuilder.TryParseEpisodeCode(OriginalFileName);
        if (code is null)
        {
            PreviewName = OriginalFileName;
            return;
        }

        var ext = Path.GetExtension(OriginalFileName);
        PreviewName = TvNamingBuilder.BuildEpisodeFileName(
            showName, code, ext,
            string.IsNullOrWhiteSpace(EpisodeTitle) ? null : EpisodeTitle);
    }

    public void ApplyExcludeFromReference(IEnumerable<Token> referenceTokens)
    {
        if (IsPinned) return;

        var refMap = referenceTokens
            .GroupBy(t => t.Text, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        foreach (var token in Tokens)
        {
            if (refMap.TryGetValue(token.Text, out var refToken))
                token.IsExcluded = refToken.IsExcluded;
        }
    }
}
