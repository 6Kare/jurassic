/*
 * This file is auto-generated, do not modify directly.
 */

using System.Collections.Generic;
using Jurassic;

namespace Jurassic.Library
{

	public partial class DateConstructor
	{
		private static List<PropertyNameAndValue> GetDeclarativeProperties(ScriptEngine engine)
		{
			return new List<PropertyNameAndValue>(7)
			{
				new PropertyNameAndValue("now", new ClrStubFunction(engine, "now", 0, __STUB__Now), PropertyAttributes.NonEnumerable),
				new PropertyNameAndValue("UTC", new ClrStubFunction(engine, "UTC", 7, __STUB__UTCJS), PropertyAttributes.NonEnumerable),
				new PropertyNameAndValue("parse", new ClrStubFunction(engine, "parse", 1, __STUB__Parse), PropertyAttributes.NonEnumerable),
			};
		}

		private static object __STUB__Call(ScriptEngine engine, object thisObj, object[] args)
		{
			thisObj = TypeConverter.ToObject(engine, thisObj);
			if (!(thisObj is DateConstructor))
				throw new JavaScriptException(ErrorType.TypeError, "The method 'Call' is not generic.");
			return ((DateConstructor)thisObj).Call();
		}

		private static ObjectInstance __STUB__Construct(ScriptEngine engine, FunctionInstance thisObj, FunctionInstance newTarget, object[] args)
		{
			switch (args.Length)
			{
				case 0:
					return ((DateConstructor)thisObj).Construct(new object[0]);
				default:
					return ((DateConstructor)thisObj).Construct(args);
			}
		}

		private static object __STUB__Now(ScriptEngine engine, object thisObj, object[] args)
		{
			return Now();
		}

		private static object __STUB__UTCJS(ScriptEngine engine, object thisObj, object[] args)
		{
			switch (args.Length)
			{
				case 0:
					return UTCJS(new object[0]);
				default:
					return UTCJS(args);
			}
		}

		private static object __STUB__Parse(ScriptEngine engine, object thisObj, object[] args)
		{
			switch (args.Length)
			{
				case 0:
					return Parse("undefined");
				default:
					return Parse(TypeConverter.ToString(args[0]));
			}
		}
	}

}
