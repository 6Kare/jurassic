/*
 * This file is auto-generated, do not modify directly.
 */

using System.Collections.Generic;
using Jurassic;

namespace Jurassic.Library
{

	public partial class BigIntConstructor
	{
		private static List<PropertyNameAndValue> GetDeclarativeProperties(ScriptEngine engine)
		{
			return new List<PropertyNameAndValue>(6)
			{
				new PropertyNameAndValue("asIntN", new ClrStubFunction(engine, "asIntN", 2, __STUB__AsIntN), PropertyAttributes.NonEnumerable),
				new PropertyNameAndValue("asUintN", new ClrStubFunction(engine, "asUintN", 2, __STUB__AsUintN), PropertyAttributes.NonEnumerable),
			};
		}

		private static object __STUB__Call(ScriptEngine engine, object thisObj, object[] args)
		{
			thisObj = TypeConverter.ToObject(engine, thisObj);
			if (!(thisObj is BigIntConstructor))
				throw new JavaScriptException(ErrorType.TypeError, "The method 'Call' is not generic.");
			switch (args.Length)
			{
				case 0:
					return ((BigIntConstructor)thisObj).Call(Undefined.Value);
				default:
					return ((BigIntConstructor)thisObj).Call(args[0]);
			}
		}

		private static ObjectInstance __STUB__Construct(ScriptEngine engine, FunctionInstance thisObj, FunctionInstance newTarget, object[] args)
		{
			return ((BigIntConstructor)thisObj).Construct();
		}

		private static object __STUB__AsIntN(ScriptEngine engine, object thisObj, object[] args)
		{
			switch (args.Length)
			{
				case 0:
					return AsIntN(Undefined.Value, Undefined.Value);
				case 1:
					return AsIntN(args[0], Undefined.Value);
				default:
					return AsIntN(args[0], args[1]);
			}
		}

		private static object __STUB__AsUintN(ScriptEngine engine, object thisObj, object[] args)
		{
			switch (args.Length)
			{
				case 0:
					return AsUintN(Undefined.Value, Undefined.Value);
				case 1:
					return AsUintN(args[0], Undefined.Value);
				default:
					return AsUintN(args[0], args[1]);
			}
		}
	}

}
