using System;
using TracksRs.Interop;
using System.Numerics;

namespace TracksRs;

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

    public static TracksValue FromVector3(Vector3 value) =>
        new TracksValue(TracksValueType.Vector3, value.X, value.Y, value.Z, 0f);

    public static TracksValue FromVector4(Vector4 value) =>
        new TracksValue(TracksValueType.Vector4, value.X, value.Y, value.Z, value.W);

    public static TracksValue FromQuaternion(Quaternion value) =>
        new TracksValue(TracksValueType.Quaternion, value.X, value.Y, value.Z, value.W);

    public static implicit operator TracksValue(float value) => FromFloat(value);
    public static implicit operator TracksValue(Vector3 value) => FromVector3(value);
    public static implicit operator TracksValue(Vector4 value) => FromVector4(value);
    public static implicit operator TracksValue(Quaternion value) => FromQuaternion(value);

    public float AsFloat()
    {
        if (!IsFloat) throw new InvalidCastException($"Value is {Type}, not Float.");
        return _x;
    }

    public Vector3 AsVector3()
    {
        if (!IsVector3) throw new InvalidCastException($"Value is {Type}, not Vector3.");
        return new Vector3(_x, _y, _z);
    }

    public Vector4 AsVector4()
    {
        if (!IsVector4) throw new InvalidCastException($"Value is {Type}, not Vector4.");
        return new Vector4(_x, _y, _z, _w);
    }

    public Quaternion AsQuaternion()
    {
        if (!IsQuaternion) throw new InvalidCastException($"Value is {Type}, not Quaternion.");
        return new Quaternion(_x, _y, _z, _w);
    }

    public bool TryAsFloat(out float value)
    {
        value = IsFloat ? _x : 0f;
        return IsFloat;
    }

    public bool TryAsVector3(out Vector3 value)
    {
        value = IsVector3 ? new Vector3(_x, _y, _z) : Vector3.Zero;
        return IsVector3;
    }

    public bool TryAsVector4(out Vector4 value)
    {
        value = IsVector4 ? new Vector4(_x, _y, _z, _w) : Vector4.Zero;
        return IsVector4;
    }

    public bool TryAsQuaternion(out Quaternion value)
    {
        value = IsQuaternion ? new Quaternion(_x, _y, _z, _w) : Quaternion.Identity;
        return IsQuaternion;
    }

    public bool Equals(TracksValue other) =>
        Type == other.Type && _x.Equals(other._x) && _y.Equals(other._y) &&
        _z.Equals(other._z) && _w.Equals(other._w);

    public override bool Equals(object? obj) => obj is TracksValue other && Equals(other);

    public override int GetHashCode()
    {
        return (Type, _x, _y, _z, _w).GetHashCode();
    }

    public static bool operator ==(TracksValue left, TracksValue right) => left.Equals(right);
    public static bool operator !=(TracksValue left, TracksValue right) => !left.Equals(right);

    public override string ToString()
    {
        return Type switch
        {
            TracksValueType.Float => $"Float({_x})",
            TracksValueType.Vector3 => $"Vector3({_x}, {_y}, {_z})",
            TracksValueType.Vector4 => $"Vector4({_x}, {_y}, {_z}, {_w})",
            TracksValueType.Quaternion => $"Quaternion({_x}, {_y}, {_z}, {_w})",
            _ => "Unknown",
        };
    }

    internal static TracksValue FromNative(NativeWrapBaseValue value)
    {
        return value.Type switch
        {
            NativeWrapBaseValueType.Vec3 => FromVector3(new Vector3(value.Vec3.X, value.Vec3.Y, value.Vec3.Z)),
            NativeWrapBaseValueType.Quat => FromQuaternion(new Quaternion(value.Quat.X, value.Quat.Y, value.Quat.Z, value.Quat.W)),
            NativeWrapBaseValueType.Vec4 => FromVector4(new Vector4(value.Vec4.X, value.Vec4.Y, value.Vec4.Z, value.Vec4.W)),
            NativeWrapBaseValueType.Float => FromFloat(value.Float),
            _ => new TracksValue(TracksValueType.Unknown, 0f, 0f, 0f, 0f),
        };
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
