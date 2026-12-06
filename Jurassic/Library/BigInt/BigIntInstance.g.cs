/*
 * This file is auto-generated, do not modify directly.
 */

using System.Collections.Generic;
using Jurassic;

namespace Jurassic.Library
{

	public partial class BigIntInstance
	{
		private static List<PropertyNameAndValue> GetDeclarativeProperties(ScriptEngine engine)
		{
			return new List<PropertyNameAndValue>(7)
			{
				new PropertyNameAndValue("toString", new ClrStubFunction(engine, "toString", 0, __STUB__ToString), PropertyAttributes.NonEnumerable),
				new PropertyNameAndValue("toLocaleString", new ClrStubFunction(engine, "toLocaleString", 0, __STUB__ToLocaleString), PropertyAttributes.NonEnumerable),
				new PropertyNameAndValue("valueOf", new ClrStubFunction(engine, "valueOf", 0, __STUB__ValueOf), PropertyAttributes.NonEnumerable),
			};
		}

		private static object __STUB__ToString(ScriptEngine engine, object thisObj, object[] args)
		{
			thisObj = TypeConverter.ToObject(engine, thisObj);
			if (!(thisObj is BigIntInstance))
				throw new JavaScriptException(ErrorType.TypeError, "The method 'toString' is not generic.");
			switch (args.Length)
			{
				case 0:
					return ((BigIntInstance)thisObj).ToString(Undefined.Value);
				default:
					return ((BigIntInstance)thisObj).ToString(args[0]);
			}
		}

		private static object __STUB__ToLocaleString(ScriptEngine engine, object thisObj, object[] args)
		{
			thisObj = TypeConverter.ToObject(engine, thisObj);
			if (!(thisObj is BigIntInstance))
				throw new JavaScriptException(ErrorType.TypeError, "The method 'toLocaleString' is not generic.");
			return ((BigIntInstance)thisObj).ToLocaleString();
		}

		private static object __STUB__ValueOf(ScriptEngine engine, object thisObj, object[] args)
		{
			thisObj = TypeConverter.ToObject(engine, thisObj);
			if (!(thisObj is BigIntInstance))
				throw new JavaScriptException(ErrorType.TypeError, "The method 'valueOf' is not generic.");
			return ((BigIntInstance)thisObj).ValueOf();
		}
	}

}
