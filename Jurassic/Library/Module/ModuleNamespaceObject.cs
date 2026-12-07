using System;
using System.Collections.Generic;
using Jurassic.Compiler;

namespace Jurassic.Library
{
    /// <summary>
    /// The namespace object of a module ("import * as ns"): its properties are the exports of
    /// the module, which reflect the current values of the exported bindings.  The object has
    /// no prototype, cannot be extended and its properties cannot be changed.
    /// </summary>
    public sealed class ModuleNamespaceObject : ObjectInstance
    {
        private readonly ModuleRecord module;

        // The exported names, sorted in code unit order.
        private readonly string[] exports;
        private readonly HashSet<string> exportSet;

        /// <summary>
        /// Creates a namespace object (ModuleNamespaceCreate).
        /// </summary>
        /// <param name="engine"> The script engine. </param>
        /// <param name="module"> The module. </param>
        /// <param name="exports"> The names the module exports (without ambiguous names). </param>
        internal ModuleNamespaceObject(ScriptEngine engine, ModuleRecord module, List<string> exports)
            : base(engine, null)
        {
            UseExoticSchema();
            this.module = module;
            this.exports = exports.ToArray();
            Array.Sort(this.exports, string.CompareOrdinal);
            this.exportSet = new HashSet<string>(exports);
            InitializeProperties(new List<PropertyNameAndValue>(1)
            {
                new PropertyNameAndValue(Symbol.ToStringTag, "Module", PropertyAttributes.Sealed),
            });
            base.PreventExtensions(throwOnError: false);
        }

        /// <summary>
        /// Gets the names of the exports of the module, in code unit order.
        /// </summary>
        public IReadOnlyList<string> ExportNames
        {
            get { return this.exports; }
        }

        /// <summary>
        /// Gets the current value of an export.
        /// </summary>
        /// <param name="exportName"> The exported name. </param>
        /// <returns> The value of the export (normalized like the result of
        /// <see cref="ScriptEngine.Evaluate(string)"/>). </returns>
        /// <exception cref="JavaScriptException"> The export does not exist, or its binding is
        /// not initialized yet. </exception>
        public object GetExport(string exportName)
        {
            if (exportName == null)
                throw new ArgumentNullException(nameof(exportName));
            if (!this.exportSet.Contains(exportName))
                throw new JavaScriptException(ErrorType.ReferenceError, $"The module does not export '{exportName}'.");
            return TypeUtilities.NormalizeValue(this.module.GetExportValue(exportName));
        }

        /// <summary>
        /// Gets the next object in the prototype chain: always <c>null</c>.
        /// </summary>
        public override ObjectInstance Prototype
        {
            get { return null; }
        }

        internal override bool SetPrototype(ObjectInstance prototype, bool throwOnError)
        {
            // SetImmutablePrototype.
            if (prototype == null)
                return true;
            if (throwOnError)
                throw new JavaScriptException(ErrorType.TypeError, "The prototype of a module namespace object cannot be changed.");
            return false;
        }

        internal override bool IsExtensible
        {
            get { return false; }
        }

        internal override bool PreventExtensions(bool throwOnError)
        {
            return true;
        }

        public override PropertyDescriptor GetOwnPropertyDescriptor(uint index)
        {
            return GetOwnPropertyDescriptor(index.ToString());
        }

        public override PropertyDescriptor GetOwnPropertyDescriptor(object key)
        {
            if (key is Symbol)
                return base.GetOwnPropertyDescriptor(key);
            var name = (string)key;
            if (!this.exportSet.Contains(name))
                return PropertyDescriptor.Missing;
            return new PropertyDescriptor(this.module.GetExportValue(name), PropertyAttributes.Writable | PropertyAttributes.Enumerable);
        }

        public override bool DefineProperty(object key, PropertyDescriptor descriptor, bool throwOnError)
        {
            if (key is Symbol)
                return base.DefineProperty(key, descriptor, throwOnError);
            var current = GetOwnPropertyDescriptor(key);
            bool result = current.Exists &&
                !(descriptor.HasConfigurable && descriptor.IsConfigurable) &&
                !(descriptor.HasEnumerable && !descriptor.IsEnumerable) &&
                !descriptor.IsAccessor &&
                !(descriptor.HasWritable && !descriptor.IsWritable) &&
                (!descriptor.HasValue || TypeComparer.SameValue(descriptor.Value, current.Value));
            if (!result && throwOnError)
                throw new JavaScriptException(ErrorType.TypeError, $"Cannot redefine property '{TypeConverter.ToString(key)}' of a module namespace object.");
            return result;
        }

        public override bool HasProperty(object key)
        {
            if (key is Symbol)
                return base.GetOwnPropertyDescriptor(key).Exists;
            return this.exportSet.Contains(TypeConverter.ToString(key));
        }

        protected override object GetPropertyValue(uint index, object thisValue)
        {
            return GetPropertyValue(index.ToString(), thisValue);
        }

        public override object GetPropertyValue(PropertyReference propertyReference)
        {
            return GetPropertyValue(propertyReference.Name, this);
        }

        internal override object GetNamedPropertyValue(object key, object thisValue)
        {
            return GetPropertyValue(key, thisValue);
        }

        public override object GetPropertyValue(object key, object thisValue)
        {
            if (key is Symbol)
            {
                // The only symbol property is @@toStringTag (a data property).
                var descriptor = base.GetOwnPropertyDescriptor(key);
                return descriptor.Exists ? descriptor.Value : Undefined.Value;
            }
            var name = TypeConverter.ToString(key);
            if (!this.exportSet.Contains(name))
                return Undefined.Value;
            return this.module.GetExportValue(name);
        }

        public override bool SetPropertyValue(uint index, object value, object thisValue, bool throwOnError)
        {
            return SetPropertyValue(index.ToString(), value, thisValue, throwOnError);
        }

        public override bool SetPropertyValue(PropertyReference propertyReference, object value, object thisValue, bool throwOnError)
        {
            return SetPropertyValue(propertyReference.Name, value, thisValue, throwOnError);
        }

        public override bool SetPropertyValue(object key, object value, object thisValue, bool throwOnError)
        {
            if (throwOnError)
                throw new JavaScriptException(ErrorType.TypeError, $"Cannot assign to property '{TypeConverter.ToString(key)}' of a module namespace object.");
            return false;
        }

        public override bool Delete(uint index, bool throwOnError)
        {
            return Delete(index.ToString(), throwOnError);
        }

        public override bool Delete(object key, bool throwOnError)
        {
            if (key is Symbol)
                return base.Delete(key, throwOnError);
            if (!this.exportSet.Contains(TypeConverter.ToString(key)))
                return true;
            if (throwOnError)
                throw new JavaScriptException(ErrorType.TypeError, $"Cannot delete property '{TypeConverter.ToString(key)}' of a module namespace object.");
            return false;
        }

        public override IEnumerable<object> OwnKeys
        {
            get
            {
                var result = new List<object>(this.exports.Length + 1);
                result.AddRange(this.exports);
                foreach (var key in base.OwnKeys)
                    if (key is Symbol)
                        result.Add(key);
                return result;
            }
        }
    }
}
