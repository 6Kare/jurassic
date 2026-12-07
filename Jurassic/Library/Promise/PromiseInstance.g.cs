/*
 * This file is auto-generated, do not modify directly.
 */

using System.Collections.Generic;
using Jurassic;

namespace Jurassic.Library
{

	public partial class PromiseInstance
	{
		private static List<PropertyNameAndValue> GetDeclarativeProperties(ScriptEngine engine)
		{
			return new List<PropertyNameAndValue>(7)
			{
				new PropertyNameAndValue("finally", new ClrStubFunction(engine, "finally", 1, __STUB__FinallyJS), PropertyAttributes.NonEnumerable),
				new PropertyNameAndValue("catch", new ClrStubFunction(engine, "catch", 1, __STUB__CatchJS), PropertyAttributes.NonEnumerable),
				new PropertyNameAndValue("then", new ClrStubFunction(engine, "then", 2, __STUB__ThenJS), PropertyAttributes.NonEnumerable),
			};
		}

		private static object __STUB__FinallyJS(ScriptEngine engine, object thisObj, object[] args)
		{
			switch (args.Length)
			{
				case 0:
					return FinallyJS(engine, thisObj, Undefined.Value);
				default:
					return FinallyJS(engine, thisObj, args[0]);
			}
		}

		private static object __STUB__CatchJS(ScriptEngine engine, object thisObj, object[] args)
		{
			switch (args.Length)
			{
				case 0:
					return CatchJS(engine, thisObj, Undefined.Value);
				default:
					return CatchJS(engine, thisObj, args[0]);
			}
		}

		private static object __STUB__ThenJS(ScriptEngine engine, object thisObj, object[] args)
		{
			thisObj = TypeConverter.ToObject(engine, thisObj);
			if (!(thisObj is PromiseInstance))
				throw new JavaScriptException(ErrorType.TypeError, "The method 'then' is not generic.");
			switch (args.Length)
			{
				case 0:
					return ((PromiseInstance)thisObj).ThenJS(Undefined.Value, Undefined.Value);
				case 1:
					return ((PromiseInstance)thisObj).ThenJS(args[0], Undefined.Value);
				default:
					return ((PromiseInstance)thisObj).ThenJS(args[0], args[1]);
			}
		}
	}

}
