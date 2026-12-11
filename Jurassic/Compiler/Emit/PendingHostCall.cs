using System;
using System.Collections.Concurrent;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;

namespace Jurassic.Compiler
{
    /// <summary>
    /// A call to the asynchronous variant of a .NET method (see
    /// <see cref="ScriptEngine.EvaluateAsync(ScriptSource)"/>) whose task had not completed when the method returned.  The top-level code of a script run with
    /// <see cref="ScriptEngine.EvaluateAsync(ScriptSource)"/> suspends with this object, and
    /// resumes with it when the task has completed.
    /// </summary>
    internal sealed class PendingHostCall
    {
        private readonly ScriptEngine engine;
        private readonly string functionName;

        private PendingHostCall(ScriptEngine engine, string functionName, Task task)
        {
            this.engine = engine;
            this.functionName = functionName;
            this.Task = task;
        }

        /// <summary>
        /// The script engine that made the call.
        /// </summary>
        public ScriptEngine Engine => this.engine;

        /// <summary>
        /// The task of the call.
        /// </summary>
        public Task Task { get; }

        /// <summary>
        /// Gets the result of a call to an asynchronous variant.
        /// </summary>
        /// <param name="engine"> The script engine. </param>
        /// <param name="functionName"> The name of the function (for stack traces). </param>
        /// <param name="returned"> The value the method returned: a task or a boxed value task. </param>
        /// <returns> The result of the task, converted to a script value, if the task has
        /// completed; otherwise a <see cref="PendingHostCall"/>. </returns>
        /// <exception cref="Exception"> The exception of the task, if it failed. </exception>
        public static object Start(ScriptEngine engine, string functionName, object returned)
        {
            if (returned == null || returned == Null.Value)
                throw new InvalidOperationException($"The asynchronous variant of '{functionName}' returned null instead of a task.");
            if (returned is ValueTask valueTask && valueTask.IsCompletedSuccessfully)
                return Undefined.Value;
            var task = ToTask(returned);
            if (task.IsCompleted)
                return GetResult(engine, functionName, task);
            return new PendingHostCall(engine, functionName, task);
        }

        /// <summary>
        /// Converts a task or a boxed value task to a task.
        /// </summary>
        /// <param name="task"> A <see cref="Task"/>, or a boxed <see cref="ValueTask"/> or
        /// <see cref="ValueTask{TResult}"/>. </param>
        /// <returns> The task. </returns>
        public static Task ToTask(object task)
        {
            switch (task)
            {
                case Task t:
                    return t;
                case ValueTask valueTask:
                    return valueTask.AsTask();
                default:
                    return GetValueTaskConverter(task.GetType())(task);
            }
        }

        /// <summary>
        /// Waits until the task has completed (successfully or not) or the token is cancelled,
        /// without blocking a thread.
        /// </summary>
        /// <param name="cancellationToken"> The token that cancels the wait. </param>
        /// <exception cref="OperationCanceledException"> The token was cancelled before the task
        /// completed. </exception>
        public async Task WaitAsync(CancellationToken cancellationToken)
        {
            await this.Task.WaitAsync(cancellationToken).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            if (!this.Task.IsCompleted)
                cancellationToken.ThrowIfCancellationRequested();
        }

        /// <summary>
        /// Gets the result of the completed task, converted to a script value, or throws the
        /// exception of the task.
        /// </summary>
        public object GetResult()
        {
            return GetResult(this.engine, this.functionName, this.Task);
        }

        /// <summary>
        /// Gets the result of a completed task, converted to a script value, or throws the
        /// exception of the task.  The result is converted as the binder converts the return
        /// value of a synchronous method: <c>null</c> becomes <c>null</c>, a result of type
        /// <c>object</c> is used as it is, and other results are converted as
        /// <see cref="ScriptEngine.SetGlobalValue(string, object)"/> converts values.  A task
        /// without a result gives <c>undefined</c>.
        /// </summary>
        private static object GetResult(ScriptEngine engine, string functionName, Task task)
        {
            if (!task.IsCompletedSuccessfully)
            {
                try
                {
                    // Throws the exception of the task (the first one, with its stack trace).
                    task.GetAwaiter().GetResult();
                }
                catch (JavaScriptException ex) when (ex.SetNativeLocation(functionName, engine))
                {
                    // Not reached.
                    throw;
                }
            }
            var info = GetResultInfo(task.GetType());
            if (info.Getter == null)
                return Undefined.Value;
            var value = info.Getter(task);
            if (value == null)
                return Null.Value;
            if (info.ResultType == typeof(object))
                return value;
            return engine.ToJavaScriptValue(value);
        }



        //     TYPE HELPERS
        //_________________________________________________________________________________________

        private readonly record struct ResultInfo(Type ResultType, Func<Task, object> Getter);

        private static readonly ConcurrentDictionary<Type, ResultInfo> resultInfos = new ConcurrentDictionary<Type, ResultInfo>();
        private static readonly ConcurrentDictionary<Type, Func<object, Task>> valueTaskConverters = new ConcurrentDictionary<Type, Func<object, Task>>();

        /// <summary>
        /// Gets the type of the result of a task type, and a function that reads it.  The getter
        /// is <c>null</c> if the task has no result.
        /// </summary>
        private static ResultInfo GetResultInfo(Type taskType)
        {
            return resultInfos.GetOrAdd(taskType, static type =>
            {
                // The task can be of a type derived from Task<T>, as the tasks of async methods are.
                for (; type != null && type != typeof(Task); type = type.BaseType)
                {
                    if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(Task<>))
                    {
                        var resultType = type.GetGenericArguments()[0];

                        // The tasks of async methods without a result are Task<VoidTaskResult>.
                        if (resultType.FullName == "System.Threading.Tasks.VoidTaskResult")
                            return default;
                        var getter = typeof(PendingHostCall)
                            .GetMethod(nameof(GetTaskResult), BindingFlags.NonPublic | BindingFlags.Static)
                            .MakeGenericMethod(resultType)
                            .CreateDelegate<Func<Task, object>>();
                        return new ResultInfo(resultType, getter);
                    }
                }
                return default;
            });
        }

        private static object GetTaskResult<T>(Task task)
        {
            return ((Task<T>)task).Result;
        }

        /// <summary>
        /// Gets a function that converts a boxed <see cref="ValueTask{TResult}"/> to a task.
        /// </summary>
        private static Func<object, Task> GetValueTaskConverter(Type valueTaskType)
        {
            return valueTaskConverters.GetOrAdd(valueTaskType, static type =>
            {
                if (!type.IsGenericType || type.GetGenericTypeDefinition() != typeof(ValueTask<>))
                    throw new InvalidOperationException($"Unsupported task type '{type}'.");
                return typeof(PendingHostCall)
                    .GetMethod(nameof(ValueTaskToTask), BindingFlags.NonPublic | BindingFlags.Static)
                    .MakeGenericMethod(type.GetGenericArguments()[0])
                    .CreateDelegate<Func<object, Task>>();
            });
        }

        private static Task ValueTaskToTask<T>(object valueTask)
        {
            return ((ValueTask<T>)valueTask).AsTask();
        }
    }
}
