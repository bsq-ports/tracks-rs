using System;

namespace TracksRs
{
    /// <summary>
    /// Base class for managed wrappers around native pointers. The wrapper keeps
    /// the object that owns the pointer alive (for pointers borrowed from a
    /// track/holder) and frees the pointer on <see cref="IDisposable.Dispose"/> when it owns
    /// it. Disposing twice is a no-op.
    /// </summary>
    public abstract class TracksNativeObject : IDisposable
    {
        private IntPtr _handle;
        private bool _ownsHandle;
        private readonly TracksNativeObject? _keepAlive;
        private bool _disposed;

        private protected TracksNativeObject(IntPtr handle, bool ownsHandle, TracksNativeObject? keepAlive = null)
        {
            _handle = handle;
            _ownsHandle = ownsHandle;
            _keepAlive = keepAlive;
        }

        /// <summary>True once this wrapper has been disposed.</summary>
        public bool IsDisposed => _disposed || _handle == IntPtr.Zero;

        /// <summary>
        /// The native pointer. Throws once disposed.
        /// </summary>
        /// <remarks>
        /// After the call that receives this pointer, call <c>GC.KeepAlive</c> on its
        /// wrapper. Without that, the wrapper can become unreachable once the pointer
        /// has been read, and its finalizer may free the native object while the call
        /// is still using it. The same applies to <see cref="DangerousHandle"/>.
        /// </remarks>
        internal IntPtr Handle
        {
            get
            {
                if (_disposed || _handle == IntPtr.Zero)
                {
                    throw new ObjectDisposedException(GetType().FullName);
                }
                return _handle;
            }
        }

        internal IntPtr DangerousHandle => _handle;

        internal void RelinquishOwnership()
        {
            _ownsHandle = false;
        }

        /// <summary>
        /// Hand the native pointer over to another owner (the tracks holder takes
        /// ownership of tracks). The wrapper is marked disposed without freeing.
        /// </summary>
        internal IntPtr TransferNativeOwnership()
        {
            if (_disposed || _handle == IntPtr.Zero)
            {
                throw new ObjectDisposedException(GetType().FullName);
            }

            var handle = _handle;
            _handle = IntPtr.Zero;
            _ownsHandle = false;
            _disposed = true;
            return handle;
        }

        protected abstract void DestroyNative(IntPtr handle);

        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        private protected virtual void Dispose(bool disposing)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            var handle = _handle;
            _handle = IntPtr.Zero;

            if (_ownsHandle && handle != IntPtr.Zero && !TracksRuntime.IsShutdown)
            {
                DestroyNative(handle);
            }
        }

        ~TracksNativeObject()
        {
            if (_ownsHandle && _handle != IntPtr.Zero && !TracksRuntime.IsShutdown)
            {
                try
                {
                    DestroyNative(_handle);
                }
                catch
                {
                    // Never let a finalizer escape; leaking is preferable to crashing.
                }
            }
        }
    }

    /// <summary>Easing helpers mirrored from the native library.</summary>
    public static class Easings
    {
        /// <summary>Number of available easing functions.</summary>
        public static int Count => Interop.NativeMethods.get_easing_function_count();

        /// <summary>Evaluate an easing function at <paramref name="t"/>.</summary>
        public static float Evaluate(Easing easing, float t)
        {
            var result = Interop.NativeMethods.interpolate_easing((Interop.NativeEasing)easing, t);
            TracksRuntime.CheckError();
            return result;
        }

        /// <summary>Look up an easing function by index, falling back to linear.</summary>
        public static Easing FromIndex(int index)
        {
            var result = (Easing)Interop.NativeMethods.get_easing_function_by_index(index);
            TracksRuntime.CheckError();
            return result;
        }
    }
}
