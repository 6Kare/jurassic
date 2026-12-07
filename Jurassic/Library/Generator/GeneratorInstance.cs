using System.Collections.Generic;
using Jurassic.Compiler;

namespace Jurassic.Library
{
    /// <summary>
    /// Represents a generator object, returned by calling a generator function.
    /// </summary>
    internal partial class GeneratorInstance : ObjectInstance
    {
        private enum GeneratorState
        {
            SuspendedStart,
            SuspendedYield,
            Executing,
            Completed,
        }

        private GeneratorState state;
        private ExecutionContext context;
        private FunctionMethodGenerator.FunctionDelegate body;
        private object[] argumentValues;
        private SuspendableFrame frame;

        // For yield*: the iterator being delegated to and its next() method.
        private ObjectInstance delegateIterator;
        private object delegateNextMethod;



        //     INITIALIZATION
        //_________________________________________________________________________________________

        /// <summary>
        /// Creates a new generator object.  The body has run up to the start of the function
        /// body and is suspended there.
        /// </summary>
        /// <param name="prototype"> The prototype of the generator object. </param>
        /// <param name="context"> The execution context of the generator function call. </param>
        /// <param name="body"> The generated method of the generator function. </param>
        /// <param name="argumentValues"> The arguments passed to the generator function. </param>
        internal GeneratorInstance(ObjectInstance prototype, ExecutionContext context,
            FunctionMethodGenerator.FunctionDelegate body, object[] argumentValues)
            : base(prototype)
        {
            this.state = GeneratorState.SuspendedStart;
            this.context = context;
            this.body = body;
            this.argumentValues = argumentValues;
            this.frame = context.Frame;
        }

        /// <summary>
        /// Creates the generator prototype object (%GeneratorPrototype%).
        /// </summary>
        /// <param name="engine"> The script environment. </param>
        internal static ObjectInstance CreatePrototype(ScriptEngine engine)
        {
            var result = ObjectInstance.CreateRawObject(engine.BaseIteratorPrototype);
            var properties = GetDeclarativeProperties(engine);
            properties.Add(new PropertyNameAndValue(Symbol.ToStringTag, "Generator", PropertyAttributes.Configurable));
            result.InitializeProperties(properties);
            return result;
        }



        //     JAVASCRIPT FUNCTIONS
        //_________________________________________________________________________________________

        /// <summary>
        /// Resumes the generator.
        /// </summary>
        /// <param name="value"> The value of the yield expression at which the generator is
        /// suspended. </param>
        /// <returns> An iterator result object. </returns>
        [JSInternalFunction(Name = "next")]
        public ObjectInstance Next(object value)
        {
            return Resume(ResumeMode.Next, value);
        }

        /// <summary>
        /// Resumes the generator with a return completion: finally blocks run, then the
        /// generator completes.
        /// </summary>
        /// <param name="value"> The value to return. </param>
        /// <returns> An iterator result object. </returns>
        [JSInternalFunction(Name = "return")]
        public ObjectInstance Return(object value)
        {
            return Resume(ResumeMode.Return, value);
        }

        /// <summary>
        /// Resumes the generator by throwing the given value at the point where it is
        /// suspended.
        /// </summary>
        /// <param name="value"> The value to throw. </param>
        /// <returns> An iterator result object. </returns>
        [JSInternalFunction(Name = "throw")]
        public ObjectInstance Throw(object value)
        {
            return Resume(ResumeMode.Throw, value);
        }



        //     IMPLEMENTATION
        //_________________________________________________________________________________________

        /// <summary>
        /// Resumes the generator.
        /// </summary>
        private ObjectInstance Resume(ResumeMode mode, object value)
        {
            if (this.state == GeneratorState.Executing)
                throw new JavaScriptException(ErrorType.TypeError, "Generator is already running.");

            // A generator that has not started completes without running its body.
            if (this.state == GeneratorState.SuspendedStart && mode != ResumeMode.Next)
                Complete();

            if (this.state == GeneratorState.Completed)
            {
                if (mode == ResumeMode.Throw)
                    throw new JavaScriptException(value, 0, null, null);
                return CreateIterResult(mode == ResumeMode.Return ? value : Undefined.Value, done: true);
            }

            if (this.delegateIterator != null)
                return ResumeDelegate(mode, value);
            return RunBody(mode, value);
        }

        /// <summary>
        /// Runs the body of the generator until it suspends or completes.
        /// </summary>
        private ObjectInstance RunBody(ResumeMode mode, object value)
        {
            this.state = GeneratorState.Executing;
            this.frame.Mode = mode;
            this.frame.Value = value;
            this.frame.Resuming = true;
            this.frame.Suspending = false;
            this.frame.Delegating = false;
            object result;
            bool completedNormally = false;
            try
            {
                result = this.body(this.context, this.argumentValues);
                completedNormally = true;
            }
            finally
            {
                // A finally block, unlike a catch block that rethrows, does not use more stack
                // space when the stack is nearly exhausted.
                if (!completedNormally)
                    Complete();
            }

            if (!this.frame.Suspending)
            {
                // The body completed.
                Complete();
                return CreateIterResult(result ?? Undefined.Value, done: true);
            }

            if (this.frame.Delegating)
            {
                // yield*: get the iterator to delegate to, then get its first result.
                var iterable = this.frame.Value;
                this.frame.Value = null;
                try
                {
                    var iterator = TypeUtilities.GetIterator(Engine, TypeConverter.ToObject(Engine, iterable));
                    if (iterator == null)
                        throw new JavaScriptException(ErrorType.TypeError, "The value of yield* is not iterable.");
                    this.delegateNextMethod = iterator["next"];
                    this.delegateIterator = iterator;
                }
                catch (JavaScriptException ex) when (Engine.CanCatchException(ex))
                {
                    return RunBody(ResumeMode.Throw, ex.GetErrorObject(Engine));
                }
                return ResumeDelegate(ResumeMode.Next, Undefined.Value);
            }

            // The body yielded a value.
            this.state = GeneratorState.SuspendedYield;
            var yieldedValue = this.frame.Value;
            this.frame.Value = null;
            return CreateIterResult(yieldedValue, done: false);
        }

        /// <summary>
        /// Forwards next(), return() or throw() to the iterator of a yield* expression.  When the
        /// iterator completes, the body continues.
        /// </summary>
        private ObjectInstance ResumeDelegate(ResumeMode mode, object value)
        {
            var iterator = this.delegateIterator;
            ObjectInstance innerResult;
            object completionValue = null;
            JavaScriptException thrown = null;
            this.state = GeneratorState.Executing;
            try
            {
                if (mode == ResumeMode.Next)
                {
                    innerResult = CallIteratorMethod(iterator, this.delegateNextMethod, value, "next");
                }
                else if (mode == ResumeMode.Throw)
                {
                    var throwMethod = iterator["throw"];
                    if (throwMethod == Undefined.Value || throwMethod == Null.Value)
                    {
                        // The iterator cannot handle the exception: close it, then throw a
                        // TypeError in the generator.
                        this.delegateIterator = null;
                        var returnMethod = iterator["return"];
                        if (returnMethod != Undefined.Value && returnMethod != Null.Value)
                            CallIteratorMethod(iterator, returnMethod, null, "return");
                        throw new JavaScriptException(ErrorType.TypeError, "The iterator does not have a 'throw' method.");
                    }
                    innerResult = CallIteratorMethod(iterator, throwMethod, value, "throw");
                }
                else
                {
                    var returnMethod = iterator["return"];
                    if (returnMethod == Undefined.Value || returnMethod == Null.Value)
                    {
                        this.delegateIterator = null;
                        return RunBody(ResumeMode.Return, value);
                    }
                    innerResult = CallIteratorMethod(iterator, returnMethod, value, "return");
                }

                if (!TypeConverter.ToBoolean(innerResult["done"]))
                {
                    // Pass the result of the iterator through, unchanged.
                    this.state = GeneratorState.SuspendedYield;
                    return innerResult;
                }

                // Getting the value is part of the yield* expression (an exception is thrown there).
                completionValue = innerResult["value"];
            }
            catch (JavaScriptException ex) when (Engine.CanCatchException(ex))
            {
                thrown = ex;
            }

            // Exceptions are thrown at the yield* expression.  The body resumes outside the catch
            // block, so that the stack is unwound first.
            if (thrown != null)
            {
                this.delegateIterator = null;
                return RunBody(ResumeMode.Throw, thrown.GetErrorObject(Engine));
            }

            // The iterator is done: the body continues (or returns) with its value.
            this.delegateIterator = null;
            this.delegateNextMethod = null;
            return RunBody(mode == ResumeMode.Return ? ResumeMode.Return : ResumeMode.Next, completionValue);
        }

        /// <summary>
        /// Calls a method of an iterator and checks the result is an object.
        /// </summary>
        private ObjectInstance CallIteratorMethod(ObjectInstance iterator, object method, object argument, string name)
        {
            if (!(method is FunctionInstance function))
                throw new JavaScriptException(ErrorType.TypeError, $"The iterator's '{name}' property is not a function.");
            var result = argument == null ? function.Call(iterator) : function.Call(iterator, argument);
            if (!(result is ObjectInstance resultObject))
                throw new JavaScriptException(ErrorType.TypeError, $"The iterator's '{name}' method did not return an object.");
            return resultObject;
        }

        /// <summary>
        /// Marks the generator as completed and releases the state it no longer needs.
        /// </summary>
        private void Complete()
        {
            this.state = GeneratorState.Completed;
            this.context = null;
            this.body = null;
            this.argumentValues = null;
            this.frame = null;
            this.delegateIterator = null;
            this.delegateNextMethod = null;
        }

        /// <summary>
        /// Creates an iterator result object.
        /// </summary>
        private ObjectInstance CreateIterResult(object value, bool done)
        {
            var result = Engine.Object.Construct();
            result.InitializeProperties(new List<PropertyNameAndValue>(2)
            {
                new PropertyNameAndValue("value", value, PropertyAttributes.FullAccess),
                new PropertyNameAndValue("done", done, PropertyAttributes.FullAccess),
            });
            return result;
        }
    }
}
