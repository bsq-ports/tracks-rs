using System;

namespace TracksRs.Interop
{
    /// <summary>
    /// Lets <see cref="TracksRuntime.CheckError"/> skip the native error-slot call after
    /// a successful call. The library bumps a shared counter whenever any thread records
    /// an error; a thread whose last-seen value still matches cannot have a pending error.
    /// </summary>
    /// <remarks>
    /// This is a separate class so the counter is looked up on the first error check,
    /// after a native call has loaded the library, and never earlier (for example before
    /// <c>TracksRuntime.UseNativeLibrary</c> has installed its resolver).
    /// </remarks>
    internal static class ErrorGeneration
    {
        private static readonly IntPtr Counter = NativeMethods.tracks_rs_error_generation();

        [ThreadStatic]
        private static int _seen;

        // An explicit static constructor keeps the type lazy (no beforefieldinit).
        static ErrorGeneration() { }

        /// <summary>
        /// True if an error may have been recorded since this thread last checked.
        /// </summary>
        internal static unsafe bool Changed()
        {
            if (Counter == IntPtr.Zero)
            {
                return true;
            }

            // Unsafe: Counter points to a 32-bit counter the library keeps for its whole
            // lifetime; a volatile read sees updates made by native code on any thread.
            var current = System.Threading.Volatile.Read(ref *(int*)Counter);
            if (current == _seen)
            {
                return false;
            }
            _seen = current;
            return true;
        }
    }
}
