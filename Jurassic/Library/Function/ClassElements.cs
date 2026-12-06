using System.Collections.Generic;
using Jurassic.Compiler;

namespace Jurassic.Library
{
    /// <summary>
    /// A private name, e.g. "#x".  Each evaluation of a class body creates a new private name for
    /// each private name it declares.
    /// </summary>
    internal sealed class PrivateName
    {
        /// <summary>
        /// Creates a new private name.
        /// </summary>
        /// <param name="description"> The private name as written, including the '#'. </param>
        public PrivateName(string description)
        {
            this.Description = description;
        }

        /// <summary>
        /// Gets the private name as written, including the '#'.
        /// </summary>
        public string Description { get; }

        /// <summary>
        /// Returns the private name as written.
        /// </summary>
        /// <returns> The private name, including the '#'. </returns>
        public override string ToString()
        {
            return this.Description;
        }
    }

    /// <summary>
    /// The kind of a private element.
    /// </summary>
    internal enum PrivateElementKind
    {
        Field,
        Method,
        Accessor,
    }

    /// <summary>
    /// A private field, method or accessor of an object (PrivateElement).
    /// </summary>
    internal sealed class PrivateElement
    {
        /// <summary>
        /// The kind of element.
        /// </summary>
        public PrivateElementKind Kind;

        /// <summary>
        /// The value of a field, or the function of a method.
        /// </summary>
        public object Value;

        /// <summary>
        /// The getter of an accessor, or <c>null</c>.
        /// </summary>
        public FunctionInstance Getter;

        /// <summary>
        /// The setter of an accessor, or <c>null</c>.
        /// </summary>
        public FunctionInstance Setter;
    }

    /// <summary>
    /// A field or static block of a class, or a private method or accessor, which is added to
    /// each instance when it is constructed (or to the class itself, if it is static).
    /// </summary>
    internal sealed class ClassElementDefinition
    {
        /// <summary>
        /// The property key of a field (a string or a symbol), or the private name of a private
        /// field, method or accessor.  <c>null</c> for a static block.
        /// </summary>
        public object Key;

        /// <summary>
        /// The initializer of a field (<c>null</c> if it has none), or the body of a static block.
        /// </summary>
        public FunctionInstance Function;

        /// <summary>
        /// The private method or accessor, or <c>null</c> for a field or static block.
        /// </summary>
        public PrivateElement Method;

        /// <summary>
        /// Indicates whether the initializer of a field with a computed key is an anonymous
        /// function definition, which is named after the key.
        /// </summary>
        public bool NameFunctionAfterKey;

        /// <summary>
        /// Defines the field on the given object (DefineField), or runs the static block.
        /// </summary>
        /// <param name="target"> The object being constructed, or the class itself. </param>
        public void Run(ObjectInstance target)
        {
            if (this.Key == null)
            {
                // A static block.
                this.Function.CallLateBound(target);
                return;
            }
            object value = this.Function == null ? Undefined.Value : this.Function.CallLateBound(target);
            if (this.NameFunctionAfterKey)
                value = ReflectionHelpers.SetFunctionNameFromKey(value, this.Key);
            if (this.Key is PrivateName privateName)
                target.AddPrivateElement(privateName, new PrivateElement { Kind = PrivateElementKind.Field, Value = value });
            else
                target.DefineProperty(this.Key, new PropertyDescriptor(value, PropertyAttributes.FullAccess), throwOnError: true);
        }

        /// <summary>
        /// Adds a private method or accessor to a list, combining a getter and a setter with the
        /// same name into one accessor.
        /// </summary>
        /// <param name="list"> The list to add to; created if it is <c>null</c>. </param>
        /// <param name="name"> The private name. </param>
        /// <param name="function"> The method, getter or setter. </param>
        /// <param name="kind"> 0 for a method, 1 for a getter, 2 for a setter. </param>
        public static void AddPrivateMethod(ref List<ClassElementDefinition> list, PrivateName name, FunctionInstance function, int kind)
        {
            if (list == null)
                list = new List<ClassElementDefinition>();
            if (kind != 0)
            {
                foreach (var existing in list)
                {
                    if (existing.Key == name)
                    {
                        if (kind == 1)
                            existing.Method.Getter = function;
                        else
                            existing.Method.Setter = function;
                        return;
                    }
                }
            }
            var element = new PrivateElement { Kind = kind == 0 ? PrivateElementKind.Method : PrivateElementKind.Accessor };
            if (kind == 0)
                element.Value = function;
            else if (kind == 1)
                element.Getter = function;
            else
                element.Setter = function;
            list.Add(new ClassElementDefinition { Key = name, Method = element });
        }
    }
}
