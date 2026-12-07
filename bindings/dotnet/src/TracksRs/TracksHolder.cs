using System;
using System.Collections.Generic;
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

        // Managed game objects and callbacks of this holder's tracks, by key (keys stay valid
        // when the holder moves a track in memory). Guarded by TrackRoots.Gate.
        private readonly Dictionary<ulong, TrackScope> _scopes = new Dictionary<ulong, TrackScope>();

        protected override void DestroyNative(IntPtr handle)
        {
            NativeMethods.tracks_holder_destroy(handle);
            TrackScope[] scopes;
            lock (TrackRoots.Gate)
            {
                scopes = new TrackScope[_scopes.Count];
                _scopes.Values.CopyTo(scopes, 0);
                _scopes.Clear();
            }
            foreach (var scope in scopes)
            {
                TrackRoots.Release(scope);
            }
        }

        /// <summary>The scope of the track at <paramref name="key"/>, created on first use.</summary>
        internal TrackScope ScopeFor(TrackKey key)
        {
            lock (TrackRoots.Gate)
            {
                if (!_scopes.TryGetValue(key.Value, out var scope))
                {
                    scope = new TrackScope(this, key);
                    _scopes[key.Value] = scope;
                }
                return scope;
            }
        }

        /// <summary>Where the track at <paramref name="key"/> currently is, without error checks.</summary>
        internal IntPtr RawTrackPointer(TrackKey key)
        {
            var pointer = NativeMethods.tracks_holder_get_track(DangerousHandle, new NativeTrackKey(key.Value));
            GC.KeepAlive(this);
            return pointer;
        }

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
            var scope = track.Scope;
            var pointer = track.TransferNativeOwnership();
            var key = NativeMethods.tracks_holder_add_track(Handle, pointer);
            GC.KeepAlive(this);
            var managed = new TrackKey(key.Value);
            try
            {
                TracksRuntime.CheckError();
                if (managed.IsNull)
                {
                    throw new TracksException("Failed to add the track to the holder (null key).");
                }
            }
            catch
            {
                // The native side dropped the rejected track, with its objects and callbacks.
                TrackRoots.Release(scope);
                throw;
            }

            // The track's objects and callbacks now belong to this holder, under its key.
            lock (TrackRoots.Gate)
            {
                scope.Owner = null;
                scope.Holder = this;
                scope.Key = managed;
                _scopes[managed.Value] = scope;
            }
            return managed;
        }

        /// <summary>Get a borrowed track by key, or null when it is missing.</summary>
        public Track? TryGetTrack(TrackKey key)
        {
            var pointer = NativeMethods.tracks_holder_get_track(Handle, new NativeTrackKey(key.Value));
            GC.KeepAlive(this);
            TracksRuntime.CheckError();
            return pointer == IntPtr.Zero ? null : new Track(pointer, this, ScopeFor(key));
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
            return pointer == IntPtr.Zero ? null : new Track(pointer, this, ScopeFor(key));
        }

        /// <summary>Get a borrowed track by name, or null when it is missing.</summary>
        public Track? TryGetTrackByName(string name)
        {
            // By key, so the track gets its scope; the key lookup is the by-name lookup.
            return TryGetTrackKey(name, out var key) ? TryGetTrack(key) : null;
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
