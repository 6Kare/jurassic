using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using Jurassic.Compiler;
using Binder = Jurassic.Compiler.Binder;

namespace Jurassic.Library
{
    /// <summary>
    /// Represents a JavaScript function implemented by one or more .NET methods.
    /// </summary>
    public class ClrFunction : FunctionInstance
    {
        object thisBinding;
        private Binder callBinder;
        private Binder constructBinder;

        /// <summary>
        /// Calls the asynchronous variants of the methods (see
        /// <see cref="ScriptEngine.EvaluateAsync(ScriptSource)"/>), or <c>null</c> if they have none.
        /// </summary>
        internal Binder AsyncCallBinder { get; set; }


        //     INITIALIZATION
        //_________________________________________________________________________________________

        /// <summary>
        /// Creates a new instance of a built-in constructor function.
        /// </summary>
        /// <param name="prototype"> The next object in the prototype chain. </param>
        /// <param name="name"> The name of the function. </param>
        /// <param name="instancePrototype">  </param>
        protected ClrFunction(ObjectInstance prototype, string name, ObjectInstance instancePrototype)
            : base(prototype)
        {
            if (name == null)
                throw new ArgumentNullException(nameof(name));
            if (instancePrototype == null)
                throw new ArgumentNullException(nameof(instancePrototype));

            // This is a constructor so ignore the "this" parameter when the function is called.
            thisBinding = this;

            // Search through every method in this type looking for [JSCallFunction] and [JSConstructorFunction] attributes.
            var callBinderMethods = new List<JSBinderMethod>(1);
            var constructBinderMethods = new List<JSBinderMethod>(1);
            var methods = this.GetType().GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly);
            foreach (var method in methods)
            {
                // Search for the [JSCallFunction] and [JSConstructorFunction] attributes.
                var callAttribute = (JSCallFunctionAttribute) Attribute.GetCustomAttribute(method, typeof(JSCallFunctionAttribute));
                var constructorAttribute = (JSConstructorFunctionAttribute)Attribute.GetCustomAttribute(method, typeof(JSConstructorFunctionAttribute));

                // Can't declare both attributes.
                if (callAttribute != null && constructorAttribute != null)
                    throw new InvalidOperationException("Methods cannot be marked with both [JSCallFunction] and [JSConstructorFunction].");

                if (callAttribute != null)
                {
                    // Method is marked with [JSCallFunction]
                    callBinderMethods.Add(new JSBinderMethod(method, callAttribute.Flags));
                }
                else if (constructorAttribute != null)
                {
                    var binderMethod = new JSBinderMethod(method, constructorAttribute.Flags);
                    constructBinderMethods.Add(binderMethod);
                    
                    // Constructors must return ObjectInstance or a derived type.
                    if (typeof(ObjectInstance).IsAssignableFrom(binderMethod.ReturnType) == false)
                        throw new InvalidOperationException(string.Format("Constructors must return {0} (or a derived type).", typeof(ObjectInstance).Name));
                }
            }

            // Initialize the Call function.
            if (callBinderMethods.Count > 0)
                this.callBinder = new JSBinder(callBinderMethods);
            else
                this.callBinder = new EmptyBinder();

            // Initialize the Construct function.
            if (constructBinderMethods.Count > 0)
                this.constructBinder = new JSBinder(constructBinderMethods);
            else
                this.constructBinder = new EmptyBinder();

            // Add function properties.
            this.FastSetProperty("length", this.callBinder.FunctionLength, PropertyAttributes.Configurable);
            this.FastSetProperty("name", name, PropertyAttributes.Configurable);
            this.FastSetProperty("prototype", instancePrototype, PropertyAttributes.Sealed);
            instancePrototype.FastSetProperty("constructor", this, PropertyAttributes.NonEnumerable);
        }

        /// <summary>
        /// Creates a new instance of a function which calls the given delegate.
        /// </summary>
        /// <param name="prototype"> The next object in the prototype chain. </param>
        /// <param name="delegateToCall"> The delegate to call. </param>
        /// <param name="name"> The name of the function.  Pass <c>null</c> to use the name of the
        /// delegate for the function name. </param>
        /// <param name="length"> The "typical" number of arguments expected by the function.  Pass
        /// <c>-1</c> to use the number of arguments expected by the delegate. </param>
        internal ClrFunction(ObjectInstance prototype, Delegate delegateToCall, string name = null, int length = -1)
            : base(prototype)
        {
            // Initialize the [[Call]] method.
            this.callBinder = new JSBinder(new JSBinderMethod(delegateToCall.Method));

            // If the delegate has a class instance, use that to call the method.
            this.thisBinding = delegateToCall.Target;

            // Add function properties.
            this.FastSetProperty("length", length >= 0 ? length : this.callBinder.FunctionLength, PropertyAttributes.Configurable);
            this.FastSetProperty("name", name != null ? name : this.callBinder.Name, PropertyAttributes.Configurable);
            //this.FastSetProperty("prototype", this.Engine.Object.Construct());
            //this.InstancePrototype.FastSetProperty("constructor", this, PropertyAttributes.NonEnumerable);
        }

        /// <summary>
        /// Creates a new instance of a function which calls one or more provided methods.
        /// </summary>
        /// <param name="prototype"> The next object in the prototype chain. </param>
        /// <param name="methods"> An enumerable collection of methods that logically comprise a
        /// single method group. </param>
        /// <param name="name"> The name of the function.  Pass <c>null</c> to use the name of the
        /// provided methods for the function name (in this case all the provided methods must have
        /// the same name). </param>
        /// <param name="length"> The "typical" number of arguments expected by the function.  Pass
        /// <c>-1</c> to use the maximum of arguments expected by any of the provided methods. </param>
        internal ClrFunction(ObjectInstance prototype, IEnumerable<JSBinderMethod> methods, string name = null, int length = -1)
            : base(prototype)
        {
            this.callBinder = new JSBinder(methods);

            // Add function properties.
            this.FastSetProperty("length", length >= 0 ? length : this.callBinder.FunctionLength, PropertyAttributes.Configurable);
            this.FastSetProperty("name", name == null ? this.callBinder.Name : name, PropertyAttributes.Configurable);
            //this.FastSetProperty("prototype", this.Engine.Object.Construct());
            //this.InstancePrototype.FastSetProperty("constructor", this, PropertyAttributes.NonEnumerable);
        }

        /// <summary>
        /// Creates a new instance of a function which calls the given binder.
        /// </summary>
        /// <param name="prototype"> The next object in the prototype chain. </param>
        /// <param name="binder"> An object representing a collection of methods to bind to. </param>
        internal ClrFunction(ObjectInstance prototype, Binder binder)
            : base(prototype)
        {
            this.callBinder = binder;

            // Add function properties.
            this.FastSetProperty("length", binder.FunctionLength, PropertyAttributes.Configurable);
            this.FastSetProperty("name", binder.Name, PropertyAttributes.Configurable);
            //this.FastSetProperty("prototype", this.Engine.Object.Construct());
            //this.InstancePrototype.FastSetProperty("constructor", this, PropertyAttributes.NonEnumerable);
        }



        /// <summary>
        /// Creates a new instance of a function which calls the given binder, with the given name
        /// and length.
        /// </summary>
        /// <param name="prototype"> The next object in the prototype chain. </param>
        /// <param name="binder"> An object representing a collection of methods to bind to. </param>
        /// <param name="name"> The name of the function.  Pass <c>null</c> to use the name of the
        /// binder. </param>
        /// <param name="length"> The "typical" number of arguments expected by the function.  Pass
        /// <c>-1</c> to use the length of the binder. </param>
        internal ClrFunction(ObjectInstance prototype, Binder binder, string name, int length)
            : base(prototype)
        {
            this.callBinder = binder;

            // Add function properties.
            this.FastSetProperty("length", length >= 0 ? length : binder.FunctionLength, PropertyAttributes.Configurable);
            this.FastSetProperty("name", name == null ? binder.Name : name, PropertyAttributes.Configurable);
        }



        //     OVERRIDES
        //_________________________________________________________________________________________

        /// <summary>
        /// Calls this function, passing in the given "this" value and zero or more arguments.
        /// </summary>
        /// <param name="thisObject"> The value of the "this" keyword within the function. </param>
        /// <param name="arguments"> An array of argument values. </param>
        /// <returns> The value that was returned from the function. </returns>
        public override object CallLateBound(object thisObject, params object[] arguments)
        {
            // Built-in code can call itself (for example nested arrays converted to strings).
            ScriptEngine.EnsureSufficientStack();
            if (this.Engine.CompatibilityMode == CompatibilityMode.ECMAScript3)
            {
                // Convert null or undefined to the global object.
                if (TypeUtilities.IsUndefined(thisObject) == true || thisObject == Null.Value)
                    thisObject = this.Engine.Global;
                else
                    thisObject = TypeConverter.ToObject(this.Engine, thisObject);
            }
            try
            {
                return this.callBinder.Call(this.Engine, thisBinding != null ? thisBinding : thisObject, arguments);
            }
            catch (JavaScriptException ex) when (ex.SetNativeLocation(this.Name, Engine))
            {
                // Not reached: a filter does not unwind the stack, unlike a catch block that
                // rethrows, which matters when the stack is nearly exhausted.
                throw;
            }
        }

        /// <summary>
        /// Calls the asynchronous variant of this function (<see cref="AsyncCallBinder"/> must
        /// not be <c>null</c>), passing in the given "this" value and zero or more arguments.
        /// </summary>
        /// <param name="thisObject"> The value of the "this" keyword within the function. </param>
        /// <param name="arguments"> An array of argument values. </param>
        /// <returns> The task returned by the method (a <see cref="System.Threading.Tasks.Task"/>
        /// or a boxed <see cref="System.Threading.Tasks.ValueTask"/>), or <see cref="Null.Value"/>
        /// if the method returned <c>null</c>. </returns>
        internal object CallAsyncVariant(object thisObject, object[] arguments)
        {
            ScriptEngine.EnsureSufficientStack();
            if (this.Engine.CompatibilityMode == CompatibilityMode.ECMAScript3)
            {
                // Convert null or undefined to the global object.
                if (TypeUtilities.IsUndefined(thisObject) == true || thisObject == Null.Value)
                    thisObject = this.Engine.Global;
                else
                    thisObject = TypeConverter.ToObject(this.Engine, thisObject);
            }
            try
            {
                return this.AsyncCallBinder.Call(this.Engine, thisBinding != null ? thisBinding : thisObject, arguments);
            }
            catch (JavaScriptException ex) when (ex.SetNativeLocation(this.Name, Engine))
            {
                // Not reached (see CallLateBound).
                throw;
            }
        }

        /// <summary>
        /// Creates an object, using this function as the constructor.
        /// </summary>
        /// <param name="newTarget"> The value of 'new.target'. </param>
        /// <param name="argumentValues"> An array of argument values. </param>
        /// <returns> The object that was created. </returns>
        public override ObjectInstance ConstructLateBound(FunctionInstance newTarget, params object[] argumentValues)
        {
            // Built-in code can call itself (for example nested arrays converted to strings).
            ScriptEngine.EnsureSufficientStack();
            if (this.constructBinder == null)
                throw new JavaScriptException(ErrorType.TypeError, "Objects cannot be constructed from built-in functions");
            return (ObjectInstance)this.constructBinder.Call(this.Engine, this, argumentValues);
        }

        ///// <summary>
        ///// Creates a delegate that does type conversion and calls the method represented by this
        ///// object.
        ///// </summary>
        ///// <param name="argumentTypes"> The types of the arguments that will be passed to the delegate. </param>
        ///// <returns> A delegate that does type conversion and calls the method represented by this
        ///// object. </returns>
        //internal BinderDelegate CreateBinder<T>()
        //{
        //    // Delegate types have an Invoke method containing the relevant parameters.
        //    MethodInfo adapterInvokeMethod = typeof(T).GetMethod("Invoke", BindingFlags.Public | BindingFlags.Instance);
        //    if (adapterInvokeMethod == null)
        //        throw new ArgumentException(nameof(T));

        //    // Get the argument types.
        //    Type[] argumentTypes = adapterInvokeMethod.GetParameters().Select(p => p.ParameterType).ToArray();

        //    // Create the binder.
        //    return this.callBinder.CreateBinder(argumentTypes);
        //}


        //     HELPER CLASSES
        //_________________________________________________________________________________________

        /// <summary>
        /// A binder that merely returns undefined.
        /// </summary>
        private class EmptyBinder : Binder
        {
            /// <summary>
            /// Creates a new EmptyBinder instance.
            /// </summary>
            public EmptyBinder()
            {
            }

            /// <summary>
            /// Gets the name of the target methods.
            /// </summary>
            public override string Name
            {
                get { return "undefined"; }
            }

            /// <summary>
            /// Gets the full name of the target methods, including the type name.
            /// </summary>
            public override string FullName
            {
                get { return "undefined"; }
            }

            /// <summary>
            /// Generates a method that does type conversion and calls the bound method.
            /// </summary>
            /// <param name="generator"> The ILGenerator used to output the body of the method. </param>
            /// <param name="argumentCount"> The number of arguments that will be passed to the delegate. </param>
            /// <returns> A delegate that does type conversion and calls the method represented by this
            /// object. </returns>
            protected override void GenerateStub(Jurassic.Compiler.ILGenerator generator, int argumentCount)
            {
                // Emit undefined.
                EmitHelpers.EmitUndefined(generator);

                // End the IL.
                generator.Complete();
            }
        }
    }
}
