/*
 * This file is auto-generated, do not modify directly.
 */

using System.Collections.Generic;
using Jurassic;

namespace Jurassic.Library
{

	public partial class WeakRefInstance
	{
		private static List<PropertyNameAndValue> GetDeclarativeProperties(ScriptEngine engine)
		{
			return new List<PropertyNameAndValue>(5)
			{
				new PropertyNameAndValue("deref", new ClrStubFunction(engine, "deref", 0, __STUB__Deref), PropertyAttributes.NonEnumerable),
			};
		}

		private static object __STUB__Deref(ScriptEngine engine, object thisObj, object[] args)
		{
			thisObj = TypeConverter.ToObject(engine, thisObj);
			if (!(thisObj is WeakRefInstance))
				throw new JavaScriptException(ErrorType.TypeError, "The method 'deref' is not generic.");
			return ((WeakRefInstance)thisObj).Deref();
		}
	}

}
