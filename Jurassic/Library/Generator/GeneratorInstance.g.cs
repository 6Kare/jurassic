/*
 * This file is auto-generated, do not modify directly.
 */

using System.Collections.Generic;
using Jurassic;

namespace Jurassic.Library
{

	internal partial class GeneratorInstance
	{
		private static List<PropertyNameAndValue> GetDeclarativeProperties(ScriptEngine engine)
		{
			return new List<PropertyNameAndValue>(7)
			{
				new PropertyNameAndValue("next", new ClrStubFunction(engine, "next", 1, __STUB__Next), PropertyAttributes.NonEnumerable),
				new PropertyNameAndValue("return", new ClrStubFunction(engine, "return", 1, __STUB__Return), PropertyAttributes.NonEnumerable),
				new PropertyNameAndValue("throw", new ClrStubFunction(engine, "throw", 1, __STUB__Throw), PropertyAttributes.NonEnumerable),
			};
		}

		private static object __STUB__Next(ScriptEngine engine, object thisObj, object[] args)
		{
			thisObj = TypeConverter.ToObject(engine, thisObj);
			if (!(thisObj is GeneratorInstance))
				throw new JavaScriptException(ErrorType.TypeError, "The method 'next' is not generic.");
			switch (args.Length)
			{
				case 0:
					return ((GeneratorInstance)thisObj).Next(Undefined.Value);
				default:
					return ((GeneratorInstance)thisObj).Next(args[0]);
			}
		}

		private static object __STUB__Return(ScriptEngine engine, object thisObj, object[] args)
		{
			thisObj = TypeConverter.ToObject(engine, thisObj);
			if (!(thisObj is GeneratorInstance))
				throw new JavaScriptException(ErrorType.TypeError, "The method 'return' is not generic.");
			switch (args.Length)
			{
				case 0:
					return ((GeneratorInstance)thisObj).Return(Undefined.Value);
				default:
					return ((GeneratorInstance)thisObj).Return(args[0]);
			}
		}

		private static object __STUB__Throw(ScriptEngine engine, object thisObj, object[] args)
		{
			thisObj = TypeConverter.ToObject(engine, thisObj);
			if (!(thisObj is GeneratorInstance))
				throw new JavaScriptException(ErrorType.TypeError, "The method 'throw' is not generic.");
			switch (args.Length)
			{
				case 0:
					return ((GeneratorInstance)thisObj).Throw(Undefined.Value);
				default:
					return ((GeneratorInstance)thisObj).Throw(args[0]);
			}
		}
	}

}
