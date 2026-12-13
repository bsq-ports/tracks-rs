using System;
using System.Runtime.InteropServices;
using TracksRs.Interop;

#if NETSTANDARD
using ArgumentNullException = TracksRs.Compat.ArgumentNullExceptionCompat;
#endif

namespace TracksRs;

/// <summary>
/// One request for the <see cref="TimelineCoroutineManager"/> batch queries: a track, the song time
/// to evaluate its events at and, for path queries, the object's lifetime time (0 to 1) on the path.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public readonly struct TimelineQuery
{
    // Same layout as the native CTimelineQuery: an 8-byte key, then the two times.
    public readonly TrackKey TrackKey;
    public readonly float SongTime;
    public readonly float PathTime;

    public TimelineQuery(TrackKey trackKey, float songTime, float pathTime = 0f)
    {
        TrackKey = trackKey;
        SongTime = songTime;
        PathTime = pathTime;
    }
}

public sealed partial class TimelineCoroutineManager
{
    /// <summary>
    /// Evaluate the value properties of many (track, song time) pairs in one native call:
    /// <paramref name="results"/>[i] receives what <see cref="Apply"/> at
    /// <paramref name="queries"/>[i].SongTime would leave in that track's built-in properties.
    /// A property that no event targets, or whose active event has no point data, is empty.
    /// Nothing is written to any track, so any times can be mixed in one batch.
    /// </summary>
    /// <remarks>Native code writes straight into <paramref name="results"/>; reuse it and nothing is allocated.</remarks>
    public unsafe void GetValues(TimelineQuery[] queries, TrackValues[] results, int count, BaseProviderContext context)
    {
        ArgumentNullException.ThrowIfNull(queries);
        ArgumentNullException.ThrowIfNull(results);
        ArgumentNullException.ThrowIfNull(context);
        TracksHolder.CheckCount(count, queries.Length, results.Length);
        fixed (TimelineQuery* queriesPtr = queries)
        fixed (TrackValues* outputPtr = results)
        {
            GetValues(queriesPtr, outputPtr, count, context);
        }
    }

    /// <summary>
    /// Sample the path properties of many (track, song time, lifetime) triples in one native call:
    /// <paramref name="results"/>[i] receives each path's blend state at
    /// <paramref name="queries"/>[i].SongTime, sampled at <paramref name="queries"/>[i].PathTime,
    /// as <see cref="PathInterpolate"/> gives it for one property.
    /// </summary>
    /// <remarks>Native code writes straight into <paramref name="results"/>; reuse it and nothing is allocated.</remarks>
    public unsafe void GetPathValues(TimelineQuery[] queries, TrackPathValues[] results, int count,
        BaseProviderContext context)
    {
        ArgumentNullException.ThrowIfNull(queries);
        ArgumentNullException.ThrowIfNull(results);
        ArgumentNullException.ThrowIfNull(context);
        TracksHolder.CheckCount(count, queries.Length, results.Length);
        fixed (TimelineQuery* queriesPtr = queries)
        fixed (TrackPathValues* outputPtr = results)
        {
            GetPathValues(queriesPtr, outputPtr, count, context);
        }
    }

#if !NETSTANDARD2_0
    /// <summary>Span form of <see cref="GetValues(TimelineQuery[], TrackValues[], int, BaseProviderContext)"/>.</summary>
    /// <exception cref="ArgumentException"><paramref name="results"/> is shorter than <paramref name="queries"/>.</exception>
    public unsafe void GetValues(ReadOnlySpan<TimelineQuery> queries, Span<TrackValues> results,
        BaseProviderContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        TracksHolder.CheckCount(queries.Length, queries.Length, results.Length);
        fixed (TimelineQuery* queriesPtr = queries)
        fixed (TrackValues* outputPtr = results)
        {
            GetValues(queriesPtr, outputPtr, queries.Length, context);
        }
    }

    /// <summary>Span form of <see cref="GetPathValues(TimelineQuery[], TrackPathValues[], int, BaseProviderContext)"/>.</summary>
    /// <exception cref="ArgumentException"><paramref name="results"/> is shorter than <paramref name="queries"/>.</exception>
    public unsafe void GetPathValues(ReadOnlySpan<TimelineQuery> queries, Span<TrackPathValues> results,
        BaseProviderContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        TracksHolder.CheckCount(queries.Length, queries.Length, results.Length);
        fixed (TimelineQuery* queriesPtr = queries)
        fixed (TrackPathValues* outputPtr = results)
        {
            GetPathValues(queriesPtr, outputPtr, queries.Length, context);
        }
    }
#endif

    private unsafe void GetValues(TimelineQuery* queries, TrackValues* results, int count, BaseProviderContext context)
    {
        if (count == 0)
        {
            return;
        }

        // TimelineQuery matches NativeTimelineQuery, and TrackValues wraps the native values struct alone.
        NativeMethods.timeline_get_values_batch(
            Handle, (NativeTimelineQuery*)queries, new UIntPtr((uint)count), context.Handle,
            (NativeCPropertiesValues*)results);
        GC.KeepAlive(this);
        GC.KeepAlive(context);
        TracksRuntime.CheckError();
    }

    private unsafe void GetPathValues(TimelineQuery* queries, TrackPathValues* results, int count,
        BaseProviderContext context)
    {
        if (count == 0)
        {
            return;
        }

        NativeMethods.timeline_get_path_values_batch(
            Handle, (NativeTimelineQuery*)queries, new UIntPtr((uint)count), context.Handle,
            (NativeCPathPropertiesValues*)results);
        GC.KeepAlive(this);
        GC.KeepAlive(context);
        TracksRuntime.CheckError();
    }
}
