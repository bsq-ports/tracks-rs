using System;
using TracksRs.Interop;

#if NETSTANDARD2_0
using ArgumentNullException = TracksRs.Compat.ArgumentNullExceptionCompat;
#endif

namespace TracksRs
{
    /// <summary>
    /// Holds the base values (song time, score, player transforms, colors...)
    /// that point definitions and providers read. All members are thread-affine,
    /// like the native context.
    /// </summary>
    public sealed class BaseProviderContext : TracksNativeObject
    {
        /// <summary>Create an empty context.</summary>
        public BaseProviderContext() : base(CreateContext(), true) { }

        private static IntPtr CreateContext()
        {
            var pointer = NativeMethods.base_provider_context_create();
            TracksRuntime.CheckError();
            if (pointer == IntPtr.Zero)
            {
                throw new TracksException("Failed to create a native BaseProviderContext.");
            }
            return pointer;
        }

        protected override void DestroyNative(IntPtr handle) => NativeMethods.base_provider_context_destroy(handle);

        /// <summary>Set a base value by name (for example <c>baseSongTime</c>).</summary>
        public void SetValue(string name, TracksValue value)
        {
            ArgumentNullException.ThrowIfNull(name);
            NativeMethods.base_provider_context_set_value(Handle, name, value.ToNative());
            GC.KeepAlive(this);
            TracksRuntime.CheckError();
        }

        /// <summary>
        /// Set every assigned value in <paramref name="batch"/> in one native call. Use this
        /// for values that change every frame (song time, head and hand transforms, colors).
        /// </summary>
        public void SetValues(BaseValueBatch batch)
        {
            ArgumentNullException.ThrowIfNull(batch);
            batch.Apply(Handle);
            GC.KeepAlive(this);
            GC.KeepAlive(batch);
            TracksRuntime.CheckError();
        }

        /// <summary>Set a float base value.</summary>
        public void SetFloat(string name, float value) => SetValue(name, TracksValue.FromFloat(value));

        /// <summary>Set a Vector3 base value.</summary>
        public void SetVector3(string name, TracksVector3 value) => SetValue(name, TracksValue.FromVector3(value));

        /// <summary>Set a Vector4 base value.</summary>
        public void SetVector4(string name, TracksVector4 value) => SetValue(name, TracksValue.FromVector4(value));

        /// <summary>Set a quaternion base value.</summary>
        public void SetQuaternion(string name, TracksQuaternion value) => SetValue(name, TracksValue.FromQuaternion(value));

        /// <summary>
        /// Read a base value. Throws <see cref="TracksException"/> if the value is
        /// missing; use <see cref="TryGetValue"/> for a non-throwing probe.
        /// </summary>
        public TracksValue GetValue(string name)
        {
            ArgumentNullException.ThrowIfNull(name);
            var raw = NativeMethods.base_provider_context_get_value(Handle, name);
            GC.KeepAlive(this);
            TracksRuntime.CheckError();
            return TracksValue.FromNative(raw);
        }

        /// <summary>Try to read a base value without throwing.</summary>
        public bool TryGetValue(string name, out TracksValue value)
        {
            ArgumentNullException.ThrowIfNull(name);

            // Drop stale diagnostics so a failed probe cannot be confused with
            // an earlier error on this thread.
            TracksRuntime.ClearError();
            var raw = NativeMethods.base_provider_context_get_value(Handle, name);
            GC.KeepAlive(this);
            if (TracksRuntime.TryTakeError(out _))
            {
                value = default;
                return false;
            }
            value = TracksValue.FromNative(raw);
            return true;
        }

        /// <summary>
        /// Read a base value flattened into floats (1, 3 or 4 components).
        /// </summary>
        public float[] GetValues(string name)
        {
            ArgumentNullException.ThrowIfNull(name);

            // Note: the native `base_provider_context_get_values_array` returns a
            // borrow of a temporary value and is therefore not safe to use across
            // the ABI. Flatten the owned value instead.
            var value = GetValue(name);
            switch (value.Type)
            {
                case TracksValueType.Float:
                    return new[] { value.AsFloat() };
                case TracksValueType.Vector3:
                {
                    var v = value.AsVector3();
                    return new[] { v.X, v.Y, v.Z };
                }
                case TracksValueType.Vector4:
                {
                    var v = value.AsVector4();
                    return new[] { v.X, v.Y, v.Z, v.W };
                }
                case TracksValueType.Quaternion:
                {
                    var v = value.AsQuaternion();
                    return new[] { v.X, v.Y, v.Z, v.W };
                }
                default:
                    return Array.Empty<float>();
            }
        }

        /// <summary>Value type of a named base value.</summary>
        public TracksValueType GetType(string name)
        {
            ArgumentNullException.ThrowIfNull(name);
            var raw = NativeMethods.base_provider_context_get_type(Handle, name);
            GC.KeepAlive(this);
            TracksRuntime.CheckError();
            return FromNativeType(raw);
        }

        /// <summary>Advance time-smoothing providers by <paramref name="deltaTime"/> seconds.</summary>
        public void Update(float deltaTime)
        {
            NativeMethods.base_provider_context_update(Handle, deltaTime);
            GC.KeepAlive(this);
            TracksRuntime.CheckError();
        }

        internal static TracksValueType FromNativeType(NativeWrapBaseValueType type)
        {
            return type switch
            {
                NativeWrapBaseValueType.Vec3 => TracksValueType.Vector3,
                NativeWrapBaseValueType.Quat => TracksValueType.Quaternion,
                NativeWrapBaseValueType.Vec4 => TracksValueType.Vector4,
                NativeWrapBaseValueType.Float => TracksValueType.Float,
                _ => TracksValueType.Unknown,
            };
        }
    }
}
