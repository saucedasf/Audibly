namespace Audibly.ReadAlong;

public sealed record SourceOpenRequest(Guid Book, int Source, long Version, double ResumeSeconds = 0);
public sealed record ReadAlongSeek(Guid Book, int Source, double Seconds);

// Selected source and loaded media are different states. Retain the latest
// click until that exact open request completes, including repeated clicks.
public sealed class ReadAlongSeekState
{
    private long _version;
    public SourceOpenRequest? Opening { get; private set; }
    public SourceOpenRequest? Loaded { get; private set; }
    public ReadAlongSeek? Pending { get; private set; }
    public double? ExpectedPositionSeconds { get; private set; }

    public SourceOpenRequest BeginOpen(Guid book, int source, double resumeSeconds = 0)
    {
        if (!double.IsFinite(resumeSeconds) || resumeSeconds < 0) throw new ArgumentOutOfRangeException(nameof(resumeSeconds));
        Opening = new(book, source, ++_version, resumeSeconds); Loaded = null; ExpectedPositionSeconds = null;
        if (Pending is { } seek && (seek.Book != book || seek.Source != source)) Pending = null;
        return Opening;
    }
    public bool IsCurrent(SourceOpenRequest request) => request == Opening || request == Loaded;
    public bool IsLoaded(Guid book, int source) => Opening is null && Loaded is { } loaded && loaded.Book == book && loaded.Source == source;
    public bool Request(Guid book, int source, double seconds)
    {
        if (!double.IsFinite(seconds) || seconds < 0 || source < 0) throw new ArgumentOutOfRangeException(nameof(seconds));
        if (IsLoaded(book, source)) { Pending = null; ExpectedPositionSeconds = seconds; return true; }
        Pending = new(book, source, seconds); return false;
    }
    public ReadAlongSeek? Complete(SourceOpenRequest request)
    {
        if (Opening != request) return null;
        Loaded = request; Opening = null;
        ExpectedPositionSeconds = Pending is { } target && target.Book == request.Book && target.Source == request.Source
            ? target.Seconds : request.ResumeSeconds;
        if (Pending is not { } seek || seek.Book != request.Book || seek.Source != request.Source) return null;
        Pending = null; return seek;
    }
    public void ExpectPosition(SourceOpenRequest request, double seconds)
    {
        if (Loaded == request && Opening is null && double.IsFinite(seconds) && seconds >= 0)
            ExpectedPositionSeconds = seconds;
    }
    public bool AcceptProgress(SourceOpenRequest request, double seconds)
    {
        if (Loaded != request || Opening is not null || !double.IsFinite(seconds) || seconds < 0) return false;
        // Opening a source emits temporary zero positions before its saved/user
        // seek is applied. Never persist those over the real resume point.
        if (ExpectedPositionSeconds is { } expected && Math.Abs(seconds - expected) > 0.5) return false;
        ExpectedPositionSeconds = null;
        return true;
    }
    public void Reset() { _version++; Opening = Loaded = null; Pending = null; ExpectedPositionSeconds = null; }
}
