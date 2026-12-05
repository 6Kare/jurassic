using Jurassic.Library;

namespace Jurassic.Compiler
{
    /// <summary>
    /// Indicates how a suspended function is resumed.
    /// </summary>
    internal enum ResumeMode
    {
        /// <summary>
        /// Continue normally; the value becomes the result of the suspending expression.
        /// </summary>
        Next,

        /// <summary>
        /// Throw the value at the point of suspension.
        /// </summary>
        Throw,

        /// <summary>
        /// Return the value at the point of suspension (finally blocks are run).
        /// </summary>
        Return,
    }

    /// <summary>
    /// The state of a suspendable function (e.g. a generator) that is kept between calls to its
    /// generated method.  The generated code reads and writes the fields directly.
    /// </summary>
    internal sealed class SuspendableFrame
    {
        /// <summary>
        /// The index of the resume point at which the function is suspended.
        /// </summary>
        public int State;

        /// <summary>
        /// <c>true</c> while the generated method is jumping to the resume point.
        /// </summary>
        public bool Resuming;

        /// <summary>
        /// <c>true</c> when the generated method returned because the function suspended (as
        /// opposed to completing).  Finally blocks are skipped while this is set.
        /// </summary>
        public bool Suspending;

        /// <summary>
        /// <c>true</c> if the function suspended at a <c>yield*</c> expression; <see cref="Value"/>
        /// then holds the iterable to delegate to.
        /// </summary>
        public bool Delegating;

        /// <summary>
        /// <c>true</c> if the function suspended at an <c>await</c> expression (rather than a
        /// <c>yield</c>); <see cref="Value"/> then holds the awaited value.  Only used by async
        /// generators, which can suspend at both.
        /// </summary>
        public bool Awaiting;

        /// <summary>
        /// The values of the IL local variables, saved when the function suspends.
        /// </summary>
        public object[] Locals;

        /// <summary>
        /// The value passed out of the function when it suspends (e.g. the yielded value), or
        /// into the function when it resumes (e.g. the argument of next()).
        /// </summary>
        public object Value;

        /// <summary>
        /// How the function is resumed.
        /// </summary>
        public ResumeMode Mode;

        /// <summary>
        /// Called by the generated code at a resume point.  Throws the resume value if the
        /// function is resumed with a throw completion.
        /// </summary>
        /// <param name="lineNumber"> The line number of the resume point. </param>
        /// <param name="sourcePath"> The path of the source file. </param>
        /// <param name="functionName"> The name of the function. </param>
        /// <returns> <c>true</c> if the function should return <see cref="Value"/>; <c>false</c>
        /// if it should continue normally. </returns>
        public bool CheckResumeMode(int lineNumber, string sourcePath, string functionName)
        {
            if (this.Mode == ResumeMode.Throw)
                throw new JavaScriptException(this.Value, lineNumber, sourcePath, functionName);
            return this.Mode == ResumeMode.Return;
        }
    }
}
