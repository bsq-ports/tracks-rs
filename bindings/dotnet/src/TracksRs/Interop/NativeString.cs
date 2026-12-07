using System;
using System.Runtime.InteropServices;

namespace TracksRs.Interop
{
    internal static class NativeString
    {
        /// <summary>
        /// Copy <paramref name="value"/> into a new NUL-terminated UTF-8 buffer on the
        /// unmanaged heap. Free it with <see cref="Marshal.FreeHGlobal"/>.
        /// </summary>
        internal static IntPtr AllocUtf8(string value)
        {
            var bytes = System.Text.Encoding.UTF8.GetBytes(value);
            var pointer = Marshal.AllocHGlobal(bytes.Length + 1);
            Marshal.Copy(bytes, 0, pointer, bytes.Length);
            Marshal.WriteByte(pointer, bytes.Length, 0);
            return pointer;
        }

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

    /// <summary>A NUL-terminated UTF-8 copy of a string, freed on dispose.</summary>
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

            _pointer = NativeString.AllocUtf8(value);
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
