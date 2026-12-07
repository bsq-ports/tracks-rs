using System;

namespace TracksRs;

/// <summary>Easing functions exposed by the native library.</summary>
public enum Easing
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

/// <summary>Well-known track property names.</summary>
public enum PropertyNames : uint
{
    Position = 0,
    OffsetPosition = 1,
    Rotation = 2,
    OffsetRotation = 3,
    Scale = 4,
    LocalRotation = 5,
    LocalPosition = 6,
    DefinitePosition = 7,
    Dissolve = 8,
    DissolveArrow = 9,
    Time = 10,
    Cuttable = 11,
    Color = 12,
    Attentuation = 13,
    FogOffset = 14,
    HeightFogStartY = 15,
    HeightFogHeight = 16,
    UnknownPropertyName = 17,
}

/// <summary>The value shape stored by a base value or point definition.</summary>
public enum TracksValueType : byte
{
    Vector3 = 0,
    Quaternion = 1,
    Vector4 = 2,
    Float = 3,
    Unknown = 255,
}

/// <summary>Event kinds understood by the coroutine and timeline managers.</summary>
public enum TracksEventKind : uint
{
    AnimateTrack = 0,
    AssignPathAnimation = 1,
}

/// <summary>The interpolation state of a path property.</summary>
public readonly struct PathBlend
{
    public readonly bool Exists;
    public readonly bool HasPreviousPoint;
    public readonly bool HasPoint;
    public readonly float InterpolateTime;

    public PathBlend(bool exists, bool hasPreviousPoint, bool hasPoint, float interpolateTime)
    {
        Exists = exists;
        HasPreviousPoint = hasPreviousPoint;
        HasPoint = hasPoint;
        InterpolateTime = interpolateTime;
    }
}

/// <summary>Identifies a track inside a <see cref="TracksHolder"/>.</summary>
public readonly struct TrackKey : IEquatable<TrackKey>
{
    public readonly ulong Value;

    public TrackKey(ulong value) { Value = value; }

    public bool IsNull => Value == ulong.MaxValue;

    public static TrackKey Null => new(ulong.MaxValue);

    public bool Equals(TrackKey other) => Value == other.Value;
    public override bool Equals(object? obj) => obj is TrackKey other && Equals(other);
    public override int GetHashCode() => Value.GetHashCode();
    public static bool operator ==(TrackKey left, TrackKey right) => left.Equals(right);
    public static bool operator !=(TrackKey left, TrackKey right) => !left.Equals(right);
    public override string ToString() => IsNull ? "TrackKey.Null" : $"TrackKey({Value})";
}

/// <summary>Identifies an event added to a <see cref="TimelineCoroutineManager"/>.</summary>
public readonly struct EventId
{
    public readonly TrackKey TrackKey;
    public readonly ulong Id;

    public EventId(TrackKey trackKey, ulong id) { TrackKey = trackKey; Id = id; }

    public bool IsValid => !TrackKey.IsNull && Id != ulong.MaxValue;

    public override string ToString() => IsValid ? $"EventId({TrackKey.Value}:{Id})" : "EventId.Invalid";
}

/// <summary>An instant of unix time as reported by the native clock.</summary>
public readonly struct TracksTime
{
    public readonly ulong Seconds;
    public readonly uint Nanoseconds;

    public TracksTime(ulong seconds, uint nanoseconds) { Seconds = seconds; Nanoseconds = nanoseconds; }

    public DateTimeOffset ToDateTimeOffset() =>
        DateTimeOffset.FromUnixTimeSeconds((long)Seconds).AddTicks(Nanoseconds / 100);

    public override string ToString() => $"{Seconds}s {Nanoseconds}ns";
}
