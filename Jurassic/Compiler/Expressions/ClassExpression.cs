using Jurassic.Library;
using System;
using System.Collections.Generic;

namespace Jurassic.Compiler
{
    /// <summary>
    /// The kind of a class element.
    /// </summary>
    internal enum ClassElementKind
    {
        /// <summary>
        /// A method, getter or setter, e.g. "m() {}" or "get #x() {}".
        /// </summary>
        Method,

        /// <summary>
        /// A field, e.g. "x = 1" or "static #y;".
        /// </summary>
        Field,

        /// <summary>
        /// A static block, e.g. "static { init(); }".
        /// </summary>
        StaticBlock,
    }

    /// <summary>
    /// Represents an element of a class body, other than the constructor.
    /// </summary>
    internal sealed class ClassElement
    {
        /// <summary>
        /// Creates a new class element.
        /// </summary>
        /// <param name="kind"> The kind of element. </param>
        /// <param name="name"> The name (unused for a static block). </param>
        /// <param name="function"> The method, the initializer of a field (<c>null</c> if it has
        /// none), or the body of a static block. </param>
        public ClassElement(ClassElementKind kind, PropertyName name, FunctionExpression function)
        {
            this.Kind = kind;
            this.Name = name;
            this.Function = function;
        }

        /// <summary>
        /// Gets the kind of element.
        /// </summary>
        public ClassElementKind Kind { get; }

        /// <summary>
        /// Gets the name of the method or field.
        /// </summary>
        public PropertyName Name { get; }

        /// <summary>
        /// Gets the method, the initializer of a field (<c>null</c> if it has none), or the body
        /// of a static block.
        /// </summary>
        public FunctionExpression Function { get; }

        /// <summary>
        /// Gets or sets a value that indicates whether the initializer of a field with a computed
        /// key is an anonymous function definition, which is named after the key.
        /// </summary>
        public bool NameFunctionAfterKey { get; set; }

        /// <summary>
        /// Gets a value that indicates whether the element is evaluated at the end of the class
        /// definition: a static field, static block, or static private method.
        /// </summary>
        internal bool IsStaticInitialization
        {
            get { return this.Kind == ClassElementKind.StaticBlock || (this.Name.IsStatic && (this.Kind == ClassElementKind.Field || this.Name.IsPrivate)); }
        }
    }

    /// <summary>
    /// Represents a class expression.
    /// </summary>
    internal sealed class ClassExpression : Expression
    {
        /// <summary>
        /// Creates a new class expression.
        /// </summary>
        /// <param name="scope"> The scope that contains the class. </param>
        /// <param name="name"> The class name. </param>
        /// <param name="extends"> The base class, or <c>null</c> if this class doesn't inherit
        /// from another class. </param>
        /// <param name="constructor"> The constructor, or <c>null</c> if the class doesn't have one. </param>
        /// <param name="members"> A list of class elements. </param>
        /// <param name="privateNames"> The private names the class body declares. </param>
        public ClassExpression(Scope scope, string name, Expression extends, FunctionExpression constructor, List<ClassElement> members, IReadOnlyList<string> privateNames)
        {
            this.Scope = scope ?? throw new ArgumentNullException(nameof(scope));
            this.Name = name;
            this.Extends = extends;
            this.Constructor = constructor;
            this.Members = members ?? throw new ArgumentNullException(nameof(members));
            this.PrivateNames = privateNames ?? throw new ArgumentNullException(nameof(privateNames));
        }

        /// <summary>
        /// The scope of the class body, which holds the class name and the private names.
        /// </summary>
        public Scope Scope { get; private set; }

        /// <summary>
        /// The source text of the class (returned by Function.prototype.toString), or
        /// <c>null</c> if it is not known.
        /// </summary>
        public string SourceText { get; set; }

        /// <summary>
        /// The class name, or <c>null</c> if none were specified.
        /// </summary>
        public string Name { get; private set; }

        /// <summary>
        /// Gets or sets the name of an anonymous class, taken from the variable, parameter or
        /// property it is assigned to.  Can be <c>null</c>.
        /// </summary>
        public string InferredName { get; set; }

        /// <summary>
        /// The base class, or <c>null</c> if this class doesn't inherit from another class.
        /// </summary>
        public Expression Extends { get; private set; }

        /// <summary>
        /// The constructor, or <c>null</c> if the class doesn't have one.
        /// </summary>
        public FunctionExpression Constructor { get; private set; }

        /// <summary>
        /// Gets the list of class elements, exluding the constructor.
        /// </summary>
        public IReadOnlyList<ClassElement> Members { get; private set; }

        /// <summary>
        /// Gets the private names the class body declares, including the '#'.
        /// </summary>
        public IReadOnlyList<string> PrivateNames { get; private set; }

        /// <summary>
        /// Gets the type that results from evaluating this expression.
        /// </summary>
        public override PrimitiveType ResultType
        {
            get { return PrimitiveType.Object; }
        }

        /// <summary>
        /// Generates CIL for the expression.
        /// </summary>
        /// <param name="generator"> The generator to output the CIL to. </param>
        /// <param name="optimizationInfo"> Information about any optimizations that should be performed. </param>
        public override void GenerateCode(ILGenerator generator, OptimizationInfo optimizationInfo)
        {
            // Create the scope that holds the class name and the private names.
            Scope.GenerateScopeCreation(generator, optimizationInfo);

            // Each evaluation of the class body creates new private names.
            foreach (var privateName in this.PrivateNames)
            {
                generator.LoadString(privateName);
                generator.CallStatic(ReflectionHelpers.ReflectionHelpers_CreatePrivateName);
                new NameExpression(Scope, privateName) { IsInitialization = true }.GenerateSet(generator, optimizationInfo, PrimitiveType.Any);
            }

            // engine
            EmitHelpers.LoadScriptEngine(generator);

            // name
            generator.LoadStringOrNull(this.Name ?? this.InferredName);

            // extends
            if (Extends == null)
                generator.LoadNull();
            else
            {
                Extends.GenerateCode(generator, optimizationInfo);
                EmitConversion.ToAny(generator, Extends.ResultType);
            }

            // constructor
            if (Constructor == null)
                generator.LoadNull();
            else
                Constructor.GenerateCode(generator, optimizationInfo);

            // sourceText
            generator.LoadStringOrNull(SourceText);

            // ConstructClass(ScriptEngine engine, string name, object extends, FunctionInstance constructor, string sourceText)
            generator.CallStatic(ReflectionHelpers.ReflectionHelpers_ConstructClass);

            // Create a variable to hold the container instance value.
            var containerVariable = generator.CreateTemporaryVariable(typeof(ObjectInstance));
            ILLocalVariable computedKey = null;
            bool hasStaticInitialization = false;

            foreach (var member in this.Members)
            {
                hasStaticInitialization |= member.IsStaticInitialization;

                // Fields, static blocks and private methods are registered with the class, which
                // is kept on the stack.
                if (member.Kind != ClassElementKind.Method || member.Name.IsPrivate)
                    generator.Duplicate();

                // class.InstancePrototype
                generator.Duplicate();
                if (!member.Name.IsStatic && member.Kind != ClassElementKind.StaticBlock)
                    generator.Call(ReflectionHelpers.FunctionInstance_InstancePrototype);

                // Store this in a variable so that FunctionExpression.GenerateCode can retrieve it.
                if (member.Kind == ClassElementKind.Method && !member.Name.IsPrivate)
                    generator.Duplicate();
                generator.StoreVariable(containerVariable);

                if (member.Kind == ClassElementKind.StaticBlock)
                {
                    // AddClassStaticBlock(FunctionInstance classFunction, UserDefinedFunction body)
                    GenerateFunction(generator, optimizationInfo, member.Function, containerVariable, null);
                    generator.CallStatic(ReflectionHelpers.ReflectionHelpers_AddClassStaticBlock);
                    continue;
                }

                // The key can be a property name, a private name or an expression that evaluates
                // to a name.  A computed key is evaluated once, and used to name the method.
                ILLocalVariable keyVariable = null;
                if (member.Name.IsPrivate)
                    new PrivateNameExpression(Scope, member.Name.StaticName).GenerateCode(generator, optimizationInfo);
                else if (member.Name.HasStaticName)
                    generator.LoadString(member.Name.StaticName);
                else
                {
                    member.Name.ComputedName.GenerateCode(generator, optimizationInfo);
                    EmitConversion.ToPropertyKey(generator, member.Name.ComputedName.ResultType);
                    if (member.Kind == ClassElementKind.Method)
                    {
                        if (computedKey == null)
                            computedKey = generator.CreateTemporaryVariable(typeof(object));
                        keyVariable = computedKey;
                        generator.Duplicate();
                        generator.StoreVariable(keyVariable);
                    }
                }

                // Emit the function value.
                GenerateFunction(generator, optimizationInfo, member.Function, containerVariable, keyVariable);

                if (member.Kind == ClassElementKind.Field)
                {
                    // AddClassField(FunctionInstance classFunction, object key,
                    //   UserDefinedFunction initializer, bool isStatic, bool nameFunctionAfterKey)
                    generator.LoadBoolean(member.Name.IsStatic);
                    generator.LoadBoolean(member.NameFunctionAfterKey);
                    generator.CallStatic(ReflectionHelpers.ReflectionHelpers_AddClassField);
                }
                else if (member.Name.IsPrivate)
                {
                    // AddClassPrivateMethod(FunctionInstance classFunction, object name,
                    //   UserDefinedFunction function, int kind, bool isStatic)
                    generator.LoadInt32(member.Name.IsGetter ? 1 : member.Name.IsSetter ? 2 : 0);
                    generator.LoadBoolean(member.Name.IsStatic);
                    generator.CallStatic(ReflectionHelpers.ReflectionHelpers_AddClassPrivateMethod);
                }
                else if (member.Name.IsGetter)
                {
                    // Add a getter to the object.
                    generator.Call(ReflectionHelpers.ReflectionHelpers_SetClassGetter);
                }
                else if (member.Name.IsSetter)
                {
                    // Add a setter to the object.
                    generator.Call(ReflectionHelpers.ReflectionHelpers_SetClassSetter);
                }
                else
                {
                    // Add a new property to the object.
                    generator.Call(ReflectionHelpers.ReflectionHelpers_SetClassValue);
                }
            }

            // Release the variables that we created above.
            generator.ReleaseTemporaryVariable(containerVariable);
            if (computedKey != null)
                generator.ReleaseTemporaryVariable(computedKey);

            // Store the class name in the scope.
            if (Name != null)
            {
                generator.Duplicate();
                new NameExpression(Scope, Name) { IsInitialization = true }.GenerateSet(generator, optimizationInfo, PrimitiveType.Object);
            }

            // Define the static fields and run the static blocks, now that the class name is
            // initialized.
            if (hasStaticInitialization)
            {
                generator.Duplicate();
                generator.CallStatic(ReflectionHelpers.ReflectionHelpers_InitializeStaticElements);
            }
        }

        /// <summary>
        /// Generates a method, field initializer or static block function, or <c>null</c> if
        /// there is none.
        /// </summary>
        /// <param name="generator"> The generator to output the CIL to. </param>
        /// <param name="optimizationInfo"> Information about any optimizations that should be performed. </param>
        /// <param name="function"> The function, or <c>null</c>. </param>
        /// <param name="containerVariable"> The variable that holds the home object. </param>
        /// <param name="keyVariable"> The variable that holds the computed key, or <c>null</c>. </param>
        private static void GenerateFunction(ILGenerator generator, OptimizationInfo optimizationInfo, FunctionExpression function,
            ILLocalVariable containerVariable, ILLocalVariable keyVariable)
        {
            if (function == null)
            {
                generator.LoadNull();
                return;
            }
            function.ContainerVariable = containerVariable;
            function.ComputedNameVariable = keyVariable;
            function.GenerateCode(generator, optimizationInfo);
            function.ContainerVariable = null;
            function.ComputedNameVariable = null;
        }

        /// <summary>
        /// Converts the expression to a string.
        /// </summary>
        /// <returns> A string representing this expression. </returns>
        public override string ToString()
        {
            var result = new System.Text.StringBuilder("class ");
            if (!string.IsNullOrEmpty(Name))
            {
                result.Append(Name);
                result.Append(' ');
            }
            if (Extends != null)
            {
                result.Append("extends ");
                result.Append(Extends);
                result.Append(' ');
            }
            result.Append('{');
            result.AppendLine();
            foreach (var member in this.Members)
            {
                result.Append("    ");
                result.Append(member.Function);
            }
            result.Append("}");
            return result.ToString();
        }
    }
}