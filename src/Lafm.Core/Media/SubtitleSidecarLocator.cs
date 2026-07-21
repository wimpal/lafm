using Lafm.Core.Naming;
using Lafm.Core.Settings;

namespace Lafm.Core.Media;

public sealed record SubtitleRelocateCandidate(
    string VideoPath,
    string SourcePath,
    string TargetPath);

public static class SubtitleSidecarLocator
{
    private static readonly HashSet<string> GenericSubtitleStems = new(StringComparer.OrdinalIgnoreCase)
    {
        "english", "en", "eng", "default", "subtitle", "subtitles", "subs", "sub",
        "german", "de", "deu", "french", "fr", "fre", "fra", "spanish", "es", "spa",
        "italian", "it", "ita", "dutch", "nl", "nld", "portuguese", "pt", "por",
        "swedish", "sv", "swe", "norwegian", "no", "nor", "danish", "da", "dan",
        "finnish", "fi", "fin", "polish", "pl", "pol", "russian", "ru", "rus",
        "japanese", "ja", "jpn", "chinese", "zh", "chi", "korean", "ko", "kor"
    };

    private static readonly HashSet<string> SubtitleFolderNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "subs", "sub", "subtitles", "subtitle", "subtitulos", "undertexter", "captions", "cc"
    };

    public static bool IsSubtitleContainerFolderName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return false;

        if (SubtitleFolderNames.Contains(name))
            return true;

        return name.StartsWith("Subtitles", StringComparison.OrdinalIgnoreCase)
            || name.StartsWith("Subs", StringComparison.OrdinalIgnoreCase)
            || name.StartsWith("Captions", StringComparison.OrdinalIgnoreCase);
    }

    public static bool HasColocatedSubtitles(string videoPath, AppSettings settings) =>
        FindColocatedSidecars(videoPath, settings).Count > 0;

    public static bool HasSubfolderSubtitles(string videoPath, AppSettings settings) =>
        FindSubfolderSidecars(videoPath, settings).Count > 0;

    public static bool HasMisplacedSubtitles(string videoPath, AppSettings settings) =>
        HasSubfolderSubtitles(videoPath, settings);

    public static bool HasMisplacedSubtitlesInFolder(string mediaFolder, AppSettings settings) =>
        FindRelocateCandidatesForFolder(mediaFolder, settings).Count > 0
        || CountUnassignedMisplacedSubtitles(mediaFolder, settings) > 0;

    public static int CountUnassignedMisplacedSubtitles(string mediaFolder, AppSettings settings)
    {
        var videos = GetVideosInMediaFolder(mediaFolder, settings);
        if (videos.Count == 0)
            return 0;

        return FindAllMisplacedSubtitleFiles(mediaFolder, settings)
            .Count(source => AssignVideo(source, videos, mediaFolder, settings) is null);
    }

    public static string? TryAssignVideo(
        string sidecarPath,
        IReadOnlyList<string> videos,
        string mediaFolder,
        AppSettings settings) =>
        AssignVideo(sidecarPath, videos, mediaFolder, settings);

    public static IReadOnlyList<string> FindSubtitleFilesInContainers(string containerPath, AppSettings settings)
    {
        if (!Directory.Exists(containerPath))
            return [];

        var results = new List<string>();
        foreach (var dir in Directory.GetDirectories(containerPath))
        {
            if (!IsSubtitleContainerFolderName(Path.GetFileName(dir)))
                continue;

            foreach (var file in Directory.EnumerateFiles(dir, "*.*", SearchOption.AllDirectories))
            {
                if (MediaItemDetector.IsSubtitleSidecarFile(file, settings))
                    results.Add(file);
            }
        }

        return results;
    }

    public static IReadOnlyList<SubtitleRelocateCandidate> FindRelocateCandidatesForFolder(
        string mediaFolder,
        AppSettings settings)
    {
        if (!Directory.Exists(mediaFolder))
            return [];

        var videos = GetVideosInMediaFolder(mediaFolder, settings);
        if (videos.Count == 0)
            return [];

        var misplaced = FindAllMisplacedSubtitleFiles(mediaFolder, settings);
        var reservedTargets = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var candidates = new List<SubtitleRelocateCandidate>();

        foreach (var source in misplaced)
        {
            var video = AssignVideo(source, videos, mediaFolder, settings);
            if (video is null)
                continue;

            var target = BuildUniqueRelocateTargetPath(video, source, reservedTargets);
            if (Rename.RenamePathOperations.PathsEqualIgnoreCase(source, target))
                continue;

            reservedTargets.Add(target);
            candidates.Add(new SubtitleRelocateCandidate(video, source, target));
        }

        return candidates;
    }

    public static IReadOnlyList<string> FindColocatedSidecars(string videoPath, AppSettings settings)
    {
        var folder = Path.GetDirectoryName(videoPath);
        if (folder is null)
            return [];

        var videoStem = Path.GetFileNameWithoutExtension(videoPath);
        var matches = new List<string>();

        foreach (var file in Directory.GetFiles(folder))
        {
            if (!MatchesVideoStem(videoStem, file, settings))
                continue;

            matches.Add(file);
        }

        return matches;
    }

    public static IReadOnlyList<string> FindSubfolderSidecars(string videoPath, AppSettings settings)
    {
        var mediaFolder = Path.GetDirectoryName(videoPath);
        if (mediaFolder is null)
            return [];

        return FindRelocateCandidatesForFolder(mediaFolder, settings)
            .Where(c => Rename.RenamePathOperations.PathsEqualIgnoreCase(c.VideoPath, videoPath))
            .Select(c => c.SourcePath)
            .ToList();
    }

    public static string BuildRelocateTargetPath(string videoPath, string sourceSidecarPath) =>
        BuildUniqueRelocateTargetPath(videoPath, sourceSidecarPath, reservedTargets: null);

    internal static string BuildUniqueRelocateTargetPath(
        string videoPath,
        string sourceSidecarPath,
        ISet<string>? reservedTargets)
    {
        var videoFolder = Path.GetDirectoryName(videoPath)
            ?? throw new InvalidOperationException("Video path has no directory.");
        var videoStem = Path.GetFileNameWithoutExtension(videoPath);
        var ext = Path.GetExtension(sourceSidecarPath);
        var lang = ExtractLanguageFromPath(sourceSidecarPath);

        var target = string.IsNullOrWhiteSpace(lang)
            ? Path.Combine(videoFolder, videoStem + ext)
            : Path.Combine(videoFolder, $"{videoStem}.{lang}{ext}");

        return EnsureUniqueTarget(target, reservedTargets);
    }

    internal static bool MatchesVideoStem(string videoStem, string sidecarPath, AppSettings settings)
    {
        if (!MediaItemDetector.IsSubtitleSidecarFile(sidecarPath, settings))
            return false;

        var sidecarStem = Path.GetFileNameWithoutExtension(sidecarPath);
        return sidecarStem.StartsWith(videoStem, StringComparison.OrdinalIgnoreCase);
    }

    internal static bool IsGenericSubtitleName(string stem) => GenericSubtitleStems.Contains(stem);

    internal static string? TryInferLanguageCode(string stem)
    {
        if (string.IsNullOrWhiteSpace(stem))
            return null;

        var normalized = stem.ToLowerInvariant();
        if (normalized.Length is 2 or 3 && normalized.All(char.IsLetter))
            return NormalizeIsoLanguageCode(normalized);

        return normalized switch
        {
            "english" => "en",
            "german" => "de",
            "french" => "fr",
            "spanish" => "es",
            "italian" => "it",
            "dutch" => "nl",
            "portuguese" => "pt",
            "swedish" => "sv",
            "norwegian" => "no",
            "danish" => "da",
            "finnish" => "fi",
            "polish" => "pl",
            "russian" => "ru",
            "japanese" => "ja",
            "chinese" => "zh",
            "korean" => "ko",
            _ => null
        };
    }

    private static string NormalizeIsoLanguageCode(string code) =>
        code switch
        {
            "eng" => "en",
            "deu" or "ger" => "de",
            "fre" or "fra" => "fr",
            "spa" => "es",
            "ita" => "it",
            "nld" or "dut" => "nl",
            "por" => "pt",
            "swe" => "sv",
            "nor" => "no",
            "dan" => "da",
            "fin" => "fi",
            "pol" => "pl",
            "rus" => "ru",
            "jpn" => "ja",
            "chi" or "zho" => "zh",
            "kor" => "ko",
            _ => code.Length == 2 ? code : code
        };

    internal static string? ExtractLanguageFromPath(string sidecarPath)
    {
        var stem = Path.GetFileNameWithoutExtension(sidecarPath);
        var parts = stem.Split(['.', '_', '-'], StringSplitOptions.RemoveEmptyEntries);

        for (var i = parts.Length - 1; i >= 0; i--)
        {
            var part = parts[i];
            if (TryInferLanguageCode(part) is null)
                continue;

            return FormatLanguageSuffixForTarget(part);
        }

        var parent = Path.GetDirectoryName(sidecarPath);
        if (parent is not null)
        {
            var parentName = Path.GetFileName(parent);
            if (TryInferLanguageCode(parentName) is not null)
                return FormatLanguageSuffixForTarget(parentName);
        }

        return null;
    }

    private static string FormatLanguageSuffixForTarget(string token) =>
        ShouldPreserveLanguageToken(token)
            ? token
            : TryInferLanguageCode(token) ?? token;

    private static bool ShouldPreserveLanguageToken(string token) =>
        token.Length is 2 or 3 && token.All(char.IsLetter);

    private static IReadOnlyList<string> FindAllMisplacedSubtitleFiles(string mediaFolder, AppSettings settings)
    {
        var results = new List<string>();

        foreach (var file in EnumerateSubfolderSubtitleFiles(mediaFolder, settings))
        {
            if (IsAlreadyColocated(mediaFolder, file))
                continue;

            results.Add(file);
        }

        return results;
    }

    private static bool IsAlreadyColocated(string mediaFolder, string sidecarPath)
    {
        var sidecarFolder = Path.GetDirectoryName(sidecarPath);
        return sidecarFolder is not null
            && string.Equals(
                Path.GetFullPath(sidecarFolder),
                Path.GetFullPath(mediaFolder),
                StringComparison.OrdinalIgnoreCase);
    }

    private static string? AssignVideo(
        string sidecarPath,
        IReadOnlyList<string> videos,
        string mediaFolder,
        AppSettings settings)
    {
        if (videos.Count == 1)
            return videos[0];

        var matchingTexts = GetSubtitleMatchingTexts(sidecarPath, mediaFolder);

        foreach (var text in matchingTexts)
        {
            var sidecarEpisode = TvNamingBuilder.TryParseEpisodeCode(text);
            if (sidecarEpisode is null)
                continue;

            var episodeMatch = videos.FirstOrDefault(video =>
                string.Equals(
                    TvNamingBuilder.TryParseEpisodeCode(Path.GetFileName(video)),
                    sidecarEpisode,
                    StringComparison.OrdinalIgnoreCase));
            if (episodeMatch is not null)
                return episodeMatch;
        }

        var stemMatch = videos
            .Where(video => MatchesVideoStem(Path.GetFileNameWithoutExtension(video), sidecarPath, settings))
            .OrderByDescending(video => Path.GetFileNameWithoutExtension(video).Length)
            .FirstOrDefault();
        if (stemMatch is not null)
            return stemMatch;

        foreach (var text in matchingTexts)
        {
            if (IsGenericSubtitleName(text))
                continue;

            stemMatch = videos
                .Where(video =>
                {
                    var videoStem = Path.GetFileNameWithoutExtension(video);
                    return text.StartsWith(videoStem, StringComparison.OrdinalIgnoreCase)
                        || videoStem.StartsWith(text, StringComparison.OrdinalIgnoreCase);
                })
                .OrderByDescending(video => Path.GetFileNameWithoutExtension(video).Length)
                .FirstOrDefault();
            if (stemMatch is not null)
                return stemMatch;
        }

        var fuzzyMatch = videos
            .SelectMany(video => matchingTexts.Select(text => (
                Video: video,
                Score: ScoreNameMatch(Path.GetFileNameWithoutExtension(video), text))))
            .Where(x => x.Score > 0)
            .OrderByDescending(x => x.Score)
            .ThenByDescending(x => Path.GetFileNameWithoutExtension(x.Video).Length)
            .FirstOrDefault();
        if (fuzzyMatch.Video is not null)
            return fuzzyMatch.Video;

        if (IsInSubtitleContainerFolder(sidecarPath, mediaFolder) && videos.Count == 1)
            return videos[0];

        return null;
    }

    internal static IReadOnlyList<string> GetSubtitleMatchingTexts(string sidecarPath, string mediaFolder)
    {
        var parts = new List<string>();
        var sidecarStem = Path.GetFileNameWithoutExtension(sidecarPath);
        if (!IsGenericSubtitleName(sidecarStem))
            parts.Add(sidecarStem);

        var mediaFolderFull = Path.GetFullPath(
            mediaFolder.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        var dir = Path.GetDirectoryName(sidecarPath);
        while (dir is not null)
        {
            var dirFull = Path.GetFullPath(dir);
            if (string.Equals(dirFull, mediaFolderFull, StringComparison.OrdinalIgnoreCase))
                break;

            var dirName = Path.GetFileName(dir);
            if (!IsIgnorableMatchingPart(dirName))
                parts.Add(dirName);

            dir = Path.GetDirectoryName(dir);
        }

        return parts;
    }

    private static bool IsIgnorableMatchingPart(string part) =>
        IsSubtitleContainerFolderName(part) || GenericSubtitleStems.Contains(part);

    private static int ScoreNameMatch(string videoStem, string sidecarStem)
    {
        if (sidecarStem.StartsWith(videoStem, StringComparison.OrdinalIgnoreCase)
            || videoStem.StartsWith(sidecarStem, StringComparison.OrdinalIgnoreCase))
            return 100;

        if (sidecarStem.Contains(videoStem, StringComparison.OrdinalIgnoreCase)
            || videoStem.Contains(sidecarStem, StringComparison.OrdinalIgnoreCase))
            return 80;

        var videoTokens = TokenizeForMatch(videoStem);
        var sidecarTokens = TokenizeForMatch(sidecarStem);
        if (videoTokens.Count == 0 || sidecarTokens.Count == 0)
            return 0;

        var overlap = videoTokens.Intersect(sidecarTokens, StringComparer.OrdinalIgnoreCase).Count();
        return overlap >= 2 ? overlap * 10 : 0;
    }

    private static HashSet<string> TokenizeForMatch(string text)
    {
        var tokens = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var part in text.Split([' ', '.', '_', '-'], StringSplitOptions.RemoveEmptyEntries))
        {
            if (part.Length < 3 || int.TryParse(part, out _))
                continue;

            tokens.Add(part);
        }

        return tokens;
    }

    private static bool IsInSubtitleContainerFolder(string sidecarPath, string mediaFolder)
    {
        var dir = Path.GetDirectoryName(sidecarPath);
        while (dir is not null && !string.Equals(dir, mediaFolder, StringComparison.OrdinalIgnoreCase))
        {
            if (IsSubtitleContainerFolderName(Path.GetFileName(dir)))
                return true;

            dir = Path.GetDirectoryName(dir);
        }

        return false;
    }

    private static IEnumerable<string> EnumerateSubfolderSubtitleFiles(string mediaFolder, AppSettings settings)
    {
        foreach (var dir in Directory.GetDirectories(mediaFolder))
        {
            foreach (var file in Directory.EnumerateFiles(dir, "*.*", SearchOption.AllDirectories))
            {
                if (MediaItemDetector.IsSubtitleSidecarFile(file, settings))
                    yield return file;
            }
        }
    }

    private static IReadOnlyList<string> GetVideosInMediaFolder(string mediaFolder, AppSettings settings)
    {
        var episodeVideos = Directory.GetFiles(mediaFolder)
            .Where(f => MediaItemDetector.IsVideoFile(f, settings)
                && TvNamingBuilder.TryParseEpisodeCode(Path.GetFileName(f)) is not null)
            .OrderBy(f => f, StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (episodeVideos.Count > 0)
            return episodeVideos;

        return MediaItemDetector.GetMovieVideoFiles(mediaFolder, settings);
    }

    private static string EnsureUniqueTarget(string target, ISet<string>? reservedTargets)
    {
        if (reservedTargets is null || !reservedTargets.Contains(target))
        {
            if (!File.Exists(target))
                return target;
        }
        else
        {
            return MakeAlternateTarget(target, reservedTargets);
        }

        var reserved = reservedTargets ?? new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        return MakeAlternateTarget(target, reserved);
    }

    private static string MakeAlternateTarget(string target, ISet<string> reservedTargets)
    {
        var folder = Path.GetDirectoryName(target)!;
        var fileName = Path.GetFileNameWithoutExtension(target);
        var ext = Path.GetExtension(target);

        for (var i = 2; i < 100; i++)
        {
            var candidate = Path.Combine(folder, $"{fileName}.{i}{ext}");
            if (!reservedTargets.Contains(candidate) && !File.Exists(candidate))
                return candidate;
        }

        return target;
    }
}
