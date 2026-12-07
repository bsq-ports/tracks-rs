using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace TracksRs
{
    /// <summary>
    /// The managed game objects and callback registrations of one native track, so they
    /// stay reachable exactly as long as the track can use them.
    /// </summary>
    /// <remarks>
    /// A scope is identified by something that does not move with the native track: the
    /// owning <see cref="Track"/> wrapper while the track stands alone, then its holder and
    /// <see cref="TrackKey"/> once <see cref="TracksHolder.AddTrack"/> adopts it. A holder can
    /// move its tracks in memory and hands out a new wrapper per lookup, so neither a native
    /// pointer nor a borrowed wrapper would do.
    /// </remarks>
    internal sealed class TrackScope
    {
        // Each managed game object on the track, with the handle whose pointer the native
        // track stores, and the reverse map for turning native pointers back into objects.
        internal readonly Dictionary<object, GCHandle> Objects =
            new Dictionary<object, GCHandle>(TrackRoots.ReferenceComparer.Instance);
        internal readonly Dictionary<IntPtr, object> ByPointer = new Dictionary<IntPtr, object>();
        internal readonly List<GameObjectCallbackRegistration> Callbacks = new List<GameObjectCallbackRegistration>();

        // Exactly one of these identifies the track. Guarded by TrackRoots.Gate.
        internal Track? Owner;
        internal TracksHolder? Holder;
        internal TrackKey Key;

        internal bool Released;

        internal TrackScope(Track owner) { Owner = owner; }

        internal TrackScope(TracksHolder holder, TrackKey key)
        {
            Holder = holder;
            Key = key;
        }

        /// <summary>Where the native track is now, or zero if it is gone.</summary>
        internal IntPtr CurrentTrackPointer()
        {
            if (Holder != null)
            {
                return Holder.IsDisposed ? IntPtr.Zero : Holder.RawTrackPointer(Key);
            }
            return Owner == null || Owner.IsDisposed ? IntPtr.Zero : Owner.DangerousHandle;
        }

        /// <summary>The object whose lifetime keeps the native track alive.</summary>
        internal object? LifetimeOwner => (object?)Holder ?? Owner;
    }

    /// <summary>
    /// Keeps managed objects that native tracks point at alive, so callers never manage
    /// <see cref="GCHandle"/>s or keep callback registrations reachable themselves.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Everything is stored per track, in its <see cref="TrackScope"/>. Each managed game
    /// object gets a <see cref="GCHandle"/> for every track it is on; the handle's pointer is
    /// what that native track stores. Callback registrations are held by the scope so their
    /// delegates cannot be collected while native code can still call them.
    /// </para>
    /// <para>
    /// Every path that destroys or clears a native track (<see cref="Track"/> disposal,
    /// <see cref="Track.Reset"/>, <see cref="TracksHolder"/> disposal, a failed
    /// <see cref="TracksHolder.AddTrack"/>) releases its scope. All members are thread-safe
    /// because holders and tracks may be finalized on the finalizer thread.
    /// </para>
    /// </remarks>
    internal static class TrackRoots
    {
        internal static readonly object Gate = new object();

        /// <summary>
        /// Root <paramref name="gameObject"/> for the scope's track and return the pointer to
        /// register natively, or <see cref="IntPtr.Zero"/> if it is already on the track.
        /// </summary>
        internal static IntPtr AddObject(TrackScope scope, object gameObject)
        {
            lock (Gate)
            {
                if (scope.Released || scope.Objects.ContainsKey(gameObject))
                {
                    return IntPtr.Zero;
                }

                var handle = GCHandle.Alloc(gameObject);
                var pointer = GCHandle.ToIntPtr(handle);
                scope.Objects.Add(gameObject, handle);
                scope.ByPointer.Add(pointer, gameObject);
                return pointer;
            }
        }

        /// <summary>The pointer registered for <paramref name="gameObject"/> on the track, or zero.</summary>
        internal static IntPtr FindObject(TrackScope scope, object gameObject)
        {
            lock (Gate)
            {
                return scope.Objects.TryGetValue(gameObject, out var handle)
                    ? GCHandle.ToIntPtr(handle)
                    : IntPtr.Zero;
            }
        }

        /// <summary>
        /// Drop <paramref name="gameObject"/> from the track. Call only after native code no
        /// longer holds its pointer, because its handle is freed here.
        /// </summary>
        internal static void RemoveObject(TrackScope scope, object gameObject)
        {
            lock (Gate)
            {
                if (scope.Objects.TryGetValue(gameObject, out var handle))
                {
                    scope.Objects.Remove(gameObject);
                    scope.ByPointer.Remove(GCHandle.ToIntPtr(handle));
                    handle.Free();
                }
            }
        }

        /// <summary>The managed object behind a pointer registered on the track, if any.</summary>
        internal static bool TryResolve(TrackScope scope, IntPtr pointer, out object? gameObject)
        {
            lock (Gate)
            {
                return scope.ByPointer.TryGetValue(pointer, out gameObject);
            }
        }

        /// <summary>
        /// Map the track's native game object array (<paramref name="count"/> entries) to
        /// managed objects in one lock. Throws if a pointer was not registered as a managed object or is not a
        /// <typeparamref name="T"/>.
        /// </summary>
        internal static unsafe void Resolve<T>(TrackScope scope, Interop.NativeGameObject* source, int count, T[] output) where T : class
        {
            lock (Gate)
            {
                for (var i = 0; i < count; i++)
                {
                    if (!scope.ByPointer.TryGetValue(source[i].Ptr, out var gameObject))
                    {
                        throw new InvalidOperationException(
                            "The track has a game object registered as a raw pointer. Use GetGameObjects() for raw pointers.");
                    }
                    output[i] = gameObject as T ?? throw new InvalidCastException(
                        $"A game object on the track is a {gameObject.GetType()}, not a {typeof(T)}.");
                }
            }
        }

        internal static void AddCallback(TrackScope scope, GameObjectCallbackRegistration registration)
        {
            lock (Gate)
            {
                scope.Callbacks.Add(registration);
            }
        }

        /// <summary>
        /// Drop a callback registration. Returns false if the track was reset or destroyed since,
        /// in which case the native callback no longer exists.
        /// </summary>
        internal static bool RemoveCallback(TrackScope scope, GameObjectCallbackRegistration registration)
        {
            lock (Gate)
            {
                return scope.Callbacks.Remove(registration);
            }
        }

        /// <summary>
        /// The native track was destroyed: release its objects and callbacks, and refuse new
        /// ones. Call after the native call, never before.
        /// </summary>
        internal static void Release(TrackScope scope)
        {
            lock (Gate)
            {
                scope.Released = true;
            }
            Clear(scope);
        }

        /// <summary>
        /// The native track was reset: release its objects and mark its callback registrations
        /// as gone. The scope stays usable. Call after the native call, never before.
        /// </summary>
        internal static void Clear(TrackScope scope)
        {
            GameObjectCallbackRegistration[] callbacks;
            lock (Gate)
            {
                foreach (var handle in scope.Objects.Values)
                {
                    handle.Free();
                }
                scope.Objects.Clear();
                scope.ByPointer.Clear();
                callbacks = scope.Callbacks.ToArray();
                scope.Callbacks.Clear();
            }

            foreach (var registration in callbacks)
            {
                registration.Forget();
            }
        }

        internal sealed class ReferenceComparer : IEqualityComparer<object>
        {
            public static readonly ReferenceComparer Instance = new ReferenceComparer();
            public new bool Equals(object? x, object? y) => ReferenceEquals(x, y);
            public int GetHashCode(object obj) => RuntimeHelpers.GetHashCode(obj);
        }
    }
}
