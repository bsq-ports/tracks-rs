using System;
using TracksRs.Interop;

#if NETSTANDARD2_0
using ArgumentNullException = TracksRs.Compat.ArgumentNullExceptionCompat;
#endif

namespace TracksRs
{
    /// <summary>Result of interpolating a float point definition.</summary>
    public readonly struct FloatInterpolationResult
    {
        public readonly float Value;
        public readonly bool IsLast;
        public FloatInterpolationResult(float value, bool isLast) { Value = value; IsLast = isLast; }
    }

    /// <summary>Result of interpolating a Vector3 point definition.</summary>
    public readonly struct Vector3InterpolationResult
    {
        public readonly TracksVector3 Value;
        public readonly bool IsLast;
        public Vector3InterpolationResult(TracksVector3 value, bool isLast) { Value = value; IsLast = isLast; }
    }

    /// <summary>Result of interpolating a Vector4 point definition.</summary>
    public readonly struct Vector4InterpolationResult
    {
        public readonly TracksVector4 Value;
        public readonly bool IsLast;
        public Vector4InterpolationResult(TracksVector4 value, bool isLast) { Value = value; IsLast = isLast; }
    }

    /// <summary>Result of interpolating a quaternion point definition.</summary>
    public readonly struct QuaternionInterpolationResult
    {
        public readonly TracksQuaternion Value;
        public readonly bool IsLast;
        public QuaternionInterpolationResult(TracksQuaternion value, bool isLast) { Value = value; IsLast = isLast; }
    }

    /// <summary>
    /// A parsed point definition. Point definitions describe what happens over
    /// the course of an animation and are parsed natively from Heck-style JSON text,
    /// such as <c>[[0, 0], [1, 1, "easeInQuad"]]</c>.
    /// </summary>
    public abstract class PointDefinition : TracksNativeObject
    {
        private protected PointDefinition(IntPtr handle) : base(handle, true) { }

        /// <summary>Number of points in the definition.</summary>
        public abstract ulong Count { get; }

        /// <summary>Whether the definition reads from a base provider while sampling.</summary>
        public abstract bool HasBaseProvider { get; }

        /// <summary>Value shape produced by this definition.</summary>
        public abstract TracksValueType ValueType { get; }

        /// <summary>Interpolate at <paramref name="time"/>.</summary>
        public abstract TracksValue Interpolate(float time, BaseProviderContext context, out bool isLast);

        /// <summary>Interpolate at <paramref name="time"/>.</summary>
        public TracksValue Interpolate(float time, BaseProviderContext context) =>
            Interpolate(time, context, out _);

        internal static IntPtr CreateChecked(IntPtr handle)
        {
            TracksRuntime.CheckError();
            if (handle == IntPtr.Zero)
            {
                throw new TracksException("Failed to create the native point definition.");
            }
            return handle;
        }
    }

    /// <summary>A type-erased point definition that can be stored in a path property.</summary>
    public sealed class BasePointDefinition : PointDefinition
    {
        private readonly TracksValueType _valueType;

        private BasePointDefinition(IntPtr handle, TracksValueType valueType) : base(handle)
        {
            _valueType = valueType;
        }

        /// <summary>Parse a point definition from JSON text.</summary>
        public static BasePointDefinition Parse(string json, TracksValueType valueType, BaseProviderContext context)
        {
            ArgumentNullException.ThrowIfNull(json);
            ArgumentNullException.ThrowIfNull(context);

            var nativeType = ToNativeType(valueType);
            var handle = NativeMethods.tracks_make_base_point_definition_from_json(
                json, nativeType, context.Handle);
            GC.KeepAlive(context);
            return new BasePointDefinition(CreateChecked(handle), valueType);
        }

        public override ulong Count
        {
            get
            {
                var count = NativeMethods.tracks_base_point_definition_count(Handle);
                GC.KeepAlive(this);
                return count.ToUInt64();
            }
        }

        public override bool HasBaseProvider
        {
            get
            {
                var value = NativeMethods.tracks_base_point_definition_has_base_provider(Handle);
                GC.KeepAlive(this);
                TracksRuntime.CheckError();
                return value != 0;
            }
        }

        public override TracksValueType ValueType
        {
            get
            {
                var type = NativeMethods.tracks_base_point_definition_get_type(Handle);
                GC.KeepAlive(this);
                TracksRuntime.CheckError();
                return BaseProviderContext.FromNativeType(type);
            }
        }

        public override TracksValue Interpolate(float time, BaseProviderContext context, out bool isLast)
        {
            ArgumentNullException.ThrowIfNull(context);
            var raw = NativeMethods.tracks_interpolate_base_point_definition(
                Handle, time, out var last, context.Handle);
            GC.KeepAlive(this);
            GC.KeepAlive(context);
            TracksRuntime.CheckError();
            isLast = last != 0;
            return TracksValue.FromNative(raw);
        }

        protected override void DestroyNative(IntPtr handle) => NativeMethods.base_point_definition_free(handle);

        internal static NativeWrapBaseValueType ToNativeType(TracksValueType type)
        {
            return type switch
            {
                TracksValueType.Vector3 => NativeWrapBaseValueType.Vec3,
                TracksValueType.Quaternion => NativeWrapBaseValueType.Quat,
                TracksValueType.Vector4 => NativeWrapBaseValueType.Vec4,
                TracksValueType.Float => NativeWrapBaseValueType.Float,
                _ => throw new ArgumentOutOfRangeException(nameof(type), type, "Unknown point definition value type."),
            };
        }
    }

    /// <summary>A float point definition.</summary>
    public sealed class FloatPointDefinition : PointDefinition
    {
        private FloatPointDefinition(IntPtr handle) : base(handle) { }

        /// <summary>Parse a float point definition from JSON text.</summary>
        public static FloatPointDefinition Parse(string json, BaseProviderContext context)
        {
            ArgumentNullException.ThrowIfNull(json);
            ArgumentNullException.ThrowIfNull(context);
            var handle = NativeMethods.tracks_make_float_point_definition_from_json(json, context.Handle);
            GC.KeepAlive(context);
            return new FloatPointDefinition(CreateChecked(handle));
        }

        public override ulong Count
        {
            get
            {
                var count = NativeMethods.tracks_float_count(Handle);
                GC.KeepAlive(this);
                return count.ToUInt64();
            }
        }

        public override bool HasBaseProvider
        {
            get
            {
                var value = NativeMethods.tracks_float_has_base_provider(Handle);
                GC.KeepAlive(this);
                TracksRuntime.CheckError();
                return value != 0;
            }
        }

        public override TracksValueType ValueType => TracksValueType.Float;

        public override TracksValue Interpolate(float time, BaseProviderContext context, out bool isLast)
        {
            var result = InterpolateResult(time, context);
            isLast = result.IsLast;
            return TracksValue.FromFloat(result.Value);
        }

        /// <summary>Interpolate and return the typed result.</summary>
        public FloatInterpolationResult InterpolateResult(float time, BaseProviderContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            var result = NativeMethods.tracks_interpolate_float(Handle, time, context.Handle);
            GC.KeepAlive(this);
            GC.KeepAlive(context);
            TracksRuntime.CheckError();
            return new FloatInterpolationResult(result.Value, result.IsLast != 0);
        }

        /// <summary>Sample the definition at many times at once.</summary>
        public float[] InterpolateBatch(float[] times, BaseProviderContext context)
        {
            ArgumentNullException.ThrowIfNull(times);
            ArgumentNullException.ThrowIfNull(context);
            if (times.Length == 0) return Array.Empty<float>();

            var output = new float[times.Length];
            // `fixed` pins both arrays so the GC cannot move them while native code
            // writes to them. Both hold times.Length elements, the count passed in, so
            // the native loop stays in bounds; it does not keep the pointers after it returns.
            unsafe
            {
                fixed (float* timesPtr = times)
                fixed (float* outputPtr = output)
                {
                    NativeMethods.tracks_interpolate_float_batch(
                        Handle, timesPtr, outputPtr, new UIntPtr((uint)times.Length), context.Handle);
                    GC.KeepAlive(this);
                    GC.KeepAlive(context);
                }
            }
            TracksRuntime.CheckError();
            return output;
        }

        protected override void DestroyNative(IntPtr handle) => NativeMethods.tracks_free_float_point_definition(handle);
    }

    /// <summary>A Vector3 point definition.</summary>
    public sealed class Vector3PointDefinition : PointDefinition
    {
        private Vector3PointDefinition(IntPtr handle) : base(handle) { }

        /// <summary>Parse a Vector3 point definition from JSON text.</summary>
        public static Vector3PointDefinition Parse(string json, BaseProviderContext context)
        {
            ArgumentNullException.ThrowIfNull(json);
            ArgumentNullException.ThrowIfNull(context);
            var handle = NativeMethods.tracks_make_vector3_point_definition_from_json(json, context.Handle);
            GC.KeepAlive(context);
            return new Vector3PointDefinition(CreateChecked(handle));
        }

        public override ulong Count
        {
            get
            {
                var count = NativeMethods.tracks_vector3_count(Handle);
                GC.KeepAlive(this);
                return count.ToUInt64();
            }
        }

        public override bool HasBaseProvider
        {
            get
            {
                var value = NativeMethods.tracks_vector3_has_base_provider(Handle);
                GC.KeepAlive(this);
                TracksRuntime.CheckError();
                return value != 0;
            }
        }

        public override TracksValueType ValueType => TracksValueType.Vector3;

        public override TracksValue Interpolate(float time, BaseProviderContext context, out bool isLast)
        {
            var result = InterpolateResult(time, context);
            isLast = result.IsLast;
            return TracksValue.FromVector3(result.Value);
        }

        /// <summary>Interpolate and return the typed result.</summary>
        public Vector3InterpolationResult InterpolateResult(float time, BaseProviderContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            var result = NativeMethods.tracks_interpolate_vector3(Handle, time, context.Handle);
            GC.KeepAlive(this);
            GC.KeepAlive(context);
            TracksRuntime.CheckError();
            return new Vector3InterpolationResult(
                new TracksVector3(result.Value.X, result.Value.Y, result.Value.Z), result.IsLast != 0);
        }

        /// <summary>Sample the definition at many times at once.</summary>
        public TracksVector3[] InterpolateBatch(float[] times, BaseProviderContext context)
        {
            ArgumentNullException.ThrowIfNull(times);
            ArgumentNullException.ThrowIfNull(context);
            if (times.Length == 0) return Array.Empty<TracksVector3>();

            var output = new NativeWrapVec3[times.Length];
            // `fixed` pins both arrays so the GC cannot move them while native code
            // writes to them. Both hold times.Length elements, the count passed in, so
            // the native loop stays in bounds; it does not keep the pointers after it returns.
            unsafe
            {
                fixed (float* timesPtr = times)
                fixed (NativeWrapVec3* outputPtr = output)
                {
                    NativeMethods.tracks_interpolate_vector3_batch(
                        Handle, timesPtr, outputPtr, new UIntPtr((uint)times.Length), context.Handle);
                    GC.KeepAlive(this);
                    GC.KeepAlive(context);
                }
            }
            TracksRuntime.CheckError();

            var result = new TracksVector3[output.Length];
            for (var i = 0; i < output.Length; i++)
            {
                result[i] = new TracksVector3(output[i].X, output[i].Y, output[i].Z);
            }
            return result;
        }

        protected override void DestroyNative(IntPtr handle) => NativeMethods.tracks_free_vector3_point_definition(handle);
    }

    /// <summary>A Vector4 point definition.</summary>
    public sealed class Vector4PointDefinition : PointDefinition
    {
        private Vector4PointDefinition(IntPtr handle) : base(handle) { }

        /// <summary>Parse a Vector4 point definition from JSON text.</summary>
        public static Vector4PointDefinition Parse(string json, BaseProviderContext context)
        {
            ArgumentNullException.ThrowIfNull(json);
            ArgumentNullException.ThrowIfNull(context);
            var handle = NativeMethods.tracks_make_vector4_point_definition_from_json(json, context.Handle);
            GC.KeepAlive(context);
            return new Vector4PointDefinition(CreateChecked(handle));
        }

        public override ulong Count
        {
            get
            {
                var count = NativeMethods.tracks_vector4_count(Handle);
                GC.KeepAlive(this);
                return count.ToUInt64();
            }
        }

        public override bool HasBaseProvider
        {
            get
            {
                var value = NativeMethods.tracks_vector4_has_base_provider(Handle);
                GC.KeepAlive(this);
                TracksRuntime.CheckError();
                return value != 0;
            }
        }

        public override TracksValueType ValueType => TracksValueType.Vector4;

        public override TracksValue Interpolate(float time, BaseProviderContext context, out bool isLast)
        {
            var result = InterpolateResult(time, context);
            isLast = result.IsLast;
            return TracksValue.FromVector4(result.Value);
        }

        /// <summary>Interpolate and return the typed result.</summary>
        public Vector4InterpolationResult InterpolateResult(float time, BaseProviderContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            var result = NativeMethods.tracks_interpolate_vector4(Handle, time, context.Handle);
            GC.KeepAlive(this);
            GC.KeepAlive(context);
            TracksRuntime.CheckError();
            return new Vector4InterpolationResult(
                new TracksVector4(result.Value.X, result.Value.Y, result.Value.Z, result.Value.W),
                result.IsLast != 0);
        }

        /// <summary>Sample the definition at many times at once.</summary>
        public TracksVector4[] InterpolateBatch(float[] times, BaseProviderContext context)
        {
            ArgumentNullException.ThrowIfNull(times);
            ArgumentNullException.ThrowIfNull(context);
            if (times.Length == 0) return Array.Empty<TracksVector4>();

            var output = new NativeWrapVec4[times.Length];
            // `fixed` pins both arrays so the GC cannot move them while native code
            // writes to them. Both hold times.Length elements, the count passed in, so
            // the native loop stays in bounds; it does not keep the pointers after it returns.
            unsafe
            {
                fixed (float* timesPtr = times)
                fixed (NativeWrapVec4* outputPtr = output)
                {
                    NativeMethods.tracks_interpolate_vector4_batch(
                        Handle, timesPtr, outputPtr, new UIntPtr((uint)times.Length), context.Handle);
                    GC.KeepAlive(this);
                    GC.KeepAlive(context);
                }
            }
            TracksRuntime.CheckError();

            var result = new TracksVector4[output.Length];
            for (var i = 0; i < output.Length; i++)
            {
                result[i] = new TracksVector4(output[i].X, output[i].Y, output[i].Z, output[i].W);
            }
            return result;
        }

        protected override void DestroyNative(IntPtr handle) => NativeMethods.tracks_free_vector4_point_definition(handle);
    }

    /// <summary>A quaternion point definition.</summary>
    public sealed class QuaternionPointDefinition : PointDefinition
    {
        private QuaternionPointDefinition(IntPtr handle) : base(handle) { }

        /// <summary>Parse a quaternion point definition from JSON text.</summary>
        public static QuaternionPointDefinition Parse(string json, BaseProviderContext context)
        {
            ArgumentNullException.ThrowIfNull(json);
            ArgumentNullException.ThrowIfNull(context);
            var handle = NativeMethods.tracks_make_quat_point_definition_from_json(json, context.Handle);
            GC.KeepAlive(context);
            return new QuaternionPointDefinition(CreateChecked(handle));
        }

        public override ulong Count
        {
            get
            {
                var count = NativeMethods.tracks_quat_count(Handle);
                GC.KeepAlive(this);
                return count.ToUInt64();
            }
        }

        public override bool HasBaseProvider
        {
            get
            {
                var value = NativeMethods.tracks_quat_has_base_provider(Handle);
                GC.KeepAlive(this);
                TracksRuntime.CheckError();
                return value != 0;
            }
        }

        public override TracksValueType ValueType => TracksValueType.Quaternion;

        public override TracksValue Interpolate(float time, BaseProviderContext context, out bool isLast)
        {
            var result = InterpolateResult(time, context);
            isLast = result.IsLast;
            return TracksValue.FromQuaternion(result.Value);
        }

        /// <summary>Interpolate and return the typed result.</summary>
        public QuaternionInterpolationResult InterpolateResult(float time, BaseProviderContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            var result = NativeMethods.tracks_interpolate_quat(Handle, time, context.Handle);
            GC.KeepAlive(this);
            GC.KeepAlive(context);
            TracksRuntime.CheckError();
            return new QuaternionInterpolationResult(
                new TracksQuaternion(result.Value.X, result.Value.Y, result.Value.Z, result.Value.W),
                result.IsLast != 0);
        }

        /// <summary>Sample the definition at many times at once.</summary>
        public TracksQuaternion[] InterpolateBatch(float[] times, BaseProviderContext context)
        {
            ArgumentNullException.ThrowIfNull(times);
            ArgumentNullException.ThrowIfNull(context);
            if (times.Length == 0) return Array.Empty<TracksQuaternion>();

            var output = new NativeWrapQuat[times.Length];
            // `fixed` pins both arrays so the GC cannot move them while native code
            // writes to them. Both hold times.Length elements, the count passed in, so
            // the native loop stays in bounds; it does not keep the pointers after it returns.
            unsafe
            {
                fixed (float* timesPtr = times)
                fixed (NativeWrapQuat* outputPtr = output)
                {
                    NativeMethods.tracks_interpolate_quat_batch(
                        Handle, timesPtr, outputPtr, new UIntPtr((uint)times.Length), context.Handle);
                    GC.KeepAlive(this);
                    GC.KeepAlive(context);
                }
            }
            TracksRuntime.CheckError();

            var result = new TracksQuaternion[output.Length];
            for (var i = 0; i < output.Length; i++)
            {
                result[i] = new TracksQuaternion(output[i].X, output[i].Y, output[i].Z, output[i].W);
            }
            return result;
        }

        protected override void DestroyNative(IntPtr handle) => NativeMethods.tracks_free_quat_point_definition(handle);
    }
}
