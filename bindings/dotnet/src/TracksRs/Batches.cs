using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using TracksRs.Interop;

#if NETSTANDARD2_0
using ArgumentNullException = TracksRs.Compat.ArgumentNullExceptionCompat;
#endif

namespace TracksRs
{
    /// <summary>
    /// Reads the value properties of a fixed set of tracks in one native call.
    /// Build it once (for example after loading a map) and call <see cref="Update"/>
    /// every frame: nothing is allocated after construction.
    /// </summary>
    /// <remarks>
    /// Native code writes straight into the batch's <see cref="TrackValues"/> array, and the
    /// indexer returns a read-only reference into it, so neither copies the values. The next
    /// <see cref="Update"/> overwrites them; copy an entry (assign it to a variable) to keep it.
    /// </remarks>
    public sealed class TrackValuesBatch
    {
        private readonly Track[] _tracks;
        private readonly IntPtr[] _handles;
        private readonly TrackValues[] _values;

        /// <summary>Create a batch over <paramref name="tracks"/>, in that order.</summary>
        public TrackValuesBatch(IEnumerable<Track> tracks)
        {
            ArgumentNullException.ThrowIfNull(tracks);
            _tracks = new List<Track>(tracks).ToArray();
            foreach (var track in _tracks)
            {
                ArgumentNullException.ThrowIfNull(track);
            }

            _handles = new IntPtr[_tracks.Length];
            _values = new TrackValues[_tracks.Length];
        }

        /// <summary>Number of tracks in the batch.</summary>
        public int Count => _tracks.Length;

        /// <summary>The track at <paramref name="index"/>.</summary>
        public Track GetTrack(int index) => _tracks[index];

        /// <summary>
        /// Values of the track at <paramref name="index"/> as of the last <see cref="Update"/>.
        /// </summary>
        public ref readonly TrackValues this[int index] => ref _values[index];

        /// <summary>Refresh the values of every track in the batch.</summary>
        /// <exception cref="ObjectDisposedException">A track in the batch was disposed.</exception>
        public void Update()
        {
            if (_tracks.Length == 0)
            {
                return;
            }

            // Re-read each handle so a disposed track throws instead of being read after free.
            for (var i = 0; i < _tracks.Length; i++)
            {
                _handles[i] = _tracks[i].Handle;
            }

            unsafe
            {
                // `fixed` pins both arrays while native code reads and writes them. Both hold
                // Count elements, the length passed in; native code keeps no pointer.
                // TrackValues wraps NativeCPropertiesValues alone, so the layouts match.
                fixed (IntPtr* tracksPtr = _handles)
                fixed (TrackValues* outputPtr = _values)
                {
                    NativeMethods.tracks_get_properties_values_batch(
                        tracksPtr, new UIntPtr((uint)_handles.Length), (NativeCPropertiesValues*)outputPtr);
                }
            }
            // _tracks references every track, so keeping this alive keeps their handles valid.
            GC.KeepAlive(this);
            TracksRuntime.CheckError();
        }
    }

    /// <summary>
    /// A fixed list of base value names (such as <c>baseSongTime</c> or
    /// <c>baseHeadPosition</c>) whose values are set together with
    /// <see cref="BaseProviderContext.SetValues"/>, in one native call.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The batch is two parallel arrays: the names given to the constructor and one value
    /// slot per name, so slot <c>i</c> (<c>batch[i]</c>) belongs to <see cref="GetName"/>(i).
    /// The names are converted to UTF-8 C strings once, here, instead of on every call.
    /// <see cref="BaseProviderContext.SetValues"/> passes both arrays to native code in one
    /// call, which sets each name in turn (it still looks every name up, as
    /// <see cref="BaseProviderContext.SetValue"/> does).
    /// </para>
    /// <para>
    /// Slots that were never assigned, or were cleared with <see cref="Clear"/>, are skipped.
    /// Assigned slots keep their value and are sent again by the next call. Dispose the batch
    /// to free the native copies of the names.
    /// </para>
    /// <para>
    /// For a single value the saving is negligible; prefer
    /// <see cref="BaseProviderContext.SetFloat"/>. A batch pays off when several values change
    /// every frame, such as head and hand transforms.
    /// </para>
    /// </remarks>
    public sealed class BaseValueBatch : IDisposable
    {
        private readonly string[] _names;
        private readonly IntPtr[] _namePointers;
        private readonly NativeWrapBaseValue[] _values;
        private bool _disposed;

        /// <summary>Create a batch for <paramref name="names"/>, in that order.</summary>
        public BaseValueBatch(params string[] names)
        {
            ArgumentNullException.ThrowIfNull(names);
            _names = (string[])names.Clone();
            _namePointers = new IntPtr[_names.Length];
            _values = new NativeWrapBaseValue[_names.Length];
            try
            {
                for (var i = 0; i < _names.Length; i++)
                {
                    ArgumentNullException.ThrowIfNull(_names[i]);
                    _namePointers[i] = NativeString.AllocUtf8(_names[i]);
                    _values[i].Type = NativeWrapBaseValueType.Unknown;
                }
            }
            catch
            {
                FreeNames();
                throw;
            }
        }

        /// <summary>Number of names in the batch.</summary>
        public int Count => _names.Length;

        /// <summary>The name at <paramref name="index"/>.</summary>
        public string GetName(int index) => _names[index];

        /// <summary>
        /// The value at <paramref name="index"/>. Floats and vectors convert implicitly,
        /// so <c>batch[0] = songTime;</c> works.
        /// </summary>
        public TracksValue this[int index]
        {
            get => TracksValue.FromNative(_values[index]);
            set => _values[index] = value.ToNative();
        }

        /// <summary>Mark every slot as unset, so the next call changes nothing until assigned.</summary>
        public void Clear()
        {
            for (var i = 0; i < _values.Length; i++)
            {
                _values[i].Type = NativeWrapBaseValueType.Unknown;
            }
        }

        internal unsafe void Apply(IntPtr context)
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(BaseValueBatch));
            }

            // `fixed` pins both arrays while native code reads them. Both hold Count elements,
            // the length passed in; native code keeps no pointer.
            fixed (IntPtr* namesPtr = _namePointers)
            fixed (NativeWrapBaseValue* valuesPtr = _values)
            {
                NativeMethods.base_provider_context_set_values(
                    context, namesPtr, valuesPtr, new UIntPtr((uint)_values.Length));
            }
        }

        public void Dispose()
        {
            _disposed = true;
            FreeNames();
            GC.SuppressFinalize(this);
        }

        // Frees only managed-heap allocations (HGlobal), never calls into the library, so it
        // is safe to run from the finalizer even after TracksRuntime.Shutdown.
        ~BaseValueBatch() => FreeNames();

        private void FreeNames()
        {
            for (var i = 0; i < _namePointers.Length; i++)
            {
                if (_namePointers[i] != IntPtr.Zero)
                {
                    Marshal.FreeHGlobal(_namePointers[i]);
                    _namePointers[i] = IntPtr.Zero;
                }
            }
        }
    }
}
