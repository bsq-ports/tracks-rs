using System;
using TracksRs.Interop;

#if NETSTANDARD2_0
using ArgumentNullException = TracksRs.Compat.ArgumentNullExceptionCompat;
#endif

namespace TracksRs
{
    /// <summary>
    /// Owns a set of <see cref="Track"/> objects keyed by name and track key.
    /// Adding a track transfers ownership of the track to the holder. Tracks
    /// returned by the holder are borrowed and invalidated by later mutation.
    /// </summary>
    public sealed class TracksHolder : TracksNativeObject
    {
        public TracksHolder() : base(CreateHolder(), true) { }

        private static IntPtr CreateHolder()
        {
            var pointer = NativeMethods.tracks_holder_create();
            TracksRuntime.CheckError();
            if (pointer == IntPtr.Zero)
            {
                throw new TracksException("Failed to create a native TracksHolder.");
            }
            return pointer;
        }

        protected override void DestroyNative(IntPtr handle) => NativeMethods.tracks_holder_destroy(handle);

        /// <summary>Number of tracks currently in the holder.</summary>
        public ulong Count
        {
            get
            {
                var count = NativeMethods.tracks_holder_count(Handle);
                GC.KeepAlive(this);
                TracksRuntime.CheckError();
                return count.ToUInt64();
            }
        }

        /// <summary>
        /// Add a track and return its key. Ownership of <paramref name="track"/>
        /// moves to the holder. Duplicate names are rejected with a
        /// <see cref="TracksException"/>; the track has already been consumed in
        /// that case and must not be used again.
        /// </summary>
        public TrackKey AddTrack(Track track)
        {
            ArgumentNullException.ThrowIfNull(track);

            // Ownership always moves, even if the native add fails, because the
            // Rust side takes the Box before it validates the name.
            var pointer = track.TransferNativeOwnership();
            var key = NativeMethods.tracks_holder_add_track(Handle, pointer);
            GC.KeepAlive(this);
            TracksRuntime.CheckError();

            var managed = new TrackKey(key.Value);
            if (managed.IsNull)
            {
                throw new TracksException("Failed to add the track to the holder (null key).");
            }
            return managed;
        }

        /// <summary>Get a borrowed track by key, or null when it is missing.</summary>
        public Track? TryGetTrack(TrackKey key)
        {
            var pointer = NativeMethods.tracks_holder_get_track(Handle, new NativeTrackKey(key.Value));
            GC.KeepAlive(this);
            TracksRuntime.CheckError();
            return pointer == IntPtr.Zero ? null : new Track(pointer, this);
        }

        /// <summary>Get a borrowed track by key.</summary>
        public Track GetTrack(TrackKey key)
        {
            return TryGetTrack(key)
                ?? throw new TracksException($"No track with key {key} exists in this holder.");
        }

        /// <summary>Get a borrowed mutable track by key, or null when it is missing.</summary>
        public Track? TryGetTrackMut(TrackKey key)
        {
            var pointer = NativeMethods.tracks_holder_get_track_mut(Handle, new NativeTrackKey(key.Value));
            GC.KeepAlive(this);
            TracksRuntime.CheckError();
            return pointer == IntPtr.Zero ? null : new Track(pointer, this);
        }

        /// <summary>Get a borrowed track by name, or null when it is missing.</summary>
        public Track? TryGetTrackByName(string name)
        {
            ArgumentNullException.ThrowIfNull(name);
            var pointer = NativeMethods.tracks_holder_get_track_by_name(Handle, name);
            GC.KeepAlive(this);
            TracksRuntime.CheckError();
            return pointer == IntPtr.Zero ? null : new Track(pointer, this);
        }

        /// <summary>Get a borrowed track by name.</summary>
        public Track GetTrackByName(string name)
        {
            return TryGetTrackByName(name)
                ?? throw new TracksException($"No track named '{name}' exists in this holder.");
        }

        /// <summary>Look up the key of a track by name.</summary>
        public bool TryGetTrackKey(string name, out TrackKey key)
        {
            ArgumentNullException.ThrowIfNull(name);
            var raw = NativeMethods.tracks_holder_get_track_key(Handle, name);
            GC.KeepAlive(this);
            TracksRuntime.CheckError();
            key = new TrackKey(raw.Value);
            return !key.IsNull;
        }

        /// <summary>Look up the key of a track by name.</summary>
        public TrackKey GetTrackKey(string name)
        {
            return TryGetTrackKey(name, out var key)
                ? key
                : throw new TracksException($"No track named '{name}' exists in this holder.");
        }
    }
}
