using System;
using System.Threading;
using System.Threading.Tasks;
using Jurassic.Compiler;
using Jurassic.Library;

namespace Jurassic
{
    public sealed partial class ScriptEngine
    {
        //     ASYNCHRONOUS EXECUTION (IMPLICIT AWAIT)
        //_________________________________________________________________________________________
        //
        // EvaluateAsync and ExecuteAsync compile the top-level code of a script so that a call
        // to a [JSFunction] method that has an asynchronous variant (another [JSFunction] method
        // named like it followed by "Async") calls the variant and waits for its task without
        // blocking a thread.  The script is
        // not changed: no await keyword is needed, and code in functions (including callbacks)
        // calls the synchronous method as Execute and Evaluate do.
        //_________________________________________________________________________________________

        // The number of tasks converted to promises (by PromiseConstructor.FromTask) whose
        // completion has not been queued yet.
        private int pendingHostTaskCount;

        // Completed when an event is queued or a host task completes, while RunEventQueueAsync
        // waits; otherwise null.
        private TaskCompletionSource eventQueueSignal;

        /// <summary>
        /// Records that a task was converted to a promise (see
        /// <see cref="PromiseConstructor.FromTask(Task)"/>), which settles when an event queue
        /// action is queued after the task completes.
        /// </summary>
        internal void BeginHostTask()
        {
            Interlocked.Increment(ref this.pendingHostTaskCount);
        }

        /// <summary>
        /// Records that the event queue action of a converted task was queued (called from any
        /// thread).
        /// </summary>
        internal void EndHostTask()
        {
            Interlocked.Decrement(ref this.pendingHostTaskCount);
            SignalEventQueueWaiter();
        }

        /// <summary>
        /// Wakes up <see cref="RunEventQueueAsync"/> if it is waiting (called from any thread).
        /// </summary>
        private void SignalEventQueueWaiter()
        {
            Volatile.Read(ref this.eventQueueSignal)?.TrySetResult();
        }

        /// <summary>
        /// Runs the event queue until it is empty and no converted task or module load is
        /// pending, waiting for them without blocking a thread.
        /// </summary>
        private async Task RunEventQueueAsync()
        {
            try
            {
                while (true)
                {
                    if (ExecuteNextEventQueueAction())
                        continue;

                    // Publish the signal before checking, so that an event queued after the
                    // check completes it.
                    var signal = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                    Volatile.Write(ref this.eventQueueSignal, signal);
                    if (this.EventQueueCount > 0)
                        continue;
                    if (Volatile.Read(ref this.pendingHostTaskCount) == 0 && Volatile.Read(ref this.pendingModuleLoadCount) == 0)
                        return;
                    await signal.Task.WaitAsync(this.CancellationToken).ConfigureAwait(false);
                }
            }
            finally
            {
                Volatile.Write(ref this.eventQueueSignal, null);
            }
        }

        /// <summary>
        /// Executes the given source code, like <see cref="Evaluate(string)"/>, waiting for the
        /// asynchronous variants of .NET methods without blocking a thread (see
        /// <see cref="EvaluateAsync(ScriptSource)"/>).
        /// </summary>
        /// <param name="code"> The javascript source code to execute. </param>
        /// <returns> A task whose result is the result of executing the source code. </returns>
        /// <exception cref="ArgumentNullException"> <paramref name="code"/> is a <c>null</c> reference. </exception>
        public Task<object> EvaluateAsync(string code)
        {
            return EvaluateAsync(new StringScriptSource(code));
        }

        /// <summary>
        /// Executes the given source code, like <see cref="Evaluate(ScriptSource)"/>, waiting for
        /// the asynchronous variants of .NET methods without blocking a thread.
        /// </summary>
        /// <param name="source"> The javascript source code to execute. </param>
        /// <returns> A task whose result is the result of executing the source code (the same
        /// value <see cref="Evaluate(ScriptSource)"/> returns). </returns>
        /// <exception cref="ArgumentNullException"> <paramref name="source"/> is a <c>null</c> reference. </exception>
        /// <remarks>
        /// <para>The asynchronous variant of a function defined with <see cref="JSFunctionAttribute"/>
        /// is another such function whose .NET methods return a <see cref="Task"/>,
        /// <see cref="Task{TResult}"/>, <see cref="ValueTask"/> or <see cref="ValueTask{TResult}"/>
        /// and take the same script parameters (optionally followed by a
        /// <see cref="System.Threading.CancellationToken"/>, which receives
        /// <see cref="CancellationToken"/>), and whose .NET method name is the name of the .NET
        /// method followed by "Async" (e.g. <c>GetContent</c> and <c>GetContentAsync</c>) or
        /// whose script name is the script name followed by "Async" (e.g. <c>getContent</c> and
        /// <c>getContentAsync</c>).  Script code can also call the asynchronous variant itself:
        /// it returns a promise.</para>
        /// <para>A call in the top-level code of the script (outside any function) to a function
        /// that has an asynchronous variant calls the variant.  If its task has already
        /// completed, its result is used directly; otherwise the script is suspended, no thread is
        /// used while the task runs, and the script resumes (possibly on another thread) with the
        /// result of the task, or the exception of the task is thrown at the call.  Calls inside
        /// functions, including callbacks such as those passed to
        /// <c>Array.prototype.forEach</c>, call the synchronous method, as do calls in code run by
        /// a direct <c>eval</c>.</para>
        /// <para>After the top-level code has completed, the event queue is run (see
        /// <see cref="ExecuteNextEventQueueAction"/>) until it is empty and no promise returned
        /// by a .NET method (see <see cref="PromiseConstructor.FromTask(Task)"/>) or module load
        /// is pending, without blocking a thread while waiting; so script code can await the
        /// promises of asynchronous variants in async functions.  The result is the completion
        /// value of the top-level code.  Promise jobs and event queue actions do not run while
        /// the top-level code is suspended.</para>
        /// <para><see cref="CancellationToken"/> cancels the script also while it waits.  The
        /// engine must not be used (for example to run other scripts or event queue actions)
        /// until the returned task has completed.</para>
        /// </remarks>
        public async Task<object> EvaluateAsync(ScriptSource source)
        {
            try
            {
                GlobalOrEvalMethodGenerator methodGen;
                try
                {
                    methodGen = GetCompiledCode(source, GlobalOrEvalMethodGenerator.GeneratorContext.GlobalEval, implicitAwait: true);
                }
                catch (SyntaxErrorException ex)
                {
                    throw new JavaScriptException(ErrorType.SyntaxError, ex.Message, ex.LineNumber, ex.SourcePath, ex);
                }

                // Execute
                this.ExecutionStarted?.Invoke(this, EventArgs.Empty);
                var result = await methodGen.ExecuteAsync(this, RuntimeScope.CreateGlobalScope(this), Global).ConfigureAwait(false);

                // Execute any pending callbacks, then the event queue.
                ExecutePostExecuteSteps();
                ClearPostExecuteSteps();
                await RunEventQueueAsync().ConfigureAwait(false);

                // Normalize the result (convert null to Undefined, double to int, etc).
                return TypeUtilities.NormalizeValue(result);
            }
            finally
            {
                // Ensure the list of post-execute steps is cleared if there is an exception.
                ClearPostExecuteSteps();
            }
        }

        /// <summary>
        /// Executes the given source code, like <see cref="Evaluate{T}(ScriptSource)"/>, waiting
        /// for the asynchronous variants of .NET methods without blocking a thread (see
        /// <see cref="EvaluateAsync(ScriptSource)"/>).
        /// </summary>
        /// <typeparam name="T"> The type to convert the result to. </typeparam>
        /// <param name="source"> The javascript source code to execute. </param>
        /// <returns> A task whose result is the result of executing the source code. </returns>
        /// <exception cref="ArgumentNullException"> <paramref name="source"/> is a <c>null</c> reference. </exception>
        public async Task<T> EvaluateAsync<T>(ScriptSource source)
        {
            return TypeConverter.ConvertTo<T>(this, await EvaluateAsync(source).ConfigureAwait(false));
        }

        /// <summary>
        /// Executes the given source code, like <see cref="Execute(string)"/>, waiting for the
        /// asynchronous variants of .NET methods without blocking a thread (see
        /// <see cref="EvaluateAsync(ScriptSource)"/>).
        /// </summary>
        /// <param name="code"> The javascript source code to execute. </param>
        /// <returns> A task that completes when the script has finished. </returns>
        /// <exception cref="ArgumentNullException"> <paramref name="code"/> is a <c>null</c> reference. </exception>
        public Task ExecuteAsync(string code)
        {
            return ExecuteAsync(new StringScriptSource(code));
        }

        /// <summary>
        /// Executes the given source code, like <see cref="Execute(ScriptSource)"/>, waiting for
        /// the asynchronous variants of .NET methods without blocking a thread (see
        /// <see cref="EvaluateAsync(ScriptSource)"/>).
        /// </summary>
        /// <param name="source"> The javascript source code to execute. </param>
        /// <returns> A task that completes when the script has finished. </returns>
        /// <exception cref="ArgumentNullException"> <paramref name="source"/> is a <c>null</c> reference. </exception>
        public async Task ExecuteAsync(ScriptSource source)
        {
            try
            {
                GlobalOrEvalMethodGenerator methodGen;
                try
                {
                    methodGen = GetCompiledCode(source, GlobalOrEvalMethodGenerator.GeneratorContext.Global, implicitAwait: true);
                }
                catch (SyntaxErrorException ex)
                {
                    throw new JavaScriptException(ErrorType.SyntaxError, ex.Message, ex.LineNumber, ex.SourcePath);
                }

                // Execute
                this.ExecutionStarted?.Invoke(this, EventArgs.Empty);
                await methodGen.ExecuteAsync(this, RuntimeScope.CreateGlobalScope(this), Global).ConfigureAwait(false);

                // Execute any pending callbacks, then the event queue.
                ExecutePostExecuteSteps();
                ClearPostExecuteSteps();
                await RunEventQueueAsync().ConfigureAwait(false);
            }
            finally
            {
                // Ensure the list of post-execute steps is cleared if there is an exception.
                ClearPostExecuteSteps();
            }
        }
    }
}
