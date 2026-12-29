#if NETSTANDARD2_0
using System;
using System.Diagnostics.CodeAnalysis;

namespace TracksRs.Compat;

/// <summary>
/// Supplies <c>ObjectDisposedException.ThrowIf</c> (added in .NET 7) to the
/// .NET Standard 2.0 build. Source files alias
/// <see cref="System.ObjectDisposedException"/> to this type on that target, so
/// call sites can use the modern API on every framework.
/// </summary>
internal sealed class ObjectDisposedExceptionCompat : ObjectDisposedException
{
    public ObjectDisposedExceptionCompat(string? objectName) : base(objectName) { }

    public static void ThrowIf([DoesNotReturnIf(true)] bool condition, object instance)
    {
        if (condition)
        {
            throw new ObjectDisposedException(instance?.GetType().FullName);
        }
    }
}
#endif
