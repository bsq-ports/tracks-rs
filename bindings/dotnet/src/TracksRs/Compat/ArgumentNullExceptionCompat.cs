#if NETSTANDARD2_0
using System;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;

namespace TracksRs.Compat
{
    /// <summary>
    /// Supplies <c>ArgumentNullException.ThrowIfNull</c> (added in .NET 6) to the
    /// .NET Standard 2.0 build. Source files alias
    /// <see cref="System.ArgumentNullException"/> to this type on that target, so
    /// call sites can use the modern API on every framework.
    /// </summary>
    internal sealed class ArgumentNullExceptionCompat : ArgumentNullException
    {
        public ArgumentNullExceptionCompat() { }

        public ArgumentNullExceptionCompat(string paramName) : base(paramName) { }

        public ArgumentNullExceptionCompat(string message, Exception innerException)
            : base(message, innerException) { }

        public static void ThrowIfNull(
            [NotNull] object? argument,
            [CallerArgumentExpression("argument")] string? paramName = null)
        {
            if (argument is null)
            {
                throw new ArgumentNullException(paramName);
            }
        }
    }
}
#endif
