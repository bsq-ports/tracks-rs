using System;
using System.Runtime.InteropServices;

namespace TracksRs.Interop
{
    // All structs below mirror the #[repr(C)] layouts from shared/bindings.h.
    // Booleans are represented as byte so the managed and native ABI always
    // agree on size (C bool is one byte).

    [StructLayout(LayoutKind.Sequential)]
    internal struct NativeWrapVec3
    {
        public float X;
        public float Y;
        public float Z;

        public NativeWrapVec3(float x, float y, float z) { X = x; Y = y; Z = z; }
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct NativeWrapVec4
    {
        public float X;
        public float Y;
        public float Z;
        public float W;

        public NativeWrapVec4(float x, float y, float z, float w) { X = x; Y = y; Z = z; W = w; }
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct NativeWrapQuat
    {
        public float X;
        public float Y;
        public float Z;
        public float W;

        public NativeWrapQuat(float x, float y, float z, float w) { X = x; Y = y; Z = z; W = w; }
    }

    // WrapBaseValueType is #[repr(u8)] in Rust, so the whole value is 20 bytes:
    // one tag byte, three padding bytes, then a 16-byte union at offset 4.
    [StructLayout(LayoutKind.Explicit, Size = 20)]
    internal struct NativeWrapBaseValue
    {
        [FieldOffset(0)] public NativeWrapBaseValueType Type;
        [FieldOffset(4)] public NativeWrapVec3 Vec3;
        [FieldOffset(4)] public NativeWrapQuat Quat;
        [FieldOffset(4)] public NativeWrapVec4 Vec4;
        [FieldOffset(4)] public float Float;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct NativeWrappedValues
    {
        public IntPtr Values;
        public UIntPtr Length;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct NativeVec3Option
    {
        public NativeWrapVec3 Value;
        public byte HasValue;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct NativeQuatOption
    {
        public NativeWrapQuat Value;
        public byte HasValue;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct NativeVec4Option
    {
        public NativeWrapVec4 Value;
        public byte HasValue;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct NativeFloatOption
    {
        public float Value;
        public byte HasValue;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct NativeCPropertiesMap
    {
        public IntPtr Position;
        public IntPtr OffsetPosition;
        public IntPtr Rotation;
        public IntPtr OffsetRotation;
        public IntPtr Scale;
        public IntPtr LocalRotation;
        public IntPtr LocalPosition;
        public IntPtr Dissolve;
        public IntPtr DissolveArrow;
        public IntPtr Time;
        public IntPtr Cuttable;
        public IntPtr Color;
        public IntPtr Attentuation;
        public IntPtr FogOffset;
        public IntPtr HeightFogStartY;
        public IntPtr HeightFogHeight;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct NativeCPathPropertiesMap
    {
        public IntPtr Position;
        public IntPtr OffsetPosition;
        public IntPtr Rotation;
        public IntPtr OffsetRotation;
        public IntPtr Scale;
        public IntPtr LocalRotation;
        public IntPtr LocalPosition;
        public IntPtr DefinitePosition;
        public IntPtr Dissolve;
        public IntPtr DissolveArrow;
        public IntPtr Cuttable;
        public IntPtr Color;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct NativeCPropertiesValues
    {
        public NativeVec3Option Position;
        public NativeVec3Option OffsetPosition;
        public NativeQuatOption Rotation;
        public NativeQuatOption OffsetRotation;
        public NativeVec3Option Scale;
        public NativeQuatOption LocalRotation;
        public NativeVec3Option LocalPosition;
        public NativeFloatOption Dissolve;
        public NativeFloatOption DissolveArrow;
        public NativeFloatOption Time;
        public NativeFloatOption Cuttable;
        public NativeVec4Option Color;
        public NativeFloatOption Attentuation;
        public NativeFloatOption FogOffset;
        public NativeFloatOption HeightFogStartY;
        public NativeFloatOption HeightFogHeight;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct NativeCPathPropertiesValues
    {
        public NativeVec3Option Position;
        public NativeVec3Option OffsetPosition;
        public NativeQuatOption Rotation;
        public NativeQuatOption OffsetRotation;
        public NativeVec3Option Scale;
        public NativeQuatOption LocalRotation;
        public NativeVec3Option LocalPosition;
        public NativeFloatOption DefinitePosition;
        public NativeFloatOption Dissolve;
        public NativeFloatOption DissolveArrow;
        public NativeFloatOption Cuttable;
        public NativeVec4Option Color;
    }

    // CTimeUnit is (u64 seconds, u32 nanoseconds) and aligns to 8 bytes.
    [StructLayout(LayoutKind.Sequential)]
    internal struct NativeCTimeUnit
    {
        public ulong Seconds;
        public uint Nanoseconds;
    }

    // CValueNullable: bool at 0, WrapBaseValue at 4, total 24 bytes.
    [StructLayout(LayoutKind.Explicit, Size = 24)]
    internal struct NativeCValueNullable
    {
        [FieldOffset(0)] public byte HasValue;
        [FieldOffset(4)] public NativeWrapBaseValue Value;
    }

    // CValueProperty: CValueNullable at 0, CTimeUnit at 24, total 40 bytes.
    [StructLayout(LayoutKind.Explicit, Size = 40)]
    internal struct NativeCValueProperty
    {
        [FieldOffset(0)] public NativeCValueNullable Value;
        [FieldOffset(24)] public NativeCTimeUnit LastUpdated;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct NativeTrackKey
    {
        public ulong Value;

        public NativeTrackKey(ulong value) { Value = value; }
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct NativeCEventId
    {
        public NativeTrackKey TrackKey;
        public ulong Id;
    }

    [StructLayout(LayoutKind.Explicit, Size = 24)]
    internal struct NativeCEventType
    {
        [FieldOffset(0)] public NativeEventTypeKind Type;
        // Union: property string pointer or PropertyNames value.
        [FieldOffset(8)] public IntPtr PropertyString;
        [FieldOffset(8)] public uint PropertyName;
        [FieldOffset(16)] public NativeCEventPropertyIdType PropertyIdType;
    }

    // CEventData: float, int, uint, float, CEventType, TrackKeyFFI, pointer.
    [StructLayout(LayoutKind.Sequential)]
    internal struct NativeCEventData
    {
        public float RawDuration;
        public NativeEasing Easing;
        public uint Repeat;
        public float StartTime;
        public NativeCEventType EventType;
        public NativeTrackKey TrackKey;
        public IntPtr PointData;
    }

    [StructLayout(LayoutKind.Explicit, Size = 8)]
    internal struct NativeCPathBlend
    {
        [FieldOffset(0)] public byte Exists;
        [FieldOffset(1)] public byte HasPrevPoint;
        [FieldOffset(2)] public byte HasPoint;
        [FieldOffset(4)] public float InterpolateTime;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct NativeGameObject
    {
        public IntPtr Ptr;

        public NativeGameObject(IntPtr ptr) { Ptr = ptr; }
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct NativeFloatInterpolationResult
    {
        public float Value;
        public byte IsLast;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct NativeVector3InterpolationResult
    {
        public NativeWrapVec3 Value;
        public byte IsLast;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct NativeVector4InterpolationResult
    {
        public NativeWrapVec4 Value;
        public byte IsLast;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct NativeQuaternionInterpolationResult
    {
        public NativeWrapQuat Value;
        public byte IsLast;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct NativeCEventDataList
    {
        public IntPtr Events;
        public UIntPtr Length;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct NativeBaseFFIProviderValues
    {
        public IntPtr Fetch;
        public IntPtr UserData;
    }

    internal enum NativeWrapBaseValueType : byte
    {
        Unknown = 255,
        Vec3 = 0,
        Quat = 1,
        Vec4 = 2,
        Float = 3,
    }

    internal enum NativeEasing : int
    {
        EaseLinear = 0,
        EaseStep = 1,
        EaseInQuad = 2,
        EaseOutQuad = 3,
        EaseInOutQuad = 4,
        EaseInCubic = 5,
        EaseOutCubic = 6,
        EaseInOutCubic = 7,
        EaseInQuart = 8,
        EaseOutQuart = 9,
        EaseInOutQuart = 10,
        EaseInQuint = 11,
        EaseOutQuint = 12,
        EaseInOutQuint = 13,
        EaseInSine = 14,
        EaseOutSine = 15,
        EaseInOutSine = 16,
        EaseInCirc = 17,
        EaseOutCirc = 18,
        EaseInOutCirc = 19,
        EaseInExpo = 20,
        EaseOutExpo = 21,
        EaseInOutExpo = 22,
        EaseInElastic = 23,
        EaseOutElastic = 24,
        EaseInOutElastic = 25,
        EaseInBack = 26,
        EaseOutBack = 27,
        EaseInOutBack = 28,
        EaseInBounce = 29,
        EaseOutBounce = 30,
        EaseInOutBounce = 31,
    }

    internal enum NativeEventTypeKind : uint
    {
        AnimateTrack = 0,
        AssignPathAnimation = 1,
    }

    internal enum NativeCEventPropertyIdType : int
    {
        CString = 0,
        PropertyName = 1,
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct NativeCGameObjectCallbackArg
    {
        public NativeGameObject GameObject;
        public byte Added;
    }
}
