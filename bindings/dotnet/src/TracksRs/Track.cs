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
    /// A track holds the value/path properties for one animated object and the
    /// game objects it is applied to. Tracks created directly are owned by the
    /// caller; tracks returned by <see cref="TracksHolder"/> are borrowed and
    /// become invalid when the holder is mutated or disposed.
    /// </summary>
    public sealed class Track : TracksNativeObject
    {
        /// <summary>Create a new track with the given name.</summary>
        public Track(string name = "") : base(Create(name), true)
        {
            Scope = new TrackScope(this);
        }

        /// <summary>A track borrowed from a holder, sharing the holder's scope for its key.</summary>
        internal Track(IntPtr handle, TracksHolder holder, TrackScope scope) : base(handle, false, holder)
        {
            Scope = scope;
        }

        /// <summary>The managed game objects and callbacks of this track.</summary>
        internal TrackScope Scope { get; }

        private static IntPtr Create(string name)
        {
            var pointer = NativeMethods.track_create_named(name ?? string.Empty);
            TracksRuntime.CheckError();
            if (pointer == IntPtr.Zero)
            {
                throw new TracksException("Failed to create a native Track.");
            }
            return pointer;
        }

        protected override void DestroyNative(IntPtr handle)
        {
            NativeMethods.track_destroy(handle);
            // The native objects and callbacks are gone; release what kept them reachable.
            TrackRoots.Release(Scope);
        }

        /// <summary>Name of the track. Used as the identity inside a <see cref="TracksHolder"/>.</summary>
        public string Name
        {
            get
            {
                var name = NativeMethods.track_get_name(Handle);
                GC.KeepAlive(this);
                return NativeString.FromOwnedUtf8Ptr(name);
            }
            set
            {
                ArgumentNullException.ThrowIfNull(value);
                NativeMethods.track_set_name(Handle, value);
                GC.KeepAlive(this);
                TracksRuntime.CheckError();
            }
        }

        /// <summary>Reset the track to its default state (keeps the native pointer).</summary>
        /// <remarks>Also removes every game object and game object callback.</remarks>
        public void Reset()
        {
            NativeMethods.track_reset(Handle);
            GC.KeepAlive(this);
            TrackRoots.Clear(Scope);
            TracksRuntime.CheckError();
        }

        // ---- game objects ---------------------------------------------------

        /// <summary>Register a raw game object pointer with this track.</summary>
        public void RegisterGameObject(IntPtr gameObject)
        {
            NativeMethods.track_register_game_object(Handle, new NativeGameObject(gameObject));
            GC.KeepAlive(this);
            TracksRuntime.CheckError();
        }

        /// <summary>Remove a raw game object pointer from this track.</summary>
        public void UnregisterGameObject(IntPtr gameObject)
        {
            NativeMethods.track_unregister_game_object(Handle, new NativeGameObject(gameObject));
            GC.KeepAlive(this);
            TracksRuntime.CheckError();
        }

        /// <summary>
        /// Register a managed object, such as a Unity <c>Transform</c>, with this track.
        /// Registering an object that is already on the track does nothing.
        /// </summary>
        /// <remarks>
        /// The library keeps the object alive while it is on the track and releases it on
        /// <see cref="UnregisterGameObject(object)"/>, <see cref="Reset"/>, or when the track is
        /// destroyed. Read the objects back with <see cref="GetGameObjects{T}()"/>.
        /// Don't mix managed objects and raw pointers on one track.
        /// </remarks>
        public void RegisterGameObject(object gameObject)
        {
            ArgumentNullException.ThrowIfNull(gameObject);
            var handle = Handle;
            var pointer = TrackRoots.AddObject(Scope, gameObject);
            if (pointer == IntPtr.Zero)
            {
                return; // already on this track
            }

            try
            {
                NativeMethods.track_register_game_object(handle, new NativeGameObject(pointer));
                GC.KeepAlive(this);
                TracksRuntime.CheckError();
            }
            catch
            {
                TrackRoots.RemoveObject(Scope, gameObject);
                throw;
            }
        }

        /// <summary>
        /// Remove a managed object registered with <see cref="RegisterGameObject(object)"/>.
        /// Does nothing if it is not on this track.
        /// </summary>
        public void UnregisterGameObject(object gameObject)
        {
            ArgumentNullException.ThrowIfNull(gameObject);
            var handle = Handle;
            var pointer = TrackRoots.FindObject(Scope, gameObject);
            if (pointer == IntPtr.Zero)
            {
                return;
            }

            NativeMethods.track_unregister_game_object(handle, new NativeGameObject(pointer));
            GC.KeepAlive(this);
            TracksRuntime.CheckError();
            // Only now that native code has dropped the pointer may its handle be freed.
            TrackRoots.RemoveObject(Scope, gameObject);
        }

        /// <summary>The managed objects registered with this track.</summary>
        /// <remarks>Allocates a new array; in per-frame code use <see cref="GetGameObjects{T}(ref T[])"/>.</remarks>
        /// <exception cref="InvalidOperationException">The track has a raw pointer registered.</exception>
        /// <exception cref="InvalidCastException">An object on the track is not a <typeparamref name="T"/>.</exception>
        public T[] GetGameObjects<T>() where T : class
        {
            // Growing from empty allocates exactly the needed length.
            var result = Array.Empty<T>();
            GetGameObjects(ref result);
            return result;
        }

        /// <summary>
        /// Copy the managed objects registered with this track into <paramref name="buffer"/>
        /// and return how many there are. The buffer is replaced with a larger one only when
        /// it is too small, so passing the same buffer every frame allocates nothing once it
        /// has grown. Entries past the returned count are left as they were.
        /// </summary>
        /// <exception cref="InvalidOperationException">The track has a raw pointer registered.</exception>
        /// <exception cref="InvalidCastException">An object on the track is not a <typeparamref name="T"/>.</exception>
        public unsafe int GetGameObjects<T>(ref T[] buffer) where T : class
        {
            ArgumentNullException.ThrowIfNull(buffer);
            var source = ReadGameObjects(out var size);
            try
            {
                if (buffer.Length < size)
                {
                    buffer = new T[Math.Max(size, buffer.Length * 2)];
                }
                // Resolves straight from the native array; see ReadGameObjects for its lifetime.
                TrackRoots.Resolve(Scope, source, size, buffer);
            }
            finally
            {
                GC.KeepAlive(this);
            }
            TracksRuntime.CheckError();
            return size;
        }

        /// <summary>The raw game object pointers registered with this track.</summary>
        /// <remarks>Allocates a new array; in per-frame code use <see cref="GetGameObjects(ref IntPtr[])"/>.</remarks>
        public IntPtr[] GetGameObjects()
        {
            // Growing from empty allocates exactly the needed length.
            var result = Array.Empty<IntPtr>();
            GetGameObjects(ref result);
            return result;
        }

        /// <summary>
        /// Copy the game object pointers registered with this track into
        /// <paramref name="buffer"/> and return how many there are. The buffer is replaced
        /// with a larger one only when it is too small, so passing the same buffer every
        /// frame allocates nothing once it has grown. Entries past the returned count are
        /// left as they were.
        /// </summary>
        public unsafe int GetGameObjects(ref IntPtr[] buffer)
        {
            ArgumentNullException.ThrowIfNull(buffer);
            var source = ReadGameObjects(out var size);
            try
            {
                if (buffer.Length < size)
                {
                    buffer = new IntPtr[Math.Max(size, buffer.Length * 2)];
                }
                for (var i = 0; i < size; i++)
                {
                    buffer[i] = source[i].Ptr;
                }
            }
            finally
            {
                GC.KeepAlive(this);
            }
            TracksRuntime.CheckError();
            return size;
        }

        /// <summary>
        /// The track's native game object array and its length (zero when empty).
        /// </summary>
        /// <remarks>
        /// Unsafe: the array is owned by the native track and stays valid only until the
        /// track's objects change or the track is destroyed. Callers must finish reading it
        /// before anything else touches the track, and keep <c>this</c> alive until then.
        /// </remarks>
        private unsafe NativeGameObject* ReadGameObjects(out int size)
        {
            var pointer = NativeMethods.track_get_game_objects(Handle, out var count);
            var length = count.ToUInt64();
            if (length > int.MaxValue)
            {
                GC.KeepAlive(this);
                throw new TracksException($"Native game object array is too large ({length} elements).");
            }
            size = pointer == IntPtr.Zero ? 0 : (int)length;
            return (NativeGameObject*)pointer;
        }

        /// <summary>
        /// Subscribe to managed game objects (see <see cref="RegisterGameObject(object)"/>)
        /// being added to or removed from this track. Raw pointers and objects that are not a
        /// <typeparamref name="T"/> are skipped.
        /// </summary>
        /// <remarks>
        /// The subscription lasts until the returned registration is disposed or the track is
        /// destroyed or reset; there is no need to keep the registration referenced.
        /// Exceptions thrown by <paramref name="callback"/> are swallowed: they must never
        /// unwind into native code.
        /// </remarks>
        public GameObjectCallbackRegistration RegisterGameObjectCallback<T>(Action<T, bool> callback) where T : class
        {
            ArgumentNullException.ThrowIfNull(callback);
            var scope = Scope;
            return RegisterGameObjectCallback((pointer, added) =>
            {
                if (TrackRoots.TryResolve(scope, pointer, out var gameObject) && gameObject is T typed)
                {
                    callback(typed, added);
                }
            });
        }

        /// <summary>
        /// Subscribe to game object added/removed notifications, as raw pointers.
        /// </summary>
        /// <remarks>
        /// The subscription lasts until the returned registration is disposed or the track is
        /// destroyed or reset; there is no need to keep the registration referenced.
        /// Exceptions thrown by <paramref name="callback"/> are swallowed: they must never
        /// unwind into native code.
        /// </remarks>
        public GameObjectCallbackRegistration RegisterGameObjectCallback(Action<IntPtr, bool> callback)
        {
            ArgumentNullException.ThrowIfNull(callback);

            NativeGameObjectCallback nativeCallback = (gameObject, added, _) =>
            {
                try
                {
                    callback(gameObject.Ptr, added != 0);
                }
                catch
                {
                    // A managed exception must not cross the native boundary.
                }
            };

            var functionPointer = Marshal.GetFunctionPointerForDelegate(nativeCallback);
            var nativeHandle = NativeMethods.track_register_game_object_callback(
                Handle, functionPointer, IntPtr.Zero);
            GC.KeepAlive(this);
            TracksRuntime.CheckError();
            if (nativeHandle == IntPtr.Zero)
            {
                throw new TracksException("Failed to register the game object callback.");
            }

            // Rooted by the registry until unsubscribed or the native track goes away, so the
            // delegate cannot be collected while native code can still call it.
            var scope = Scope;
            var registration = new GameObjectCallbackRegistration(scope, nativeCallback, nativeHandle);
            TrackRoots.AddCallback(scope, registration);
            return registration;
        }

        // ---- value properties ----------------------------------------------

        /// <summary>Get a registered value property by string id, or null.</summary>
        public ValueProperty? GetProperty(string id)
        {
            ArgumentNullException.ThrowIfNull(id);
            var pointer = NativeMethods.track_get_property(Handle, id);
            GC.KeepAlive(this);
            TracksRuntime.CheckError();
            return pointer == IntPtr.Zero ? null : new ValueProperty(pointer, this);
        }

        /// <summary>Get a well-known value property, or null.</summary>
        public ValueProperty? GetProperty(PropertyNames property)
        {
            var pointer = NativeMethods.track_get_property_by_name(Handle, (uint)property);
            GC.KeepAlive(this);
            TracksRuntime.CheckError();
            return pointer == IntPtr.Zero ? null : new ValueProperty(pointer, this);
        }

        /// <summary>Register a copy of <paramref name="property"/> under a string id.</summary>
        public void RegisterProperty(string id, ValueProperty property)
        {
            ArgumentNullException.ThrowIfNull(id);
            ArgumentNullException.ThrowIfNull(property);
            NativeMethods.track_register_property(Handle, id, property.DangerousHandle);
            GC.KeepAlive(this);
            GC.KeepAlive(property);
            TracksRuntime.CheckError();
        }

        // ---- path properties -----------------------------------------------

        /// <summary>Get a registered path property by string id, or null.</summary>
        public PathProperty? GetPathProperty(string id)
        {
            ArgumentNullException.ThrowIfNull(id);
            var pointer = NativeMethods.track_get_path_property(Handle, id);
            GC.KeepAlive(this);
            TracksRuntime.CheckError();
            return pointer == IntPtr.Zero ? null : new PathProperty(pointer, this, false);
        }

        /// <summary>Get a well-known path property, or null.</summary>
        public PathProperty? GetPathProperty(PropertyNames property)
        {
            var pointer = NativeMethods.track_get_path_property_by_name(Handle, (uint)property);
            GC.KeepAlive(this);
            TracksRuntime.CheckError();
            return pointer == IntPtr.Zero ? null : new PathProperty(pointer, this, false);
        }

        /// <summary>Register a copy of <paramref name="property"/> under a string id.</summary>
        public void RegisterPathProperty(string id, PathProperty property)
        {
            ArgumentNullException.ThrowIfNull(id);
            ArgumentNullException.ThrowIfNull(property);
            NativeMethods.track_register_path_property(Handle, id, property.DangerousHandle);
            GC.KeepAlive(this);
            GC.KeepAlive(property);
            TracksRuntime.CheckError();
        }

        // ---- value snapshots -----------------------------------------------

        /// <summary>
        /// Copy the current values of every value property. Use <see cref="TrackValuesBatch"/>
        /// to read many tracks in one call.
        /// </summary>
        public TrackValues GetValues()
        {
            var native = NativeMethods.track_get_properties_values(Handle);
            GC.KeepAlive(this);
            TracksRuntime.CheckError();
            return new TrackValues(native);
        }

        /// <summary>Interpolate every path property at <paramref name="time"/>.</summary>
        public TrackPathValues GetPathValues(float time, BaseProviderContext context)
        {
            ArgumentNullException.ThrowIfNull(context);

            var native = NativeMethods.track_get_path_properties_values(
                Handle, time, context.DangerousHandle);
            GC.KeepAlive(this);
            GC.KeepAlive(context);
            TracksRuntime.CheckError();
            return new TrackPathValues(native);
        }

        /// <summary>
        /// Interpolate every path property at many times in one native call, for example
        /// once per visible object on this track: <paramref name="results"/>[i] receives the
        /// values at <paramref name="times"/>[i], for i below <paramref name="count"/>.
        /// </summary>
        /// <remarks>
        /// Native code writes straight into <paramref name="results"/>; reuse the same array
        /// every frame and nothing is allocated.
        /// </remarks>
        public void GetPathValues(float[] times, TrackPathValues[] results, int count, BaseProviderContext context)
        {
            ArgumentNullException.ThrowIfNull(times);
            ArgumentNullException.ThrowIfNull(results);
            ArgumentNullException.ThrowIfNull(context);
            BatchScratch.CheckRange(times, results, count);
            if (count == 0)
            {
                return;
            }

            unsafe
            {
                // `fixed` pins both arrays while native code reads and writes them. Each holds
                // at least `count` elements, the length passed in; native code keeps no pointer.
                // TrackPathValues wraps NativeCPathPropertiesValues alone, so the layouts match.
                fixed (float* timesPtr = times)
                fixed (TrackPathValues* outputPtr = results)
                {
                    NativeMethods.track_get_path_properties_values_batch(
                        Handle, timesPtr, new UIntPtr((uint)count), context.Handle,
                        (NativeCPathPropertiesValues*)outputPtr);
                }
            }
            GC.KeepAlive(this);
            GC.KeepAlive(context);
            TracksRuntime.CheckError();
        }

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        internal delegate void NativeGameObjectCallback(NativeGameObject gameObject, byte added, IntPtr userData);
    }

    /// <summary>
    /// A game object callback subscription. Dispose it to unsubscribe. The library keeps
    /// the subscription alive on its own; holding this object is only needed to unsubscribe.
    /// </summary>
    public sealed class GameObjectCallbackRegistration : IDisposable
    {
        private TrackScope? _scope;
        private readonly Track.NativeGameObjectCallback _callback;
        private readonly IntPtr _nativeHandle;

        internal GameObjectCallbackRegistration(
            TrackScope scope,
            Track.NativeGameObjectCallback callback,
            IntPtr nativeHandle)
        {
            _scope = scope;
            _callback = callback;
            _nativeHandle = nativeHandle;
        }

        public bool IsDisposed => _scope == null;

        public void Dispose()
        {
            var scope = _scope;
            if (scope == null)
            {
                return;
            }
            _scope = null;

            // False if the native track was already destroyed or reset, taking the callback with it.
            if (TrackRoots.RemoveCallback(scope, this) && !TracksRuntime.IsShutdown)
            {
                // Looked up now: a holder may have moved the track since the callback was added.
                var track = scope.CurrentTrackPointer();
                if (track != IntPtr.Zero)
                {
                    NativeMethods.track_remove_game_object_callback(track, _nativeHandle);
                    GC.KeepAlive(scope.LifetimeOwner);
                    TracksRuntime.CheckError();
                }
            }
            GC.KeepAlive(_callback);
        }

        /// <summary>The native track and its callback are gone; nothing is left to remove.</summary>
        internal void Forget() => _scope = null;
    }
}
