using System;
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
                TracksRuntime.CheckError();
                return value;
            }
            set
            {
                NativeMethods.path_property_set_time(Handle, value);
                TracksRuntime.CheckError();
            }
        }

        /// <summary>Finish the blend, dropping the previous path.</summary>
        public void Finish()
        {
            NativeMethods.path_property_finish(Handle);
            TracksRuntime.CheckError();
        }

        /// <summary>Replace the path's point definition.</summary>
        public void Init(BasePointDefinition? pointData)
        {
            NativeMethods.path_property_init(Handle, pointData?.DangerousHandle ?? IntPtr.Zero);
            TracksRuntime.CheckError();
        }

        /// <summary>Value shape of the underlying point definition.</summary>
        public TracksValueType Type
        {
            get
            {
                var type = NativeMethods.path_property_get_type(Handle);
                TracksRuntime.CheckError();
                return BaseProviderContext.FromNativeType(type);
            }
        }

        /// <summary>Sample the path at an object's lifetime time.</summary>
        public bool TryInterpolate(float time, BaseProviderContext context, out TracksValue value)
        {
            ArgumentNullException.ThrowIfNull(context);
            var result = NativeMethods.path_property_interpolate(Handle, time, context.Handle);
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
            unsafe
            {
                fixed (float* timesPtr = times)
                fixed (NativeWrapBaseValue* outputPtr = output)
                {
                    any = NativeMethods.path_property_interpolate_batch(
                        Handle, timesPtr, outputPtr, new UIntPtr((uint)times.Length), context.Handle) != 0;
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
    public sealed class TrackValues
    {
        public TracksValue? Position { get; internal set; }
        public TracksValue? OffsetPosition { get; internal set; }
        public TracksValue? Rotation { get; internal set; }
        public TracksValue? OffsetRotation { get; internal set; }
        public TracksValue? Scale { get; internal set; }
        public TracksValue? LocalRotation { get; internal set; }
        public TracksValue? LocalPosition { get; internal set; }
        public TracksValue? Dissolve { get; internal set; }
        public TracksValue? DissolveArrow { get; internal set; }
        public TracksValue? Time { get; internal set; }
        public TracksValue? Cuttable { get; internal set; }
        public TracksValue? Color { get; internal set; }
        public TracksValue? Attentuation { get; internal set; }
        public TracksValue? FogOffset { get; internal set; }
        public TracksValue? HeightFogStartY { get; internal set; }
        public TracksValue? HeightFogHeight { get; internal set; }
    }

    /// <summary>Interpolated snapshot of all path properties of a track.</summary>
    public sealed class TrackPathValues
    {
        public TracksValue? Position { get; internal set; }
        public TracksValue? OffsetPosition { get; internal set; }
        public TracksValue? Rotation { get; internal set; }
        public TracksValue? OffsetRotation { get; internal set; }
        public TracksValue? Scale { get; internal set; }
        public TracksValue? LocalRotation { get; internal set; }
        public TracksValue? LocalPosition { get; internal set; }
        /// <summary>Native ABI reports this as a float option.</summary>
        public TracksValue? DefinitePosition { get; internal set; }
        public TracksValue? Dissolve { get; internal set; }
        public TracksValue? DissolveArrow { get; internal set; }
        public TracksValue? Cuttable { get; internal set; }
        public TracksValue? Color { get; internal set; }
    }

    internal static class ValueOptions
    {
        internal static TracksValue? FromVec3(NativeVec3Option option) =>
            option.HasValue == 0 ? (TracksValue?)null :
            TracksValue.FromVector3(new TracksVector3(option.Value.X, option.Value.Y, option.Value.Z));

        internal static TracksValue? FromQuat(NativeQuatOption option) =>
            option.HasValue == 0 ? (TracksValue?)null :
            TracksValue.FromQuaternion(new TracksQuaternion(option.Value.X, option.Value.Y, option.Value.Z, option.Value.W));

        internal static TracksValue? FromVec4(NativeVec4Option option) =>
            option.HasValue == 0 ? (TracksValue?)null :
            TracksValue.FromVector4(new TracksVector4(option.Value.X, option.Value.Y, option.Value.Z, option.Value.W));

        internal static TracksValue? FromFloat(NativeFloatOption option) =>
            option.HasValue == 0 ? (TracksValue?)null : TracksValue.FromFloat(option.Value);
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
            var nameHandles = new Utf8Handle[count];
            var names = new IntPtr[count];
            var types = new NativeWrapBaseValueType[count];
            try
            {
                if (customTypes != null)
                {
                    var i = 0;
                    foreach (var pair in customTypes)
                    {
                        ArgumentNullException.ThrowIfNull(pair.Key);
                        types[i] = BasePointDefinition.ToNativeType(pair.Value);
                        nameHandles[i] = new Utf8Handle(pair.Key);
                        names[i] = nameHandles[i].Pointer;
                        i++;
                    }
                }

                IntPtr handle;
                using (var jsonHandle = new Utf8Handle(json))
                using (var namedHandle = new Utf8Handle(namedPointDefinitions))
                {
                    handle = NativeMethods.path_properties_map_from_json(
                        jsonHandle.Pointer, names, types, new UIntPtr((uint)count),
                        context.Handle, namedHandle.Pointer);
                }

                if (handle == IntPtr.Zero)
                {
                    TracksRuntime.CheckError();
                    throw new TracksException("Failed to parse the path properties.");
                }
                return new PathPropertiesMap(handle);
            }
            finally
            {
                foreach (var nameHandle in nameHandles)
                {
                    nameHandle?.Dispose();
                }
            }
        }

        protected override void DestroyNative(IntPtr handle) => NativeMethods.path_properties_map_free(handle);

        /// <summary>Get a path property by string id (built-in or custom), or null.</summary>
        public PathProperty? GetPathProperty(string id)
        {
            ArgumentNullException.ThrowIfNull(id);
            IntPtr pointer;
            using (var idHandle = new Utf8Handle(id))
            {
                pointer = NativeMethods.path_properties_map_get(Handle, idHandle.Pointer);
            }
            TracksRuntime.CheckError();
            return pointer == IntPtr.Zero ? null : new PathProperty(pointer, this, false);
        }

        /// <summary>Get a well-known path property, or null.</summary>
        public PathProperty? GetPathProperty(PropertyNames property)
        {
            var pointer = NativeMethods.path_properties_map_get_by_name(Handle, (uint)property);
            TracksRuntime.CheckError();
            return pointer == IntPtr.Zero ? null : new PathProperty(pointer, this, false);
        }
    }
}
