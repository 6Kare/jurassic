using System;
using System.Collections.Generic;

namespace Jurassic.Library
{
    /// <summary>
    /// Represents an object created by JSON.rawJSON(): a frozen object with no prototype whose
    /// "rawJSON" property is serialized as is by JSON.stringify() (it has an [[IsRawJSON]]
    /// internal slot).
    /// </summary>
    internal sealed class RawJSONObject : ObjectInstance
    {
        /// <summary>
        /// Creates a new raw JSON object.
        /// </summary>
        /// <param name="engine"> The script engine. </param>
        /// <param name="rawJSON"> The JSON text of a primitive value. </param>
        public RawJSONObject(ScriptEngine engine, string rawJSON)
            : base(engine, null)
        {
            InitializeProperties(new List<PropertyNameAndValue>(1)
            {
                new PropertyNameAndValue("rawJSON", rawJSON, PropertyAttributes.Enumerable),
            });
            PreventExtensions(throwOnError: false);
        }
    }
}
