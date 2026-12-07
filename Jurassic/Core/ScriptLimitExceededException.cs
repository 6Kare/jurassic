using System;

namespace Jurassic
{
    /// <summary>
    /// The exception that is thrown when script execution exceeds a limit set on the
    /// <see cref="ScriptEngine"/>, such as <see cref="ScriptEngine.AllocationLimit"/>.  It
    /// cannot be caught by script code.
    /// </summary>
    public sealed class ScriptLimitExceededException : Exception
    {
        /// <summary>
        /// Creates a new ScriptLimitExceededException instance.
        /// </summary>
        /// <param name="message"> The error message. </param>
        public ScriptLimitExceededException(string message)
            : base(message)
        {
        }
    }
}
