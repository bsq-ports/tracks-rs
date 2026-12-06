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
        private readonly List<GameObjectCallbackRegistration> _callbacks =
            new List<GameObjectCallbackRegistration>();

        /// <summary>Create a new track with the given name.</summary>
        public Track(string name = "") : base(Create(name), true) { }

        internal Track(IntPtr handle, TracksNativeObject? owner) : base(handle, false, owner) { }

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

        protected override void DestroyNative(IntPtr handle) => NativeMethods.track_destroy(handle);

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
        public void Reset()
        {
            NativeMethods.track_reset(Handle);
            GC.KeepAlive(this);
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

        /// <summary>Snapshot of the raw game object pointers registered with this track.</summary>
        public IntPtr[] GetGameObjects()
        {
            var pointer = NativeMethods.track_get_game_objects(Handle, out var count);
            GC.KeepAlive(this);
            TracksRuntime.CheckError();

            var length = count.ToUInt64();
            if (length == 0 || pointer == IntPtr.Zero)
            {
                return Array.Empty<IntPtr>();
            }
            if (length > int.MaxValue)
            {
                throw new TracksException($"Native game object array is too large ({length} elements).");
            }

            var result = new IntPtr[(int)length];
            var stride = Marshal.SizeOf<NativeGameObject>();
            for (var i = 0; i < result.Length; i++)
            {
                var item = Marshal.PtrToStructure<NativeGameObject>(pointer + (i * stride));
                result[i] = item.Ptr;
            }
            return result;
        }

        /// <summary>
        /// Subscribe to game object added/removed notifications. Dispose the
        /// returned registration (or dispose the track) to unsubscribe.
        /// Exceptions thrown by <paramref name="callback"/> are swallowed: they
        /// must never unwind into native code.
        /// </summary>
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

            var registration = new GameObjectCallbackRegistration(this, nativeCallback, nativeHandle);
            _callbacks.Add(registration);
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

        /// <summary>Copy the current values of every value property.</summary>
        public TrackValues GetValues()
        {
            var values = NativeMethods.track_get_properties_values(Handle);
            GC.KeepAlive(this);
            TracksRuntime.CheckError();
            return new TrackValues
            {
                Position = ValueOptions.FromVec3(values.Position),
                OffsetPosition = ValueOptions.FromVec3(values.OffsetPosition),
                Rotation = ValueOptions.FromQuat(values.Rotation),
                OffsetRotation = ValueOptions.FromQuat(values.OffsetRotation),
                Scale = ValueOptions.FromVec3(values.Scale),
                LocalRotation = ValueOptions.FromQuat(values.LocalRotation),
                LocalPosition = ValueOptions.FromVec3(values.LocalPosition),
                Dissolve = ValueOptions.FromFloat(values.Dissolve),
                DissolveArrow = ValueOptions.FromFloat(values.DissolveArrow),
                Time = ValueOptions.FromFloat(values.Time),
                Cuttable = ValueOptions.FromFloat(values.Cuttable),
                Color = ValueOptions.FromVec4(values.Color),
                Attentuation = ValueOptions.FromFloat(values.Attentuation),
                FogOffset = ValueOptions.FromFloat(values.FogOffset),
                HeightFogStartY = ValueOptions.FromFloat(values.HeightFogStartY),
                HeightFogHeight = ValueOptions.FromFloat(values.HeightFogHeight),
            };
        }

        /// <summary>Interpolate every path property at <paramref name="time"/>.</summary>
        public TrackPathValues GetPathValues(float time, BaseProviderContext context)
        {
            ArgumentNullException.ThrowIfNull(context);

            var values = NativeMethods.track_get_path_properties_values(
                Handle, time, context.DangerousHandle);
            GC.KeepAlive(this);
            GC.KeepAlive(context);
            TracksRuntime.CheckError();
            return new TrackPathValues
            {
                Position = ValueOptions.FromVec3(values.Position),
                OffsetPosition = ValueOptions.FromVec3(values.OffsetPosition),
                Rotation = ValueOptions.FromQuat(values.Rotation),
                OffsetRotation = ValueOptions.FromQuat(values.OffsetRotation),
                Scale = ValueOptions.FromVec3(values.Scale),
                LocalRotation = ValueOptions.FromQuat(values.LocalRotation),
                LocalPosition = ValueOptions.FromVec3(values.LocalPosition),
                // The C ABI exposes DefinitePosition as a FloatOption.
                DefinitePosition = ValueOptions.FromFloat(values.DefinitePosition),
                Dissolve = ValueOptions.FromFloat(values.Dissolve),
                DissolveArrow = ValueOptions.FromFloat(values.DissolveArrow),
                Cuttable = ValueOptions.FromFloat(values.Cuttable),
                Color = ValueOptions.FromVec4(values.Color),
            };
        }

        private void RemoveAllCallbacks()
        {
            // Iterate over a copy: each registration removes itself from the list.
            foreach (var registration in _callbacks.ToArray())
            {
                registration.Dispose();
            }
        }

        internal void ForgetCallback(GameObjectCallbackRegistration registration)
        {
            _callbacks.Remove(registration);
        }

        private protected override void Dispose(bool disposing)
        {
            if (disposing && !IsDisposed)
            {
                RemoveAllCallbacks();
            }
            base.Dispose(disposing);
        }

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        internal delegate void NativeGameObjectCallback(NativeGameObject gameObject, byte added, IntPtr userData);
    }

    /// <summary>
    /// Keeps a <see cref="Track.RegisterGameObjectCallback"/> subscription alive.
    /// Dispose it to unsubscribe.
    /// </summary>
    public sealed class GameObjectCallbackRegistration : IDisposable
    {
        private Track? _track;
        private readonly Track.NativeGameObjectCallback _callback;
        private readonly IntPtr _nativeHandle;

        internal GameObjectCallbackRegistration(
            Track track,
            Track.NativeGameObjectCallback callback,
            IntPtr nativeHandle)
        {
            _track = track;
            _callback = callback;
            _nativeHandle = nativeHandle;
        }

        public bool IsDisposed => _track == null;

        public void Dispose()
        {
            var track = _track;
            if (track == null)
            {
                return;
            }
            _track = null;

            if (!TracksRuntime.IsShutdown && !track.IsDisposed)
            {
                NativeMethods.track_remove_game_object_callback(
                    track.DangerousHandle, _nativeHandle);
                GC.KeepAlive(track);
                TracksRuntime.CheckError();
            }

            track.ForgetCallback(this);
            GC.SuppressFinalize(this);
        }

        internal void Forget() => _track = null;
    }
}
