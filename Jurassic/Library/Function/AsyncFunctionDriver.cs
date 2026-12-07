using Jurassic.Compiler;

namespace Jurassic.Library
{
    /// <summary>
    /// Runs the body of an async function: the body runs until it suspends at an await
    /// expression, and resumes when the awaited value settles.  The promise returned by the
    /// function is resolved with the return value, or rejected with an uncaught exception.
    /// </summary>
    internal sealed class AsyncFunctionDriver
    {
        private readonly ScriptEngine engine;
        private readonly ExecutionContext context;
        private readonly FunctionMethodGenerator.FunctionDelegate body;
        private readonly object[] argumentValues;
        private readonly SuspendableFrame frame;
        private readonly PromiseInstance promise;

        // The reactions that resume the body after an await; created on the first await.
        private FunctionInstance onFulfilled;
        private FunctionInstance onRejected;

        private AsyncFunctionDriver(ExecutionContext context, FunctionMethodGenerator.FunctionDelegate body, object[] argumentValues)
        {
            this.engine = context.Engine;
            this.context = context;
            this.body = body;
            this.argumentValues = argumentValues;
            this.frame = new SuspendableFrame();
            context.Frame = this.frame;
            this.promise = new PromiseInstance(this.engine.Promise.InstancePrototype);
        }

        /// <summary>
        /// Calls an async function: runs the body until the first await (or until it completes),
        /// and returns the promise for the result.
        /// </summary>
        /// <param name="context"> The execution context of the function call. </param>
        /// <param name="body"> The generated method of the async function. </param>
        /// <param name="argumentValues"> The arguments passed to the function. </param>
        /// <returns> A promise that settles when the body completes. </returns>
        public static PromiseInstance Start(ExecutionContext context, FunctionMethodGenerator.FunctionDelegate body, object[] argumentValues)
        {
            var driver = new AsyncFunctionDriver(context, body, argumentValues);
            driver.Run(ResumeMode.Next, Undefined.Value, resuming: false);
            return driver.promise;
        }

        /// <summary>
        /// Runs the body until it suspends or completes.
        /// </summary>
        /// <param name="mode"> Whether the awaited value was fulfilled (Next) or rejected (Throw). </param>
        /// <param name="value"> The fulfilled value or the rejection reason. </param>
        /// <param name="resuming"> <c>false</c> for the first run of the body. </param>
        private void Run(ResumeMode mode, object value, bool resuming)
        {
            this.frame.Mode = mode;
            this.frame.Value = value;
            this.frame.Resuming = resuming;
            this.frame.Suspending = false;
            this.frame.Delegating = false;
            object result;
            try
            {
                result = this.body(this.context, this.argumentValues);
            }
            catch (JavaScriptException ex) when (this.engine.CanCatchException(ex))
            {
                // An uncaught exception rejects the promise.
                this.promise.Reject(ex.GetErrorObject(this.engine));
                return;
            }

            if (!this.frame.Suspending)
            {
                // The body completed.
                this.promise.Resolve(result ?? Undefined.Value);
                return;
            }

            // The body is suspended at an await expression: resume it when the awaited value
            // settles.
            var awaitedValue = this.frame.Value;
            this.frame.Value = null;
            if (this.onFulfilled == null)
            {
                this.onFulfilled = new ClrStubFunction(this.engine.FunctionInstancePrototype, "", 1,
                    (engine, thisObj, args) =>
                    {
                        Run(ResumeMode.Next, args.Length >= 1 ? args[0] : Undefined.Value, resuming: true);
                        return Undefined.Value;
                    });
                this.onRejected = new ClrStubFunction(this.engine.FunctionInstancePrototype, "", 1,
                    (engine, thisObj, args) =>
                    {
                        Run(ResumeMode.Throw, args.Length >= 1 ? args[0] : Undefined.Value, resuming: true);
                        return Undefined.Value;
                    });
            }
            // PromiseResolve(%Promise%, value) reads the "constructor" property of a promise; an
            // error is thrown at the await expression.
            PromiseInstance awaitedPromise;
            try
            {
                awaitedPromise = (PromiseInstance)PromiseInstance.PromiseResolve(this.engine, this.engine.Promise, awaitedValue);
            }
            catch (JavaScriptException ex) when (this.engine.CanCatchException(ex))
            {
                Run(ResumeMode.Throw, ex.GetErrorObject(this.engine), resuming: true);
                return;
            }
            awaitedPromise.PerformPromiseThen(this.onFulfilled, this.onRejected);
        }
    }
}
