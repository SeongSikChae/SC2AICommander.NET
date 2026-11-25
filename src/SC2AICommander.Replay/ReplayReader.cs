using Biz.Bizadm.S2Protocol.NET;
using Biz.Bizadm.S2Protocol.NET.Decoding;
using Biz.Bizadm.S2Protocol.NET.Protocols;

namespace SC2AICommander.Replay;

/// <summary>Opens a replay and exposes build independent metadata and event streams.</summary>
public sealed class ReplayReader : IDisposable
{
    private readonly S2Replay _replay;
    private readonly int _baseBuild;
    private readonly int _protocolBuild;
    private ReplayInfo? _info;
    private bool _disposed;

    private ReplayReader(S2Replay replay)
    {
        _replay = replay;
        _baseBuild = checked((int)replay.Header.Version.BaseBuild);
        _protocolBuild = replay.Protocol.BaseBuild;
    }

    public static ReplayReader Open(string path, BuildFallback fallback = BuildFallback.None)
        => Create(() => S2Replay.Open(path, Options(fallback)));

    public static ReplayReader Open(Stream stream, bool leaveOpen = false, BuildFallback fallback = BuildFallback.None)
        => Create(() => S2Replay.Open(stream, leaveOpen, Options(fallback)));

    public ReplayInfo Info
    {
        get
        {
            ThrowIfDisposed();
            if (_info is null)
            {
                try
                {
                    _info = ReplayMetadataReader.Read(_replay);
                }
                catch (Exception ex) when (IsCorruption(ex))
                {
                    throw Corrupted(_baseBuild, ex);
                }
            }

            return _info;
        }
    }

    public int BaseBuild
    {
        get
        {
            ThrowIfDisposed();
            return _baseBuild;
        }
    }

    public int ProtocolBuild
    {
        get
        {
            ThrowIfDisposed();
            return _protocolBuild;
        }
    }

    public bool CanReadGameEvents => CanRead(23260);

    public bool CanReadMessageEvents => CanRead(23260);

    public bool CanReadTrackerEvents => CanRead(24944);

    public IEnumerable<ReplayEvent> ReadGameEvents()
    {
        Require(ReplayEventKind.Game, CanReadGameEvents);
        return Enumerate(
            () => _replay.ReadGameEvents(),
            e => new ReplayEvent(ReplayEventKind.Game, e.EventId, e.EventName, e.GameLoop, e.UserId, e.Body));
    }

    public IEnumerable<ReplayEvent> ReadTrackerEvents()
    {
        Require(ReplayEventKind.Tracker, CanReadTrackerEvents);
        return Enumerate(
            () => _replay.ReadTrackerEvents(),
            e => new ReplayEvent(ReplayEventKind.Tracker, e.EventId, e.EventName, e.GameLoop, null, e.Body));
    }

    public IEnumerable<ReplayEvent> ReadMessageEvents()
    {
        Require(ReplayEventKind.Message, CanReadMessageEvents);
        return Enumerate(
            () => _replay.ReadMessageEvents(),
            e => new ReplayEvent(ReplayEventKind.Message, e.EventId, e.EventName, e.GameLoop, e.UserId, e.Body));
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _replay.Dispose();
    }

    private static ReplayReader Create(Func<S2Replay> open)
    {
        S2Replay replay;
        try
        {
            replay = open();
        }
        catch (UnsupportedProtocolException ex)
        {
            throw new ReplayLoadException(
                ReplayLoadFailure.UnsupportedBuild, ex.BaseBuild, $"Build {ex.BaseBuild} is not supported.", ex);
        }
        catch (Exception ex) when (ex is CorruptedReplayException or InvalidDataException)
        {
            throw Corrupted(null, ex);
        }

        try
        {
            return new ReplayReader(replay);
        }
        catch
        {
            replay.Dispose();
            throw;
        }
    }

    private static ProtocolResolveOptions Options(BuildFallback fallback) => new()
    {
        Fallback = fallback switch
        {
            BuildFallback.NearestLower => ProtocolFallback.NearestLower,
            BuildFallback.Latest => ProtocolFallback.Latest,
            _ => ProtocolFallback.None,
        },
    };

    private static bool IsCorruption(Exception ex)
        => ex is CorruptedReplayException or InvalidDataException or FileNotFoundException;

    private static ReplayLoadException Corrupted(int? baseBuild, Exception inner)
        => new(ReplayLoadFailure.Corrupted, baseBuild, "The replay is corrupted: " + inner.Message, inner);

    private bool CanRead(int boundary)
    {
        ThrowIfDisposed();
        return _baseBuild > boundary && _protocolBuild > boundary;
    }

    private void Require(ReplayEventKind kind, bool canRead)
    {
        if (!canRead)
        {
            throw new ReplayEventsUnavailableException(kind, _baseBuild);
        }
    }

    private void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(_disposed, this);

    private IEnumerable<ReplayEvent> Enumerate<T>(Func<IEnumerable<T>> open, Func<T, ReplayEvent> map)
    {
        IEnumerator<T> enumerator;
        try
        {
            enumerator = open().GetEnumerator();
        }
        catch (Exception ex) when (IsCorruption(ex))
        {
            throw Corrupted(_baseBuild, ex);
        }

        using (enumerator)
        {
            while (true)
            {
                T current;
                try
                {
                    if (!enumerator.MoveNext())
                    {
                        yield break;
                    }

                    current = enumerator.Current;
                }
                catch (Exception ex) when (IsCorruption(ex))
                {
                    throw Corrupted(_baseBuild, ex);
                }

                yield return map(current);
            }
        }
    }
}
