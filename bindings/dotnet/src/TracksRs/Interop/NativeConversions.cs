
namespace TracksRs.Interop
{
    /// <summary>Conversions from native option structs to the public nullable types.</summary>
    internal static class ValueOptions
    {
        internal static TracksVector3? FromVec3(in NativeVec3Option option) =>
            option.HasValue == 0 ? null : new TracksVector3(option.Value.X, option.Value.Y, option.Value.Z);

        internal static TracksQuaternion? FromQuat(in NativeQuatOption option) =>
            option.HasValue == 0 ? null :
            new TracksQuaternion(option.Value.X, option.Value.Y, option.Value.Z, option.Value.W);

        internal static TracksVector4? FromVec4(in NativeVec4Option option) =>
            option.HasValue == 0 ? null :
            new TracksVector4(option.Value.X, option.Value.Y, option.Value.Z, option.Value.W);

        internal static float? FromFloat(in NativeFloatOption option) =>
            option.HasValue == 0 ? null : option.Value;
    }

    /// <summary>Conversions from public types to their native layouts.</summary>
    internal static class NativeConversionExtensions
    {
        internal static NativeCEventId ToNative(this EventId id) =>
            new()
            {
                TrackKey = new NativeTrackKey(id.TrackKey.Value),
                Id = id.Id,
            };
    }
}
