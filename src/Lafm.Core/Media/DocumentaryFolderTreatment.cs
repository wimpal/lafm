namespace Lafm.Core.Media;

/// <summary>
/// How a top-level Documentaries folder should be classified.
/// </summary>
public enum DocumentaryFolderTreatment
{
    /// <summary>Detect from content (episode codes → series, otherwise movie).</summary>
    Auto = 0,
    /// <summary>Force movie / collection treatment.</summary>
    Movie = 1,
    /// <summary>Force series / season treatment.</summary>
    Series = 2
}
