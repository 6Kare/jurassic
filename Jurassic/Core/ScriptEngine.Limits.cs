using System;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using System.Threading;
using Jurassic.Library;

namespace Jurassic
{
    public sealed partial class ScriptEngine
    {

        //     CANCELLATION AND LIMITS
        //_________________________________________________________________________________________

        // The number of interrupt checks between two polls of the cancellation token and the
        // allocation counter.
        private const int InterruptCheckInterval = 1024;

        private int interruptCountdown = InterruptCheckInterval;
        private CancellationToken cancellationToken;
        private TimeSpan regexTimeout = Regex.InfiniteMatchTimeout;
        private long allocationLimit;
        private long allocatedBytes;
        private long allocationBaseline;
        private int allocationThreadId;

        /// <summary>
        /// Gets or sets a token that stops script execution when it is cancelled.  Script code
        /// polls the token at function entry and at loop iterations, and an
        /// <see cref="OperationCanceledException"/> is thrown when cancellation is requested.
        /// The exception cannot be caught by script code, and script <c>finally</c> blocks do
        /// not run.
        /// A long-running built-in operation (for example a single call to
        /// <c>String.prototype.repeat</c>) is not interrupted until it returns.  The state of
        /// an engine after it was cancelled is undefined; it should be discarded.
        /// </summary>
        public CancellationToken CancellationToken
        {
            get { return this.cancellationToken; }
            set
            {
                this.cancellationToken = value;
                this.interruptCountdown = 0;
            }
        }

        /// <summary>
        /// Gets or sets the maximum time a single regular expression match may take, or
        /// <see cref="Regex.InfiniteMatchTimeout"/> (the default) for no limit.  When the limit
        /// is exceeded a <see cref="RegexMatchTimeoutException"/> is thrown, which cannot be
        /// caught by script code (and script <c>finally</c> blocks do not run).  The value applies to regular expressions created after it
        /// was set.
        /// </summary>
        public TimeSpan RegexTimeout
        {
            get { return this.regexTimeout; }
            set
            {
                if (value != Regex.InfiniteMatchTimeout && (value <= TimeSpan.Zero || value.TotalMilliseconds >= int.MaxValue))
                    throw new ArgumentOutOfRangeException(nameof(value));
                this.regexTimeout = value;
            }
        }

        /// <summary>
        /// Gets or sets the approximate number of bytes that script execution may allocate, or
        /// <c>0</c> (the default) for no limit.  Allocations are counted (on the threads that
        /// run script code) from the time this property is set, and a
        /// <see cref="ScriptLimitExceededException"/> is thrown when the count exceeds the
        /// limit.  The exception cannot be caught by script code (and script <c>finally</c>
        /// blocks do not run).  The count is approximate:
        /// it is updated at the same points where the <see cref="CancellationToken"/> is
        /// polled, and it is a measure of the allocation rate rather than of the memory that
        /// is in use.
        /// </summary>
        public long AllocationLimit
        {
            get { return this.allocationLimit; }
            set
            {
                if (value < 0)
                    throw new ArgumentOutOfRangeException(nameof(value));
                this.allocationLimit = value;
                this.allocatedBytes = 0;
                this.allocationThreadId = 0;
                this.interruptCountdown = 0;
            }
        }

        /// <summary>
        /// Called by generated code at function entry: checks there is enough stack space left,
        /// then checks for cancellation.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal void OnFunctionEntry()
        {
            if (!RuntimeHelpers.TryEnsureSufficientExecutionStack())
                ThrowStackOverflow();
            if (--this.interruptCountdown <= 0)
                OnInterruptCheck();
        }

        /// <summary>
        /// Called by generated code at each loop iteration: checks for cancellation.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal void CheckInterrupt()
        {
            if (--this.interruptCountdown <= 0)
                OnInterruptCheck();
        }

        /// <summary>
        /// Throws a RangeError if there is not enough stack space left to continue.  Called by
        /// recursive built-in code (the parser, JSON, nested calls).
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static void EnsureSufficientStack()
        {
            if (!RuntimeHelpers.TryEnsureSufficientExecutionStack())
                ThrowStackOverflow();
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void ThrowStackOverflow()
        {
            throw new JavaScriptException(ErrorType.RangeError, "Maximum call stack size exceeded.");
        }

        /// <summary>
        /// Polls the cancellation token and the allocation counter.
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private void OnInterruptCheck()
        {
            this.interruptCountdown = InterruptCheckInterval;
            this.cancellationToken.ThrowIfCancellationRequested();
            if (this.allocationLimit > 0)
            {
                long current = GC.GetAllocatedBytesForCurrentThread();
                int threadId = Environment.CurrentManagedThreadId;
                if (threadId == this.allocationThreadId)
                    this.allocatedBytes += current - this.allocationBaseline;
                this.allocationBaseline = current;
                this.allocationThreadId = threadId;
                if (this.allocatedBytes > this.allocationLimit)
                    throw new ScriptLimitExceededException($"The script allocated more than {this.allocationLimit} bytes.");
            }
        }

        /// <summary>
        /// Called when the host starts running script code (outside any script code): polls the
        /// cancellation token, and ignores what the host allocated since script code last ran.
        /// </summary>
        internal void OnScriptEntry()
        {
            this.cancellationToken.ThrowIfCancellationRequested();
            if (this.allocationLimit > 0 && this.stackFrameCount == 0)
                this.allocationThreadId = 0;
        }
    }
}
