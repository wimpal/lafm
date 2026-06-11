namespace Lafm.Core.Transfer;

public sealed class TransferSpeedTracker
{
    private const double Megabyte = 1024 * 1024;
    private const double SmoothingAlpha = 0.35;
    private const double MaxMegabytesPerSecond = 500;

    private DateTime _lastSampleUtc = DateTime.UtcNow;
    private double _smoothedBytesPerSecond;
    private bool _hasSample;

    public void Reset()
    {
        _lastSampleUtc = DateTime.UtcNow;
        _smoothedBytesPerSecond = 0;
        _hasSample = false;
    }

    public double UpdateDelta(long deltaBytes)
    {
        var now = DateTime.UtcNow;
        if (!_hasSample)
        {
            _hasSample = true;
            _lastSampleUtc = now;
            return 0;
        }

        var elapsedSeconds = (now - _lastSampleUtc).TotalSeconds;
        if (elapsedSeconds < 0.25)
            return _smoothedBytesPerSecond;

        if (deltaBytes <= 0)
        {
            if (elapsedSeconds >= 2)
            {
                _smoothedBytesPerSecond = 0;
                _lastSampleUtc = now;
            }

            return _smoothedBytesPerSecond;
        }

        var maxBytesPerSecond = MaxMegabytesPerSecond * Megabyte;
        var instant = Math.Min(deltaBytes / elapsedSeconds, maxBytesPerSecond);
        _smoothedBytesPerSecond = _smoothedBytesPerSecond <= 0
            ? instant
            : SmoothingAlpha * instant + (1 - SmoothingAlpha) * _smoothedBytesPerSecond;

        _lastSampleUtc = now;
        return _smoothedBytesPerSecond;
    }

    public static string FormatMegabytesPerSecond(double bytesPerSecond, bool showPlaceholder = false) =>
        bytesPerSecond > 0
            ? $"{bytesPerSecond / Megabyte:0.0} MB/s"
            : showPlaceholder ? "— MB/s" : string.Empty;
}
