using System;
using System.Runtime.InteropServices;
using System.Collections.Generic;
using TracksRs.Interop;

#if NETSTANDARD2_0
using ArgumentNullException = TracksRs.Compat.ArgumentNullExceptionCompat;
#endif

namespace TracksRs
{
    /// <summary>
    /// A value property registered on a <see cref="Track"/> (position, rotation,
    /// color...). Instances are borrowed from the owning track and become invalid
    /// when the track is disposed.
    /// </summary>
    public sealed class ValueProperty : TracksNativeObject
    {
        internal ValueProperty(IntPtr handle, TracksNativeObject owner) : base(handle, false, owner) { }

        protected override void DestroyNative(IntPtr handle) { }

        /// <summary>Value shape of this property.</summary>
        public TracksValueType Type
        {
            get
            {
                var type = NativeMethods.property_get_type(Handle);
                GC.KeepAlive(this);
                TracksRuntime.CheckError();
                return BaseProviderContext.FromNativeType(type);
            }
        }

        /// <summary>Current value, or null when the property has not been written yet.</summary>
        public TracksValue? Value
        {
            get
            {
                var property = NativeMethods.property_get_value(Handle);
                GC.KeepAlive(this);
                TracksRuntime.CheckError();
                if (property.Value.HasValue == 0)
                {
                    return null;
                }
                return TracksValue.FromNative(property.Value.Value);
            }
        }

        /// <summary>Try to read the current value.</summary>
        public bool TryGetValue(out TracksValue value)
        {
            var property = NativeMethods.property_get_value(Handle);
            GC.KeepAlive(this);
            TracksRuntime.CheckError();
            if (property.Value.HasValue == 0)
            {
                value = default;
                return false;
            }
            value = TracksValue.FromNative(property.Value.Value);
            return true;
        }

        /// <summary>When the property was last written.</summary>
        public TracksTime LastUpdated
        {
            get
            {
                var time = NativeMethods.property_get_last_updated(Handle);
                GC.KeepAlive(this);
                TracksRuntime.CheckError();
                return new TracksTime(time.Seconds, time.Nanoseconds);
            }
        }
    }

    /// <summary>
    /// A path property: a point definition plus the blend state used while an
    /// <see cref="TracksEventKind.AssignPathAnimation"/> event is running.
    /// </summary>
    public sealed class PathProperty : TracksNativeObject
    {
        /// <summary>
        /// Create a standalone path property. The value type must match the
        /// point definitions later passed to <see cref="Init"/>.
        /// </summary>
        public PathProperty(TracksValueType valueType) : base(CreatePath(valueType), true) { }

        internal PathProperty(IntPtr handle, TracksNativeObject? owner, bool ownsHandle)
            : base(handle, ownsHandle, owner) { }

        private static IntPtr CreatePath(TracksValueType valueType)
        {
            NativeWrapBaseValueType nativeType;
            switch (valueType)
            {
                case TracksValueType.Vector3: nativeType = NativeWrapBaseValueType.Vec3; break;
                case TracksValueType.Quaternion: nativeType = NativeWrapBaseValueType.Quat; break;
                case TracksValueType.Vector4: nativeType = NativeWrapBaseValueType.Vec4; break;
                case TracksValueType.Float: nativeType = NativeWrapBaseValueType.Float; break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(valueType), valueType,
                        "A path property needs a concrete value type.");
            }

            var pointer = NativeMethods.path_property_create_typed(nativeType);
            TracksRuntime.CheckError();
            if (pointer == IntPtr.Zero)
            {
                throw new TracksException("Failed to create a native PathProperty.");
            }
            return pointer;
        }

        protected override void DestroyNative(IntPtr handle) => NativeMethods.path_property_free(handle);

        /// <summary>Current blend time from the previous path to the new one.</summary>
        public float Time
        {
            get
            {
                var value = NativeMethods.path_property_get_time(Handle);
                GC.KeepAlive(this);
                TracksRuntime.CheckError();
                return value;
            }
            set
            {
                NativeMethods.path_property_set_time(Handle, value);
                GC.KeepAlive(this);
                TracksRuntime.CheckError();
            }
        }

        /// <summary>Finish the blend, dropping the previous path.</summary>
        public void Finish()
        {
            NativeMethods.path_property_finish(Handle);
            GC.KeepAlive(this);
            TracksRuntime.CheckError();
        }

        /// <summary>Replace the path's point definition.</summary>
        public void Init(BasePointDefinition? pointData)
        {
            NativeMethods.path_property_init(Handle, pointData?.DangerousHandle ?? IntPtr.Zero);
            GC.KeepAlive(this);
            GC.KeepAlive(pointData);
            TracksRuntime.CheckError();
        }

        /// <summary>Value shape of the underlying point definition.</summary>
        public TracksValueType Type
        {
            get
            {
                var type = NativeMethods.path_property_get_type(Handle);
                GC.KeepAlive(this);
                TracksRuntime.CheckError();
                return BaseProviderContext.FromNativeType(type);
            }
        }

        /// <summary>Sample the path at an object's lifetime time.</summary>
        public bool TryInterpolate(float time, BaseProviderContext context, out TracksValue value)
        {
            ArgumentNullException.ThrowIfNull(context);
            var result = NativeMethods.path_property_interpolate(Handle, time, context.Handle);
            GC.KeepAlive(this);
            GC.KeepAlive(context);
            TracksRuntime.CheckError();
            if (result.HasValue == 0)
            {
                value = default;
                return false;
            }
            value = TracksValue.FromNative(result.Value);
            return true;
        }

        /// <summary>Sample the path at an object's lifetime time.</summary>
        public TracksValue? Interpolate(float time, BaseProviderContext context)
        {
            return TryInterpolate(time, context, out var value) ? value : (TracksValue?)null;
        }

        /// <summary>
        /// Sample the path at each of <paramref name="times"/>. Entries with no
        /// value at that time are returned as null.
        /// </summary>
        public TracksValue?[] InterpolateBatch(float[] times, BaseProviderContext context)
        {
            ArgumentNullException.ThrowIfNull(times);
            ArgumentNullException.ThrowIfNull(context);
            if (times.Length == 0) return Array.Empty<TracksValue?>();

            var output = new NativeWrapBaseValue[times.Length];
            for (var i = 0; i < output.Length; i++)
            {
                output[i].Type = NativeWrapBaseValueType.Unknown;
            }

            bool any;
            // `fixed` pins both arrays so the GC cannot move them while native code
            // writes to them. Both hold times.Length elements, the count passed in, so
            // the native loop stays in bounds; it does not keep the pointers after it returns.
            unsafe
            {
                fixed (float* timesPtr = times)
                fixed (NativeWrapBaseValue* outputPtr = output)
                {
                    any = NativeMethods.path_property_interpolate_batch(
                        Handle, timesPtr, outputPtr, new UIntPtr((uint)times.Length), context.Handle) != 0;
                    GC.KeepAlive(this);
                    GC.KeepAlive(context);
                }
            }
            TracksRuntime.CheckError();
            if (!any)
            {
                return Array.Empty<TracksValue?>();
            }

            var result = new TracksValue?[output.Length];
            for (var i = 0; i < output.Length; i++)
            {
                result[i] = output[i].Type == NativeWrapBaseValueType.Unknown
                    ? (TracksValue?)null
                    : TracksValue.FromNative(output[i]);
            }
            return result;
        }
    }

    /// <summary>Snapshot of all value properties of a track.</summary>
    /// <remarks>
    /// A struct over the native layout: reading one costs no allocation, and batch calls
    /// write straight into an array of these. Each property is converted when read.
    /// </remarks>
    [StructLayout(LayoutKind.Sequential)]
    public readonly struct TrackValues
    {
        private readonly NativeCPropertiesValues _native;

        internal TrackValues(in NativeCPropertiesValues native) { _native = native; }

        public TracksVector3? Position => ValueOptions.FromVec3(_native.Position);
        public TracksVector3? OffsetPosition => ValueOptions.FromVec3(_native.OffsetPosition);
        public TracksQuaternion? Rotation => ValueOptions.FromQuat(_native.Rotation);
        public TracksQuaternion? OffsetRotation => ValueOptions.FromQuat(_native.OffsetRotation);
        public TracksVector3? Scale => ValueOptions.FromVec3(_native.Scale);
        public TracksQuaternion? LocalRotation => ValueOptions.FromQuat(_native.LocalRotation);
        public TracksVector3? LocalPosition => ValueOptions.FromVec3(_native.LocalPosition);
        public float? Dissolve => ValueOptions.FromFloat(_native.Dissolve);
        public float? DissolveArrow => ValueOptions.FromFloat(_native.DissolveArrow);
        public float? Time => ValueOptions.FromFloat(_native.Time);
        public float? Cuttable => ValueOptions.FromFloat(_native.Cuttable);
        public TracksVector4? Color => ValueOptions.FromVec4(_native.Color);
        public float? Attentuation => ValueOptions.FromFloat(_native.Attentuation);
        public float? FogOffset => ValueOptions.FromFloat(_native.FogOffset);
        public float? HeightFogStartY => ValueOptions.FromFloat(_native.HeightFogStartY);
        public float? HeightFogHeight => ValueOptions.FromFloat(_native.HeightFogHeight);
    }

    /// <summary>Interpolated snapshot of all path properties of a track or path-property map.</summary>
    /// <remarks>
    /// A struct over the native layout: reading one costs no allocation, and batch calls
    /// write straight into an array of these. Each property is converted when read.
    /// </remarks>
    [StructLayout(LayoutKind.Sequential)]
    public readonly struct TrackPathValues
    {
        private readonly NativeCPathPropertiesValues _native;

        internal TrackPathValues(in NativeCPathPropertiesValues native) { _native = native; }

        public TracksVector3? Position => ValueOptions.FromVec3(_native.Position);
        public TracksVector3? OffsetPosition => ValueOptions.FromVec3(_native.OffsetPosition);
        public TracksQuaternion? Rotation => ValueOptions.FromQuat(_native.Rotation);
        public TracksQuaternion? OffsetRotation => ValueOptions.FromQuat(_native.OffsetRotation);
        public TracksVector3? Scale => ValueOptions.FromVec3(_native.Scale);
        public TracksQuaternion? LocalRotation => ValueOptions.FromQuat(_native.LocalRotation);
        public TracksVector3? LocalPosition => ValueOptions.FromVec3(_native.LocalPosition);
        public TracksVector3? DefinitePosition => ValueOptions.FromVec3(_native.DefinitePosition);
        public float? Dissolve => ValueOptions.FromFloat(_native.Dissolve);
        public float? DissolveArrow => ValueOptions.FromFloat(_native.DissolveArrow);
        public float? Cuttable => ValueOptions.FromFloat(_native.Cuttable);
        public TracksVector4? Color => ValueOptions.FromVec4(_native.Color);
    }

    /// <summary>
    /// A standalone set of path properties parsed from JSON, such as an object's
    /// <c>animation</c> field. Properties obtained from it are borrowed and stay
    /// valid until the map is disposed.
    /// </summary>
    public sealed class PathPropertiesMap : TracksNativeObject
    {
        private PathPropertiesMap(IntPtr handle) : base(handle, true) { }

        /// <summary>
        /// Parse a JSON object of path properties
        /// (<c>{"offsetPosition": [[...]], "dissolve": "NamedDef", ...}</c>) natively.
        /// <c>null</c> values and empty arrays are skipped.
        /// </summary>
        /// <param name="json">The JSON object.</param>
        /// <param name="context">Context used to parse point definitions.</param>
        /// <param name="namedPointDefinitions">
        /// The beatmap's <c>pointDefinitions</c> object (<c>{"name": [[...], ...]}</c>),
        /// resolving properties written as a name. May be null.
        /// </param>
        /// <param name="customTypes">
        /// Value types of properties that are not built in. Built-in properties get their
        /// type automatically; any other property missing here is an error.
        /// </param>
        /// <exception cref="TracksException">The JSON is invalid or uses an unknown property.</exception>
        public static PathPropertiesMap Parse(
            string json,
            BaseProviderContext context,
            string? namedPointDefinitions = null,
            IReadOnlyDictionary<string, TracksValueType>? customTypes = null)
        {
            ArgumentNullException.ThrowIfNull(json);
            ArgumentNullException.ThrowIfNull(context);

            var count = customTypes?.Count ?? 0;
            var names = new string[count];
            var types = new NativeWrapBaseValueType[count];
            if (customTypes != null)
            {
                var i = 0;
                foreach (var pair in customTypes)
                {
                    ArgumentNullException.ThrowIfNull(pair.Key);
                    names[i] = pair.Key;
                    types[i] = BasePointDefinition.ToNativeType(pair.Value);
                    i++;
                }
            }

            var handle = NativeMethods.Path_properties_map_from_json(
                json, names, types, new UIntPtr((uint)count), context.Handle, namedPointDefinitions);
            GC.KeepAlive(context);
            if (handle == IntPtr.Zero)
            {
                TracksRuntime.CheckError();
                throw new TracksException("Failed to parse the path properties.");
            }
            return new PathPropertiesMap(handle);
        }

        protected override void DestroyNative(IntPtr handle) => NativeMethods.path_properties_map_free(handle);

        /// <summary>Get a path property by string id (built-in or custom), or null.</summary>
        public PathProperty? GetPathProperty(string id)
        {
            ArgumentNullException.ThrowIfNull(id);
            var pointer = NativeMethods.path_properties_map_get(Handle, id);
            GC.KeepAlive(this);
            TracksRuntime.CheckError();
            return pointer == IntPtr.Zero ? null : new PathProperty(pointer, this, false);
        }

        /// <summary>Get a well-known path property, or null.</summary>
        public PathProperty? GetPathProperty(PropertyNames property)
        {
            var pointer = NativeMethods.path_properties_map_get_by_name(Handle, (uint)property);
            GC.KeepAlive(this);
            TracksRuntime.CheckError();
            return pointer == IntPtr.Zero ? null : new PathProperty(pointer, this, false);
        }

        /// <summary>Interpolate every built-in path property at <paramref name="time"/>.</summary>
        public unsafe TrackPathValues GetValues(float time, BaseProviderContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            var handle = Handle;
            var result = default(TrackPathValues);
            // Unsafe: a batch of one, pointing at locals that outlive the call.
            // TrackPathValues wraps NativeCPathPropertiesValues alone, so the layouts match.
            NativeMethods.path_properties_maps_get_values_batch(
                &handle, &time, new UIntPtr(1), context.Handle, (NativeCPathPropertiesValues*)&result);
            GC.KeepAlive(this);
            GC.KeepAlive(context);
            TracksRuntime.CheckError();
            return result;
        }

        /// <summary>
        /// Interpolate many maps (for example every visible object's own <c>animation</c>)
        /// in one native call: <paramref name="results"/>[i] receives
        /// <paramref name="maps"/>[i] at <paramref name="times"/>[i], for i below
        /// <paramref name="count"/>.
        /// </summary>
        /// <remarks>
        /// Null entries in <paramref name="maps"/> yield empty values. Native code writes
        /// straight into <paramref name="results"/>; reuse the same array every frame and
        /// nothing is allocated.
        /// </remarks>
        public static void GetValues(
            PathPropertiesMap?[] maps,
            float[] times,
            TrackPathValues[] results,
            int count,
            BaseProviderContext context)
        {
            ArgumentNullException.ThrowIfNull(maps);
            ArgumentNullException.ThrowIfNull(times);
            ArgumentNullException.ThrowIfNull(results);
            ArgumentNullException.ThrowIfNull(context);
            BatchScratch.CheckRange(times, results, count);
            if (count > maps.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(count), "count exceeds the length of maps.");
            }
            if (count == 0)
            {
                return;
            }

            var pointers = BatchScratch.Pointers(count);
            for (var i = 0; i < count; i++)
            {
                pointers[i] = maps[i]?.Handle ?? IntPtr.Zero;
            }

            unsafe
            {
                // `fixed` pins the arrays while native code reads and writes them. Each holds
                // at least `count` elements, the length passed in; native code keeps no pointer.
                // TrackPathValues wraps NativeCPathPropertiesValues alone, so the layouts match.
                fixed (IntPtr* mapsPtr = pointers)
                fixed (float* timesPtr = times)
                fixed (TrackPathValues* outputPtr = results)
                {
                    NativeMethods.path_properties_maps_get_values_batch(
                        mapsPtr, timesPtr, new UIntPtr((uint)count), context.Handle,
                        (NativeCPathPropertiesValues*)outputPtr);
                }
            }
            // The array references every map, so keeping it alive keeps their handles valid.
            GC.KeepAlive(maps);
            GC.KeepAlive(context);
            TracksRuntime.CheckError();
        }
    }
}
