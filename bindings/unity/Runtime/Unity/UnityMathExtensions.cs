namespace TracksRs.Unity
{
    /// <summary>
    /// Conversions between the <c>System.Numerics</c> types the library uses and Unity's
    /// math types. Both store the same floats in the same order, so each is a plain copy.
    /// </summary>
    public static class UnityMathExtensions
    {
        public static UnityEngine.Vector3 ToUnity(this System.Numerics.Vector3 value) =>
            new UnityEngine.Vector3(value.X, value.Y, value.Z);

        public static UnityEngine.Vector4 ToUnity(this System.Numerics.Vector4 value) =>
            new UnityEngine.Vector4(value.X, value.Y, value.Z, value.W);

        public static UnityEngine.Quaternion ToUnity(this System.Numerics.Quaternion value) =>
            new UnityEngine.Quaternion(value.X, value.Y, value.Z, value.W);

        /// <summary>A color property (r, g, b, a) as a Unity <see cref="UnityEngine.Color"/>.</summary>
        public static UnityEngine.Color ToUnityColor(this System.Numerics.Vector4 value) =>
            new UnityEngine.Color(value.X, value.Y, value.Z, value.W);

        public static System.Numerics.Vector3 ToNumerics(this UnityEngine.Vector3 value) =>
            new System.Numerics.Vector3(value.x, value.y, value.z);

        public static System.Numerics.Vector4 ToNumerics(this UnityEngine.Vector4 value) =>
            new System.Numerics.Vector4(value.x, value.y, value.z, value.w);

        public static System.Numerics.Quaternion ToNumerics(this UnityEngine.Quaternion value) =>
            new System.Numerics.Quaternion(value.x, value.y, value.z, value.w);

        public static System.Numerics.Vector4 ToNumerics(this UnityEngine.Color value) =>
            new System.Numerics.Vector4(value.r, value.g, value.b, value.a);
    }
}
