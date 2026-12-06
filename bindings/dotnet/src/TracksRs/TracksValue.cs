using System;
using TracksRs.Interop;

namespace TracksRs
{
    /// <summary>
    /// A value produced by interpolating a point definition or stored in a
    /// complex base value. Check <see cref="Type"/> before reading it.
    /// </summary>
    public readonly struct TracksValue : IEquatable<TracksValue>
    {
        private readonly float _x;
        private readonly float _y;
        private readonly float _z;
        private readonly float _w;

        private TracksValue(TracksValueType type, float x, float y, float z, float w)
        {
            Type = type;
            _x = x;
            _y = y;
            _z = z;
            _w = w;
        }

        public TracksValueType Type { get; }

        public bool IsFloat => Type == TracksValueType.Float;
        public bool IsVector3 => Type == TracksValueType.Vector3;
        public bool IsVector4 => Type == TracksValueType.Vector4;
        public bool IsQuaternion => Type == TracksValueType.Quaternion;

        public static TracksValue FromFloat(float value) =>
            new TracksValue(TracksValueType.Float, value, 0f, 0f, 0f);

        public static TracksValue FromVector3(TracksVector3 value) =>
            new TracksValue(TracksValueType.Vector3, value.X, value.Y, value.Z, 0f);

        public static TracksValue FromVector4(TracksVector4 value) =>
            new TracksValue(TracksValueType.Vector4, value.X, value.Y, value.Z, value.W);

        public static TracksValue FromQuaternion(TracksQuaternion value) =>
            new TracksValue(TracksValueType.Quaternion, value.X, value.Y, value.Z, value.W);

        public static implicit operator TracksValue(float value) => FromFloat(value);
        public static implicit operator TracksValue(TracksVector3 value) => FromVector3(value);
        public static implicit operator TracksValue(TracksVector4 value) => FromVector4(value);
        public static implicit operator TracksValue(TracksQuaternion value) => FromQuaternion(value);

        public float AsFloat()
        {
            if (!IsFloat) throw new InvalidCastException($"Value is {Type}, not Float.");
            return _x;
        }

        public TracksVector3 AsVector3()
        {
            if (!IsVector3) throw new InvalidCastException($"Value is {Type}, not Vector3.");
            return new TracksVector3(_x, _y, _z);
        }

        public TracksVector4 AsVector4()
        {
            if (!IsVector4) throw new InvalidCastException($"Value is {Type}, not Vector4.");
            return new TracksVector4(_x, _y, _z, _w);
        }

        public TracksQuaternion AsQuaternion()
        {
            if (!IsQuaternion) throw new InvalidCastException($"Value is {Type}, not Quaternion.");
            return new TracksQuaternion(_x, _y, _z, _w);
        }

        public bool TryAsFloat(out float value)
        {
            value = IsFloat ? _x : 0f;
            return IsFloat;
        }

        public bool TryAsVector3(out TracksVector3 value)
        {
            value = IsVector3 ? new TracksVector3(_x, _y, _z) : TracksVector3.Zero;
            return IsVector3;
        }

        public bool TryAsVector4(out TracksVector4 value)
        {
            value = IsVector4 ? new TracksVector4(_x, _y, _z, _w) : TracksVector4.Zero;
            return IsVector4;
        }

        public bool TryAsQuaternion(out TracksQuaternion value)
        {
            value = IsQuaternion ? new TracksQuaternion(_x, _y, _z, _w) : TracksQuaternion.Identity;
            return IsQuaternion;
        }

        public bool Equals(TracksValue other) =>
            Type == other.Type && _x.Equals(other._x) && _y.Equals(other._y) &&
            _z.Equals(other._z) && _w.Equals(other._w);

        public override bool Equals(object? obj) => obj is TracksValue other && Equals(other);

        public override int GetHashCode()
        {
            unchecked
            {
                var hash = (int)Type;
                hash = hash * 31 + _x.GetHashCode();
                hash = hash * 31 + _y.GetHashCode();
                hash = hash * 31 + _z.GetHashCode();
                hash = hash * 31 + _w.GetHashCode();
                return hash;
            }
        }

        public static bool operator ==(TracksValue left, TracksValue right) => left.Equals(right);
        public static bool operator !=(TracksValue left, TracksValue right) => !left.Equals(right);

        public override string ToString()
        {
            switch (Type)
            {
                case TracksValueType.Float: return $"Float({_x})";
                case TracksValueType.Vector3: return $"Vector3({_x}, {_y}, {_z})";
                case TracksValueType.Vector4: return $"Vector4({_x}, {_y}, {_z}, {_w})";
                case TracksValueType.Quaternion: return $"Quaternion({_x}, {_y}, {_z}, {_w})";
                default: return "Unknown";
            }
        }

        internal static TracksValue FromNative(NativeWrapBaseValue value)
        {
            switch (value.Type)
            {
                case NativeWrapBaseValueType.Vec3:
                    return FromVector3(new TracksVector3(value.Vec3.X, value.Vec3.Y, value.Vec3.Z));
                case NativeWrapBaseValueType.Quat:
                    return FromQuaternion(new TracksQuaternion(value.Quat.X, value.Quat.Y, value.Quat.Z, value.Quat.W));
                case NativeWrapBaseValueType.Vec4:
                    return FromVector4(new TracksVector4(value.Vec4.X, value.Vec4.Y, value.Vec4.Z, value.Vec4.W));
                case NativeWrapBaseValueType.Float:
                    return FromFloat(value.Float);
                default:
                    return new TracksValue(TracksValueType.Unknown, 0f, 0f, 0f, 0f);
            }
        }

        internal NativeWrapBaseValue ToNative()
        {
            var native = new NativeWrapBaseValue();
            switch (Type)
            {
                case TracksValueType.Float:
                    native.Type = NativeWrapBaseValueType.Float;
                    native.Float = _x;
                    break;
                case TracksValueType.Vector3:
                    native.Type = NativeWrapBaseValueType.Vec3;
                    native.Vec3 = new NativeWrapVec3(_x, _y, _z);
                    break;
                case TracksValueType.Vector4:
                    native.Type = NativeWrapBaseValueType.Vec4;
                    native.Vec4 = new NativeWrapVec4(_x, _y, _z, _w);
                    break;
                case TracksValueType.Quaternion:
                    native.Type = NativeWrapBaseValueType.Quat;
                    native.Quat = new NativeWrapQuat(_x, _y, _z, _w);
                    break;
                default:
                    throw new ArgumentException("Cannot marshal an unknown TracksValue.", nameof(Type));
            }
            return native;
        }
    }
}
