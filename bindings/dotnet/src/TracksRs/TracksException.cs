using System;

namespace TracksRs
{
    /// <summary>
    /// Thrown when a native call reports an error. The native library catches
    /// every Rust panic at the FFI boundary, so a <see cref="TracksException"/>
    /// means the engine detected a problem instead of aborting the process.
    /// </summary>
    public class TracksException : Exception
    {
        public TracksException(string message) : base(message) { }

        public TracksException(string message, Exception innerException) : base(message, innerException) { }
    }
}
