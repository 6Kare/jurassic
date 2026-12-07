using System;
using System.Collections.Generic;

namespace Jurassic.Library
{
    /// <summary>
    /// Represents a function that is implemented with a .NET static method.
    /// Faster, but less flexible version of ClrFunction.  Now used by all the built-in constructors and functions.
    /// </summary>
    public class ClrStubFunction : FunctionInstance
    {
        private Func<ScriptEngine, object, object[], object> callBinder;
        private Func<ScriptEngine, FunctionInstance, FunctionInstance, object[], ObjectInstance> constructBinder;


        //     INITIALIZATION
        //_________________________________________________________________________________________

        /// <summary>
        /// Creates a function which calls a .NET method, with no name or length.
        /// </summary>
        /// <param name="prototype"> The next object in the prototype chain. </param>
        /// <param name="call"> The delegate to call when calling the JS method. </param>
        internal ClrStubFunction(ObjectInstance prototype, Func<ScriptEngine, object, object[], object> call)
            : base(prototype)
        {
            // Let's not even bother with setting the name and length!
            // Use sparingly.
            this.callBinder = call;
        }

        /// <summary>
        /// Creates a new instance of a function which calls a .NET method. The prototype of the
        /// new function is set to the default function prototype.
        /// </summary>
        /// <param name="engine"> The script engine. </param>
        /// <param name="name"> The name of the function. </param>
        /// <param name="length"> The "typical" number of arguments expected by the function. </param>
        /// <param name="call"> The delegate to call when calling the JS method. </param>
        public ClrStubFunction(ScriptEngine engine, string name, int length, Func<ScriptEngine, object, object[], object> call)
            : this(engine.FunctionInstancePrototype, name, length, call)
        {
        }

        /// <summary>
        /// Creates a new instance of a function which calls a .NET method.
        /// </summary>
        /// <param name="prototype"> The next object in the prototype chain. </param>
        /// <param name="name"> The name of the function. </param>
        /// <param name="length"> The "typical" number of arguments expected by the function. </param>
        /// <param name="call"> The delegate to call when calling the JS method. </param>
        public ClrStubFunction(ObjectInstance prototype, string name, int length, Func<ScriptEngine, object, object[], object> call)
            : base(prototype)
        {
            this.callBinder = call;

            // Set name and length properties.
            var properties = new List<PropertyNameAndValue>(2);
            properties.Add(new PropertyNameAndValue("length", length, PropertyAttributes.Configurable));
            properties.Add(new PropertyNameAndValue("name", name, PropertyAttributes.Configurable));
            InitializeProperties(properties);
        }

        /// <summary>
        /// Creates a new constructor function.
        /// </summary>
        /// <param name="prototype"> The next object in the prototype chain. </param>
        /// <param name="construct"> The delegate to call when calling the JS method as a constructor. </param>
        /// <param name="call"> The delegate to call when function is called. </param>
        public ClrStubFunction(ObjectInstance prototype,
            Func<ScriptEngine, FunctionInstance, FunctionInstance, object[], ObjectInstance> construct,
            Func<ScriptEngine, object, object[], object> call)
            : base(prototype)
        {
            this.callBinder = call;
            this.constructBinder = construct;
        }

        /// <summary>
        /// Adds properties needed by the function to the list of properties.
        /// </summary>
        /// <param name="properties"> The list of properties to add to. </param>
        /// <param name="name"> The name of the function. </param>
        /// <param name="length"> The "typical" number of arguments expected by the function. </param>
        /// <param name="instancePrototype"> The value of the "prototype" property. </param>
        protected void InitializeConstructorProperties(List<PropertyNameAndValue> properties, string name, int length, ObjectInstance instancePrototype)
        {
            if (name == null)
                throw new ArgumentNullException("name");
            properties.Add(new PropertyNameAndValue("length", length, PropertyAttributes.Configurable));
            properties.Add(new PropertyNameAndValue("name", name, PropertyAttributes.Configurable));
            if (instancePrototype != null)
                properties.Add(new PropertyNameAndValue("prototype", instancePrototype, PropertyAttributes.Sealed));
        }

        /// <summary>
        /// Creates a new constructor function.
        /// </summary>
        /// <param name="prototype"> The next object in the prototype chain. </param>
        /// <param name="name"> The name of the function. </param>
        /// <param name="length"> The "typical" number of arguments expected by the function. </param>
        /// <param name="instancePrototype"> The value of the "prototype" property. </param>
        /// <param name="construct"> The delegate to call when calling the JS method as a constructor. </param>
        /// <param name="call"> The delegate to call when function is called. </param>
        protected ClrStubFunction(ObjectInstance prototype,
            string name, int length, ObjectInstance instancePrototype,
            Func<ScriptEngine, FunctionInstance, FunctionInstance, object[], ObjectInstance> construct,
            Func<ScriptEngine, object, object[], object> call)
            : base(prototype)
        {
            this.callBinder = call;
            this.constructBinder = construct;

            var properties = new List<PropertyNameAndValue>(3);
            InitializeConstructorProperties(properties, name, length, instancePrototype);
            InitializeProperties(properties);
        }



        //     OVERRIDES
        //_________________________________________________________________________________________

        /// <summary>
        /// Calls this function, passing in the given "this" value and zero or more arguments.
        /// </summary>
        /// <param name="thisObject"> The value of the "this" keyword within the function. </param>
        /// <param name="argumentValues"> An array of argument values. </param>
        /// <returns> The value that was returned from the function. </returns>
        public override object CallLateBound(object thisObject, params object[] argumentValues)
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
                // Built-in methods return null for undefined; normalize it so that the result
                // can be stored in a let or const binding (where null marks the TDZ).
                return this.callBinder(this.Engine, constructBinder != null ? this : thisObject, argumentValues) ?? Undefined.Value;
            }
            catch (JavaScriptException ex) when (ex.SetNativeLocation(this.Name, Engine))
            {
                // Not reached: a filter does not unwind the stack, unlike a catch block that
                // rethrows, which matters when the stack is nearly exhausted.
                throw;
            }
        }

        /// <summary>
        /// Indicates whether the 'new' operator can be used on this function.
        /// Will be <c>false</c> for built-in functions like Math.max.
        /// </summary>
        public override bool IsConstructor
        {
            get { return this.constructBinder != null; }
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
                throw new JavaScriptException(ErrorType.TypeError, "Objects cannot be constructed from built-in functions.");
            var result = this.constructBinder(this.Engine, this, newTarget, argumentValues);

            // An object created for a subclass (super() in a derived class, or Reflect.construct)
            // takes its prototype from new.target (OrdinaryCreateFromConstructor), or from this
            // constructor if new.target.prototype is not an object.
            if (newTarget != null && newTarget != this && !ConstructorUsesNewTarget)
                result.SetPrototype(newTarget["prototype"] as ObjectInstance ?? this.InstancePrototype, throwOnError: false);
            return result;
        }

        /// <summary>
        /// Creates the get [Symbol.species] accessor of a constructor, which returns the this
        /// value, whatever it is.
        /// </summary>
        /// <param name="engine"> The script environment. </param>
        internal static PropertyNameAndValue CreateSpeciesProperty(ScriptEngine engine)
        {
            return new PropertyNameAndValue(Symbol.Species, new PropertyDescriptor(
                new ClrStubFunction(engine, "get [Symbol.species]", 0, (e, thisObj, args) => thisObj),
                null, PropertyAttributes.Configurable));
        }

        /// <summary>
        /// Indicates whether the constructor takes the prototype of the new object from
        /// new.target itself. If not, <see cref="ConstructLateBound"/> sets the prototype of the
        /// object the constructor returned.
        /// </summary>
        internal virtual bool ConstructorUsesNewTarget
        {
            get { return false; }
        }
    }
}
