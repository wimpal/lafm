using Lafm.Core.Media;
using Lafm.Core.Settings;

namespace Lafm.Core.Transfer;

public enum NasComparisonStatus
{
    Unknown,
    Missing,
    Exists,
    Complete,
    Different,
    ExtraFiles,
    Error
}

public sealed class NasComparisonResult
{
    public required string SourcePath { get; init; }
    public string DestinationPath { get; init; } = string.Empty;
    public NasComparisonStatus Status { get; init; } = NasComparisonStatus.Unknown;
    public int SourceFileCount { get; init; }
    public int DestinationFileCount { get; init; }
    public long SourceBytes { get; init; }
    public long DestinationBytes { get; init; }
    public string Message { get; init; } = string.Empty;

    public string BadgeText => Status switch
    {
        NasComparisonStatus.Missing => "missing",
        NasComparisonStatus.Complete => "copied",
        NasComparisonStatus.Different => "different",
        NasComparisonStatus.ExtraFiles => "extra",
        NasComparisonStatus.Exists => "exists",
        NasComparisonStatus.Error => "error",
        _ => string.Empty
    };
}

public sealed class NasComparisonService
{
    public NasComparisonResult Compare(string sourcePath, AppSettings settings, string? nasParentOverride = null)
    {
        try
        {
            var nasRoot = NasPathMapper.GetNasRoot(sourcePath, settings);
            if (nasRoot is null)
                return Error(sourcePath, "Source is not under a configured PC media path.");

            var destination = NasPathMapper.ResolveNasDestinationFolder(sourcePath, settings, nasParentOverride);
            var sourceFiles = GetTransferFiles(sourcePath, settings);
            var sourceBytes = sourceFiles.Sum(f => new FileInfo(f).Length);

            if (!Directory.Exists(destination))
            {
                return new NasComparisonResult
                {
                    SourcePath = sourcePath,
                    DestinationPath = destination,
                    Status = NasComparisonStatus.Missing,
                    SourceFileCount = sourceFiles.Count,
                    SourceBytes = sourceBytes,
                    Message = "Missing on NAS"
                };
            }

            var destFiles = Directory.GetFiles(destination, "*", SearchOption.AllDirectories)
                .Where(f => MediaItemDetector.IsVideoFile(f, settings)
                    || MediaItemDetector.IsSidecarFile(f, settings))
                .ToList();
            var destBytes = destFiles.Sum(f => new FileInfo(f).Length);

            var status = sourceFiles.Count == destFiles.Count && sourceBytes == destBytes
                ? NasComparisonStatus.Complete
                : destFiles.Count > sourceFiles.Count
                    ? NasComparisonStatus.ExtraFiles
                    : NasComparisonStatus.Different;

            return new NasComparisonResult
            {
                SourcePath = sourcePath,
                DestinationPath = destination,
                Status = status,
                SourceFileCount = sourceFiles.Count,
                DestinationFileCount = destFiles.Count,
                SourceBytes = sourceBytes,
                DestinationBytes = destBytes,
                Message = status switch
                {
                    NasComparisonStatus.Complete => "Complete on NAS",
                    NasComparisonStatus.ExtraFiles => "NAS has extra files",
                    _ => "Different on NAS"
                }
            };
        }
        catch (Exception ex)
        {
            return Error(sourcePath, ex.Message);
        }
    }

    private static List<string> GetTransferFiles(string folder, AppSettings settings)
    {
        if (!Directory.Exists(folder))
            return [];

        return Directory.GetFiles(folder, "*", SearchOption.AllDirectories)
            .Where(f => MediaItemDetector.IsVideoFile(f, settings)
                || MediaItemDetector.IsSidecarFile(f, settings))
            .ToList();
    }

    private static NasComparisonResult Error(string sourcePath, string message) =>
        new()
        {
            SourcePath = sourcePath,
            Status = NasComparisonStatus.Error,
            Message = message
        };
}
