using System;
using System.Reflection;
using System.Runtime.InteropServices;
using TracksRs.Interop;

#if NETSTANDARD2_0
using ArgumentNullException = TracksRs.Compat.ArgumentNullExceptionCompat;
#endif

namespace TracksRs
{
    /// <summary>
    /// Global configuration and diagnostics for the native library.
    /// </summary>
    public static class TracksRuntime
    {
        private static bool _throwOnError = true;
        private static string? _version;

        /// <summary>
        /// When true (the default), the safe wrappers check the native error slot
        /// after every call and throw <see cref="TracksException"/> if the native
        /// code caught a Rust panic. Disable only for hot paths where you call
        /// <see cref="TryTakeError"/> yourself.
        /// </summary>
        public static bool ThrowOnError
        {
            get => _throwOnError;
            set => _throwOnError = value;
        }

        /// <summary>Version of the loaded native library.</summary>
        public static string Version
        {
            get
            {
                if (_version == null)
                {
                    var ptr = NativeMethods.tracks_rs_version();
                    _version = NativeString.FromUtf8Ptr(ptr);
                }
                return _version;
            }
        }

        /// <summary>
        /// Set before the process exits/Unity unloads the native plugin to stop
        /// finalizers from calling into an unloaded library. Objects that were not
        /// disposed explicitly are intentionally leaked instead.
        /// </summary>
        public static bool IsShutdown { get; private set; }

        /// <summary>Disable native calls from finalizers. Call from an app/editor quit hook.</summary>
        public static void Shutdown()
        {
            IsShutdown = true;
        }

        /// <summary>Clear the pending native error for the current thread.</summary>
        public static void ClearError() => NativeMethods.tracks_rs_clear_last_error();

        /// <summary>
        /// Take the pending native error for the current thread without throwing.
        /// </summary>
        public static bool TryTakeError(out string? message)
        {
            var ptr = NativeMethods.tracks_rs_take_last_error();
            if (ptr == IntPtr.Zero)
            {
                message = null;
                return false;
            }

            message = NativeString.FromUtf8Ptr(ptr);
            NativeMethods.tracks_rs_free_string(ptr);
            return true;
        }

        internal static void CheckError()
        {
            if (!_throwOnError)
            {
                return;
            }

            if (TryTakeError(out var message))
            {
                throw new TracksException(message!);
            }
        }

#if NET5_0_OR_GREATER
        private static IntPtr _customHandle;
        private static bool _resolverInstalled;

        /// <summary>
        /// Load a specific native library file and use it for all subsequent
        /// calls. On .NET (not Unity) this is useful when the library is not in
        /// the default probing path. Call before touching any other TracksRs API.
        /// </summary>
        public static void UseNativeLibrary(string path)
        {
            ArgumentNullException.ThrowIfNull(path);

            var handle = NativeLibrary.Load(path);
            _customHandle = handle;
            _version = null;

            if (!_resolverInstalled)
            {
                NativeLibrary.SetDllImportResolver(typeof(TracksRuntime).Assembly, Resolve);
                _resolverInstalled = true;
            }
        }

        private static IntPtr Resolve(string libraryName, Assembly assembly, DllImportSearchPath? searchPath)
        {
            if (libraryName == NativeMethods.LibraryName && _customHandle != IntPtr.Zero)
            {
                return _customHandle;
            }
            return IntPtr.Zero;
        }
#endif
    }

    internal static class NativeString
    {
        /// <summary>
        /// Copy a NUL-terminated UTF-8 string from native memory. Null yields an empty string.
        /// The caller keeps ownership of <paramref name="ptr"/>.
        /// </summary>
        /// <remarks>
        /// Unsafe: reads bytes through a raw pointer until it finds the terminating NUL.
        /// <paramref name="ptr"/> must be null or point to a readable, NUL-terminated buffer
        /// that stays valid until this returns, as the library's returned strings do;
        /// otherwise the scan reads past the allocation.
        /// </remarks>
        internal static unsafe string FromUtf8Ptr(IntPtr ptr)
        {
            if (ptr == IntPtr.Zero)
            {
                return string.Empty;
            }

            var bytes = (byte*)ptr;
            var length = 0;
            while (bytes[length] != 0)
            {
                length++;
            }
            return System.Text.Encoding.UTF8.GetString(bytes, length);
        }

        /// <summary>
        /// Read a UTF-8 string owned by the native library and free it with
        /// <c>tracks_rs_free_string</c>. Used for strings returned by value
        /// (for example <c>track_get_name</c>).
        /// </summary>
        internal static string FromOwnedUtf8Ptr(IntPtr ptr)
        {
            if (ptr == IntPtr.Zero)
            {
                return string.Empty;
            }

            var value = FromUtf8Ptr(ptr);
            NativeMethods.tracks_rs_free_string(ptr);
            return value;
        }
    }

    internal sealed class Utf8Handle : IDisposable
    {
        private IntPtr _pointer;

        public Utf8Handle(string? value)
        {
            if (value == null)
            {
                _pointer = IntPtr.Zero;
                return;
            }

            var bytes = System.Text.Encoding.UTF8.GetBytes(value);
            _pointer = Marshal.AllocHGlobal(bytes.Length + 1);
            Marshal.Copy(bytes, 0, _pointer, bytes.Length);
            Marshal.WriteByte(_pointer, bytes.Length, 0);
        }

        public IntPtr Pointer => _pointer;

        public void Dispose()
        {
            if (_pointer != IntPtr.Zero)
            {
                Marshal.FreeHGlobal(_pointer);
                _pointer = IntPtr.Zero;
            }
        }
    }
}
