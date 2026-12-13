using System;
using System.Numerics;
using System.Runtime.InteropServices;
using TracksRs.Interop;

#if NETSTANDARD
using ArgumentNullException = TracksRs.Compat.ArgumentNullExceptionCompat;
#endif

namespace TracksRs;

/// <summary>
/// One path sample request for <see cref="TracksHolder.GetPathValues(PathQuery[], TrackPathValues[], int, BaseProviderContext)"/>:
/// the track to sample and the object's lifetime time (0 to 1) on it.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public readonly struct PathQuery
{
    // Same layout as the native CPathQuery: an 8-byte key, then the time.
    public readonly TrackKey TrackKey;
    public readonly float Time;

    public PathQuery(TrackKey trackKey, float time)
    {
        TrackKey = trackKey;
        Time = time;
    }
}

public sealed partial class TracksHolder
{
    /// <summary>
    /// Copy the current values of many tracks, looked up by key, in one native call:
    /// <paramref name="results"/>[i] receives the values of <paramref name="keys"/>[i],
    /// for i below <paramref name="count"/>. A null or unknown key yields empty values.
    /// </summary>
    /// <remarks>Native code writes straight into <paramref name="results"/>; reuse it every frame and nothing is allocated.</remarks>
    public unsafe void GetValues(TrackKey[] keys, TrackValues[] results, int count)
    {
        ArgumentNullException.ThrowIfNull(keys);
        ArgumentNullException.ThrowIfNull(results);
        CheckCount(count, keys.Length, results.Length);
        fixed (TrackKey* keysPtr = keys)
        fixed (TrackValues* outputPtr = results)
        {
            GetValues(keysPtr, outputPtr, count);
        }
    }

    /// <summary>
    /// Interpolate the path properties of many (track, time) pairs in one native call, across
    /// any number of tracks: <paramref name="results"/>[i] receives the values of
    /// <paramref name="queries"/>[i], for i below <paramref name="count"/>.
    /// A null or unknown key yields empty values.
    /// </summary>
    /// <remarks>Native code writes straight into <paramref name="results"/>; reuse it every frame and nothing is allocated.</remarks>
    public unsafe void GetPathValues(PathQuery[] queries, TrackPathValues[] results, int count, BaseProviderContext context)
    {
        ArgumentNullException.ThrowIfNull(queries);
        ArgumentNullException.ThrowIfNull(results);
        ArgumentNullException.ThrowIfNull(context);
        CheckCount(count, queries.Length, results.Length);
        fixed (PathQuery* queriesPtr = queries)
        fixed (TrackPathValues* outputPtr = results)
        {
            GetPathValues(queriesPtr, outputPtr, count, context);
        }
    }

#if !NETSTANDARD2_0
    /// <summary>
    /// Span form of <see cref="GetValues(TrackKey[], TrackValues[], int)"/>:
    /// <paramref name="results"/>[i] receives the values of <paramref name="keys"/>[i].
    /// </summary>
    /// <exception cref="ArgumentException"><paramref name="results"/> is shorter than <paramref name="keys"/>.</exception>
    public unsafe void GetValues(ReadOnlySpan<TrackKey> keys, Span<TrackValues> results)
    {
        CheckCount(keys.Length, keys.Length, results.Length);
        fixed (TrackKey* keysPtr = keys)
        fixed (TrackValues* outputPtr = results)
        {
            GetValues(keysPtr, outputPtr, keys.Length);
        }
    }

    /// <summary>
    /// Span form of <see cref="GetPathValues(PathQuery[], TrackPathValues[], int, BaseProviderContext)"/>:
    /// <paramref name="results"/>[i] receives the values of <paramref name="queries"/>[i].
    /// </summary>
    /// <exception cref="ArgumentException"><paramref name="results"/> is shorter than <paramref name="queries"/>.</exception>
    public unsafe void GetPathValues(ReadOnlySpan<PathQuery> queries, Span<TrackPathValues> results, BaseProviderContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        CheckCount(queries.Length, queries.Length, results.Length);
        fixed (PathQuery* queriesPtr = queries)
        fixed (TrackPathValues* outputPtr = results)
        {
            GetPathValues(queriesPtr, outputPtr, queries.Length, context);
        }
    }
#endif

    private unsafe void GetValues(TrackKey* keys, TrackValues* results, int count)
    {
        if (count == 0)
        {
            return;
        }

        // TrackKey and TrackValues wrap the native key and values structs alone, so the layouts match.
        NativeMethods.tracks_holder_get_properties_values_batch(
            Handle, (NativeTrackKey*)keys, new UIntPtr((uint)count), (NativeCPropertiesValues*)results);
        GC.KeepAlive(this);
        TracksRuntime.CheckError();
    }

    private unsafe void GetPathValues(PathQuery* queries, TrackPathValues* results, int count, BaseProviderContext context)
    {
        if (count == 0)
        {
            return;
        }

        // PathQuery matches NativePathQuery, and TrackPathValues wraps the native values struct alone.
        NativeMethods.tracks_holder_get_path_properties_values_batch(
            Handle, (NativePathQuery*)queries, new UIntPtr((uint)count), context.Handle,
            (NativeCPathPropertiesValues*)results);
        GC.KeepAlive(this);
        GC.KeepAlive(context);
        TracksRuntime.CheckError();
    }

    internal static void CheckCount(int count, int inputLength, int outputLength)
    {
        if (count < 0 || count > inputLength || count > outputLength)
        {
            throw new ArgumentOutOfRangeException(nameof(count),
                "count must be between 0 and the length of both the input and the results.");
        }
    }
}

public sealed partial class TimelineCoroutineManager
{
    /// <summary>
    /// Add many events in one native call: <paramref name="ids"/>[i] receives the id of
    /// <paramref name="events"/>[i], for i below <paramref name="count"/>. A null entry
    /// receives an invalid id. When two events on one property start at the same time, the
    /// later entry wins, as with <see cref="AddEvent"/>.
    /// </summary>
    public void AddEvents(float bpm, EventData?[] events, EventId[] ids, int count)
    {
        ArgumentNullException.ThrowIfNull(events);
        ArgumentNullException.ThrowIfNull(ids);
        TracksHolder.CheckCount(count, events.Length, ids.Length);
        AddEventsCore(bpm, events, 0, ids, count);
    }

#if !NETSTANDARD2_0
    /// <summary>
    /// Span form of <see cref="AddEvents(float, EventData[], EventId[], int)"/>.
    /// </summary>
    public unsafe void AddEvents(float bpm, ReadOnlySpan<EventData?> events, Span<EventId> ids)
    {
        TracksHolder.CheckCount(events.Length, events.Length, ids.Length);
        if (events.Length == 0)
        {
            return;
        }

        var pointers = BatchScratch.Pointers(events.Length);
        for (var i = 0; i < events.Length; i++)
        {
            pointers[i] = events[i]?.Handle ?? IntPtr.Zero;
        }

        fixed (IntPtr* eventsPtr = pointers)
        fixed (EventId* idsPtr = ids)
        {
            NativeMethods.timeline_add_events(
                Handle, bpm, eventsPtr, new UIntPtr((uint)events.Length), (NativeCEventId*)idsPtr);
        }
        // Keep every event alive until the native side has cloned it.
        for (var i = 0; i < events.Length; i++)
        {
            GC.KeepAlive(events[i]);
        }
        GC.KeepAlive(this);
        TracksRuntime.CheckError();
    }
#endif

    private unsafe void AddEventsCore(float bpm, EventData?[] events, int start, EventId[] ids, int count)
    {
        if (count == 0)
        {
            return;
        }

        var pointers = BatchScratch.Pointers(count);
        for (var i = 0; i < count; i++)
        {
            pointers[i] = events[start + i]?.Handle ?? IntPtr.Zero;
        }

        // EventId matches NativeCEventId: a key, then the id.
        fixed (IntPtr* eventsPtr = pointers)
        fixed (EventId* idsPtr = ids)
        {
            NativeMethods.timeline_add_events(
                Handle, bpm, eventsPtr, new UIntPtr((uint)count), (NativeCEventId*)idsPtr);
        }
        // The array references every event, so keeping it alive keeps their handles valid.
        GC.KeepAlive(events);
        GC.KeepAlive(this);
        TracksRuntime.CheckError();
    }
}

#if !NETSTANDARD2_0
public sealed partial class Track
{
    /// <summary>
    /// Span form of <see cref="GetPathValues(float[], TrackPathValues[], int, BaseProviderContext)"/>:
    /// <paramref name="results"/>[i] receives the values at <paramref name="times"/>[i].
    /// </summary>
    public unsafe void GetPathValues(ReadOnlySpan<float> times, Span<TrackPathValues> results, BaseProviderContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        TracksHolder.CheckCount(times.Length, times.Length, results.Length);
        if (times.Length == 0)
        {
            return;
        }

        fixed (float* timesPtr = times)
        fixed (TrackPathValues* outputPtr = results)
        {
            NativeMethods.track_get_path_properties_values_batch(
                Handle, timesPtr, new UIntPtr((uint)times.Length), context.Handle,
                (NativeCPathPropertiesValues*)outputPtr);
        }
        GC.KeepAlive(this);
        GC.KeepAlive(context);
        TracksRuntime.CheckError();
    }
}

public sealed partial class PathPropertiesMap
{
    /// <summary>
    /// Span form of <see cref="GetValues(PathPropertiesMap[], float[], TrackPathValues[], int, BaseProviderContext)"/>:
    /// <paramref name="results"/>[i] receives the values of <paramref name="maps"/>[i] at
    /// <paramref name="times"/>[i]. Null maps yield empty values.
    /// </summary>
    public static unsafe void GetValues(
        ReadOnlySpan<PathPropertiesMap?> maps,
        ReadOnlySpan<float> times,
        Span<TrackPathValues> results,
        BaseProviderContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (times.Length != maps.Length)
        {
            throw new ArgumentException("maps and times must have the same length.", nameof(times));
        }
        TracksHolder.CheckCount(maps.Length, maps.Length, results.Length);
        if (maps.Length == 0)
        {
            return;
        }

        var pointers = BatchScratch.Pointers(maps.Length);
        for (var i = 0; i < maps.Length; i++)
        {
            pointers[i] = maps[i]?.Handle ?? IntPtr.Zero;
        }

        fixed (IntPtr* mapsPtr = pointers)
        fixed (float* timesPtr = times)
        fixed (TrackPathValues* outputPtr = results)
        {
            NativeMethods.path_properties_maps_get_values_batch(
                mapsPtr, timesPtr, new UIntPtr((uint)maps.Length), context.Handle,
                (NativeCPathPropertiesValues*)outputPtr);
        }
        for (var i = 0; i < maps.Length; i++)
        {
            GC.KeepAlive(maps[i]);
        }
        GC.KeepAlive(context);
        TracksRuntime.CheckError();
    }
}

public sealed partial class FloatPointDefinition
{
    /// <summary>Sample the definition at every time in <paramref name="times"/>, writing into <paramref name="results"/>.</summary>
    public unsafe void InterpolateBatch(ReadOnlySpan<float> times, Span<float> results, BaseProviderContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        TracksHolder.CheckCount(times.Length, times.Length, results.Length);
        if (times.Length == 0) return;
        fixed (float* timesPtr = times)
        fixed (float* outputPtr = results)
        {
            NativeMethods.tracks_interpolate_float_batch(
                Handle, timesPtr, outputPtr, new UIntPtr((uint)times.Length), context.Handle);
        }
        GC.KeepAlive(this);
        GC.KeepAlive(context);
        TracksRuntime.CheckError();
    }
}

public sealed partial class Vector3PointDefinition
{
    /// <summary>Sample the definition at every time in <paramref name="times"/>, writing into <paramref name="results"/>.</summary>
    public unsafe void InterpolateBatch(ReadOnlySpan<float> times, Span<Vector3> results, BaseProviderContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        TracksHolder.CheckCount(times.Length, times.Length, results.Length);
        if (times.Length == 0) return;
        // NativeWrapVec3 and System.Numerics.Vector3 are both three sequential floats.
        fixed (float* timesPtr = times)
        fixed (Vector3* outputPtr = results)
        {
            NativeMethods.tracks_interpolate_vector3_batch(
                Handle, timesPtr, (NativeWrapVec3*)outputPtr, new UIntPtr((uint)times.Length), context.Handle);
        }
        GC.KeepAlive(this);
        GC.KeepAlive(context);
        TracksRuntime.CheckError();
    }
}

public sealed partial class Vector4PointDefinition
{
    /// <summary>Sample the definition at every time in <paramref name="times"/>, writing into <paramref name="results"/>.</summary>
    public unsafe void InterpolateBatch(ReadOnlySpan<float> times, Span<Vector4> results, BaseProviderContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        TracksHolder.CheckCount(times.Length, times.Length, results.Length);
        if (times.Length == 0) return;
        // NativeWrapVec4 and System.Numerics.Vector4 are both four sequential floats.
        fixed (float* timesPtr = times)
        fixed (Vector4* outputPtr = results)
        {
            NativeMethods.tracks_interpolate_vector4_batch(
                Handle, timesPtr, (NativeWrapVec4*)outputPtr, new UIntPtr((uint)times.Length), context.Handle);
        }
        GC.KeepAlive(this);
        GC.KeepAlive(context);
        TracksRuntime.CheckError();
    }
}

public sealed partial class QuaternionPointDefinition
{
    /// <summary>Sample the definition at every time in <paramref name="times"/>, writing into <paramref name="results"/>.</summary>
    public unsafe void InterpolateBatch(ReadOnlySpan<float> times, Span<Quaternion> results, BaseProviderContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        TracksHolder.CheckCount(times.Length, times.Length, results.Length);
        if (times.Length == 0) return;
        // NativeWrapQuat and System.Numerics.Quaternion are both X, Y, Z, W floats.
        fixed (float* timesPtr = times)
        fixed (Quaternion* outputPtr = results)
        {
            NativeMethods.tracks_interpolate_quat_batch(
                Handle, timesPtr, (NativeWrapQuat*)outputPtr, new UIntPtr((uint)times.Length), context.Handle);
        }
        GC.KeepAlive(this);
        GC.KeepAlive(context);
        TracksRuntime.CheckError();
    }
}
#endif
