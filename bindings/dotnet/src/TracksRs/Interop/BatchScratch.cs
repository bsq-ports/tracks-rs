using System;

namespace TracksRs.Interop
{
    /// <summary>Per-thread scratch buffer for batch calls, grown on demand and reused.</summary>
    internal static class BatchScratch
    {
        [ThreadStatic] private static IntPtr[]? _pointers;

        internal static IntPtr[] Pointers(int count) =>
            _pointers != null && _pointers.Length >= count
                ? _pointers
                : _pointers = new IntPtr[Math.Max(count, 64)];

        /// <summary>Validate a (times, results, count) triple shared by the path batch APIs.</summary>
        internal static void CheckRange(float[] times, Array results, int count)
        {
            if ((uint)count > (uint)times.Length || count > results.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(count),
                    "count must be between 0 and the length of times and results.");
            }
        }
    }
}
