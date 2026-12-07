using Jurassic.Compiler;
using System;
using System.Collections.Generic;

namespace Jurassic.Library
{
    /// <summary>
    /// Represents a JS class, which is really just a special type of function. Classes cannot be
    /// called directly, but they can be instantiated using the 'new' operator.
    /// </summary>
    public class ClassFunction : FunctionInstance
    {
        private UserDefinedFunction constructor;

        // Indicates whether the class has an extends clause (its [[ConstructorKind]] is derived).
        private readonly bool isDerived;

        // The private methods and accessors, and the fields, that are added to each instance.
        private List<ClassElementDefinition> instancePrivateMethods;
        private List<ClassElementDefinition> instanceFields;

        // The static private methods and accessors, and the static fields and blocks.
        private List<ClassElementDefinition> staticPrivateMethods;
        private List<ClassElementDefinition> staticElements;

        //     INITIALIZATION
        //_________________________________________________________________________________________

        /// <summary>
        /// Creates a new instance of a user-defined class.
        /// </summary>
        /// <param name="prototype"> The next object in the prototype chain. </param>
        /// <param name="name"> The name of the class. Can be <c>null</c> if none were supplied. </param>
        /// <param name="instancePrototype"> The value of the 'prototype' property. </param>
        /// <param name="constructor"> A function that represents the constructor, if the class has
        /// one, or <c>null</c> otherwise. </param>
        /// <remarks>
        /// A class that doesn't extend looks like this:
        /// new ClassFunction(engine.Function.InstancePrototype, name, engine.Object.Construct(), constructor)
        /// 
        /// A class that extends A looks like this:
        /// new ClassFunction(A, name, ObjectInstance.CreateRawObject(A.InstancePrototype), constructor)
        /// 
        /// A class that extends null looks like this:
        /// new ClassFunction(engine.Function.InstancePrototype, name, ObjectInstance.CreateRawObject(null), constructor)
        /// </remarks>
        public ClassFunction(ObjectInstance prototype, string name, ObjectInstance instancePrototype, UserDefinedFunction constructor)
            : this(prototype, name, instancePrototype, constructor, isDerived: prototype != prototype.Engine.Function.InstancePrototype)
        {
        }

        /// <summary>
        /// Creates a new instance of a user-defined class.
        /// </summary>
        /// <param name="prototype"> The next object in the prototype chain. </param>
        /// <param name="name"> The name of the class. Can be <c>null</c> if none were supplied. </param>
        /// <param name="instancePrototype"> The value of the 'prototype' property. </param>
        /// <param name="constructor"> A function that represents the constructor, if the class has
        /// one, or <c>null</c> otherwise. </param>
        /// <param name="isDerived"> <c>true</c> if the class has an extends clause (including
        /// <c>extends null</c>). </param>
        internal ClassFunction(ObjectInstance prototype, string name, ObjectInstance instancePrototype, UserDefinedFunction constructor, bool isDerived)
            : base(prototype)
        {
            if (instancePrototype == null)
                throw new ArgumentNullException(nameof(instancePrototype));
            this.constructor = constructor;
            this.isDerived = isDerived;

            // Initialize the instance prototype.
            instancePrototype.InitializeProperties(new List<PropertyNameAndValue>
            {
                new PropertyNameAndValue("constructor", this, PropertyAttributes.NonEnumerable)
            });

            // Now add properties to this object.
            int length = constructor == null ? 0 : constructor.Length;
            InitializeProperties(new List<PropertyNameAndValue>()
            {
                new PropertyNameAndValue("length", length, PropertyAttributes.Configurable),
                new PropertyNameAndValue("name", name ?? string.Empty, PropertyAttributes.Configurable),
                new PropertyNameAndValue("prototype", instancePrototype, PropertyAttributes.Sealed),
            });
        }


        
        //     OVERRIDES
        //_________________________________________________________________________________________

        /// <summary>
        /// Calls this function, passing in the given "this" value and zero or more arguments.
        /// </summary>
        /// <param name="thisObject"> The value of the "this" keyword within the function. </param>
        /// <param name="argumentValues"> An array of argument values to pass to the function. </param>
        /// <returns> The value that was returned from the function. </returns>
        public override object CallLateBound(object thisObject, params object[] argumentValues)
        {
            throw new JavaScriptException(ErrorType.TypeError, $"Class constructor {Name} cannot be invoked without 'new'");
        }

        /// <summary>
        /// Creates an object, using this function as the constructor.
        /// </summary>
        /// <param name="newTarget"> The value of 'new.target'. </param>
        /// <param name="argumentValues"> An array of argument values. </param>
        /// <returns> The object that was created. </returns>
        public override ObjectInstance ConstructLateBound(FunctionInstance newTarget, params object[] argumentValues)
        {
            if (this.constructor != null)
            {
                // This class has a constructor.
                ExecutionContext context;

                if (this.isDerived)
                {
                    // This class extends another. In that case 'this' is unavailable.
                    context = ExecutionContext.CreateDerivedContext(
                        engine: this.Engine,
                        parentScope: this.constructor.ParentScope,
                        executingFunction: this.constructor,
                        newTarget: newTarget,
                        functionContainer: this);
                }
                else
                {
                    // This class doesn't extend from another class. Create a new object and set
                    // 'this' equal to the newly created object.
                    var thisValue = ObjectInstance.CreateRawObject(newTarget.InstancePrototype);
                    InitializeInstanceElements(thisValue);
                    context = ExecutionContext.CreateConstructContext(
                        engine: this.Engine,
                        parentScope: this.constructor.ParentScope,
                        thisValue: thisValue,
                        executingFunction: this.constructor,
                        newTarget: newTarget,
                        functionContainer: this);
                }

                // In the constructor, "super.x" refers to the prototype of the prototype object.
                context.HomeObject = this.InstancePrototype;

                // Call the function.
                var result = this.constructor.Body(context, argumentValues);

                // If the constructor returned an object, use that, otherwise use the 'this' value.
                // A derived constructor can only return an object or undefined.
                if (result is ObjectInstance resultObject)
                    return resultObject;
                if (this.isDerived && result != null && result != Undefined.Value)
                    throw new JavaScriptException(ErrorType.TypeError, "Derived constructors may only return object or undefined.");

                // Make sure super() was called in derived classes.
                if (context.ThisBindingStatus == ExecutionContext.BindingStatus.Uninitialized)
                    throw new JavaScriptException(ErrorType.ReferenceError, "Must call super constructor in derived class before returning.");
                return (ObjectInstance)context.ThisValue;   // Must be ObjectInstance since it is only set in ExecutionContext.CallSuperClass().
            }
            else if (this.isDerived)
            {
                // Call the base class constructor.
                if (Prototype is FunctionInstance super && super.IsConstructor)
                {
                    var result = super.ConstructLateBound(newTarget, argumentValues);
                    InitializeInstanceElements(result);
                    return result;
                }
                else
                    throw new JavaScriptException(ErrorType.TypeError, $"Super constructor {Prototype} of {Name} is not a constructor.");
            }
            else
            {
                // There's no constructor and no base class.
                var result = ObjectInstance.CreateRawObject(newTarget.InstancePrototype);
                InitializeInstanceElements(result);
                return result;
            }
        }

        /// <summary>
        /// Adds a private method, getter or setter to the class.
        /// </summary>
        /// <param name="name"> The private name. </param>
        /// <param name="function"> The method, getter or setter. </param>
        /// <param name="kind"> 0 for a method, 1 for a getter, 2 for a setter. </param>
        /// <param name="isStatic"> <c>true</c> if the method is added to the class itself rather
        /// than to each instance. </param>
        internal void AddPrivateMethod(PrivateName name, FunctionInstance function, int kind, bool isStatic)
        {
            if (isStatic)
                ClassElementDefinition.AddPrivateMethod(ref this.staticPrivateMethods, name, function, kind);
            else
                ClassElementDefinition.AddPrivateMethod(ref this.instancePrivateMethods, name, function, kind);
        }

        /// <summary>
        /// Adds a field to the class.
        /// </summary>
        /// <param name="key"> The property key, or the private name. </param>
        /// <param name="initializer"> The initializer, or <c>null</c> if the field has none. </param>
        /// <param name="isStatic"> <c>true</c> if the field is defined on the class itself rather
        /// than on each instance. </param>
        /// <param name="nameFunctionAfterKey"> <c>true</c> if the initializer is an anonymous
        /// function definition which is named after the computed key. </param>
        internal void AddField(object key, FunctionInstance initializer, bool isStatic, bool nameFunctionAfterKey)
        {
            if (initializer is UserDefinedFunction userDefinedInitializer)
                userDefinedInitializer.IsClassElementInitializer = true;
            var field = new ClassElementDefinition { Key = key, Function = initializer, NameFunctionAfterKey = nameFunctionAfterKey };
            if (isStatic)
                (this.staticElements ??= new List<ClassElementDefinition>()).Add(field);
            else
                (this.instanceFields ??= new List<ClassElementDefinition>()).Add(field);
        }

        /// <summary>
        /// Adds a static block to the class.
        /// </summary>
        /// <param name="body"> The body of the static block. </param>
        internal void AddStaticBlock(FunctionInstance body)
        {
            if (body is UserDefinedFunction userDefinedBody)
                userDefinedBody.IsClassElementInitializer = true;
            (this.staticElements ??= new List<ClassElementDefinition>()).Add(new ClassElementDefinition { Function = body });
        }

        /// <summary>
        /// Adds the static private methods to the class, then defines the static fields and runs
        /// the static blocks, in order.  Called once, at the end of the class definition.
        /// </summary>
        internal void InitializeStaticElements()
        {
            if (this.staticPrivateMethods != null)
            {
                foreach (var method in this.staticPrivateMethods)
                    AddPrivateElement((PrivateName)method.Key, method.Method);
                this.staticPrivateMethods = null;
            }
            if (this.staticElements != null)
            {
                var elements = this.staticElements;
                this.staticElements = null;
                foreach (var element in elements)
                    element.Run(this);
            }
        }

        /// <summary>
        /// Adds the private methods to a new instance of the class, then defines its fields, in
        /// order (InitializeInstanceElements).
        /// </summary>
        /// <param name="instance"> The object being constructed. </param>
        internal void InitializeInstanceElements(ObjectInstance instance)
        {
            if (this.instancePrivateMethods != null)
            {
                foreach (var method in this.instancePrivateMethods)
                    instance.AddPrivateElement((PrivateName)method.Key, method.Method);
            }
            if (this.instanceFields != null)
            {
                foreach (var field in this.instanceFields)
                    field.Run(instance);
            }
        }

        /// <summary>
        /// Returns a string representing this object.
        /// </summary>
        /// <returns> A string representing this object. </returns>
        public override string ToString()
        {
            return this.SourceText ?? string.Format("function {0}() {{ [native code] }}", this.Name);
        }

        /// <summary>
        /// Gets or sets the source text of the class, or <c>null</c> if it is not known.
        /// </summary>
        internal string SourceText { get; set; }
    }
}
