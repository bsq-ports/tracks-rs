using System;
using TracksRs.Interop;

#if NETSTANDARD
using ArgumentNullException = TracksRs.Compat.ArgumentNullExceptionCompat;
#endif

namespace TracksRs;

public sealed partial class BasePointDefinition
{
    [ThreadStatic] private static NativeWrapBaseValue[]? _values;
    [ThreadStatic] private static byte[]? _isLast;

    /// <summary>
    /// Interpolate many point definitions, each at its own time, in one native call:
    /// <paramref name="results"/>[i] and <paramref name="isLast"/>[i] receive what
    /// <see cref="Interpolate(float, BaseProviderContext, out bool)"/> gives for
    /// <paramref name="definitions"/>[i] at <paramref name="times"/>[i], for i below
    /// <paramref name="count"/>. A null definition yields <c>default</c> and false.
    /// </summary>
    public static void InterpolateBatch(BasePointDefinition?[] definitions, float[] times, TracksValue[] results,
        bool[] isLast, int count, BaseProviderContext context)
    {
        ArgumentNullException.ThrowIfNull(definitions);
        ArgumentNullException.ThrowIfNull(times);
        ArgumentNullException.ThrowIfNull(results);
        ArgumentNullException.ThrowIfNull(isLast);
        ArgumentNullException.ThrowIfNull(context);
        if (count < 0 || count > definitions.Length || count > times.Length || count > results.Length
            || count > isLast.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(count),
                "count must be between 0 and the length of every array.");
        }

        var pointers = BatchScratch.Pointers(count);
        for (var i = 0; i < count; i++)
        {
            pointers[i] = definitions[i]?.Handle ?? IntPtr.Zero;
        }

        unsafe
        {
            fixed (float* timesPtr = times)
            {
                InterpolateCore(pointers, timesPtr, count, context);
            }
        }

        for (var i = 0; i < count; i++)
        {
            GC.KeepAlive(definitions[i]);
            results[i] = definitions[i] == null ? default : TracksValue.FromNative(_values![i]);
            isLast[i] = _isLast![i] != 0;
        }
    }

#if !NETSTANDARD2_0
    /// <summary>Span form of <see cref="InterpolateBatch(BasePointDefinition[], float[], TracksValue[], bool[], int, BaseProviderContext)"/>.</summary>
    /// <exception cref="ArgumentException">A span is shorter than <paramref name="definitions"/>.</exception>
    public static unsafe void InterpolateBatch(ReadOnlySpan<BasePointDefinition?> definitions, ReadOnlySpan<float> times,
        Span<TracksValue> results, Span<bool> isLast, BaseProviderContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var count = definitions.Length;
        if (times.Length < count || results.Length < count || isLast.Length < count)
        {
            throw new ArgumentOutOfRangeException(nameof(definitions),
                "times, results and isLast must be at least as long as definitions.");
        }

        var pointers = BatchScratch.Pointers(count);
        for (var i = 0; i < count; i++)
        {
            pointers[i] = definitions[i]?.Handle ?? IntPtr.Zero;
        }

        fixed (float* timesPtr = times)
        {
            InterpolateCore(pointers, timesPtr, count, context);
        }

        for (var i = 0; i < count; i++)
        {
            GC.KeepAlive(definitions[i]);
            results[i] = definitions[i] == null ? default : TracksValue.FromNative(_values![i]);
            isLast[i] = _isLast![i] != 0;
        }
    }
#endif

    // Interpolates into the per-thread scratch buffers. The caller keeps the definitions alive and copies out.
    private static unsafe void InterpolateCore(IntPtr[] pointers, float* times, int count, BaseProviderContext context)
    {
        if (_values == null || _values.Length < count)
        {
            _values = new NativeWrapBaseValue[Math.Max(count, 64)];
            _isLast = new byte[_values.Length];
        }

        if (count == 0)
        {
            return;
        }

        fixed (IntPtr* pointersPtr = pointers)
        fixed (NativeWrapBaseValue* valuesPtr = _values)
        fixed (byte* lastPtr = _isLast)
        {
            NativeMethods.tracks_interpolate_base_point_definitions_batch(
                pointersPtr, times, new UIntPtr((uint)count), context.Handle, valuesPtr, lastPtr);
        }

        GC.KeepAlive(context);
        TracksRuntime.CheckError();
    }
}
