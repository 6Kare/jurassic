/*
 * This file is auto-generated, do not modify directly.
 */

using System.Collections.Generic;
using Jurassic;

namespace Jurassic.Library
{

	internal partial class IteratorWrapper
	{
		private static List<PropertyNameAndValue> GetDeclarativeProperties(ScriptEngine engine)
		{
			return new List<PropertyNameAndValue>(6)
			{
				new PropertyNameAndValue("next", new ClrStubFunction(engine, "next", 0, __STUB__Next), PropertyAttributes.NonEnumerable),
				new PropertyNameAndValue("return", new ClrStubFunction(engine, "return", 0, __STUB__Return), PropertyAttributes.NonEnumerable),
			};
		}

		private static object __STUB__Next(ScriptEngine engine, object thisObj, object[] args)
		{
			thisObj = TypeConverter.ToObject(engine, thisObj);
			if (!(thisObj is IteratorWrapper))
				throw new JavaScriptException(ErrorType.TypeError, "The method 'next' is not generic.");
			return ((IteratorWrapper)thisObj).Next();
		}

		private static object __STUB__Return(ScriptEngine engine, object thisObj, object[] args)
		{
			thisObj = TypeConverter.ToObject(engine, thisObj);
			if (!(thisObj is IteratorWrapper))
				throw new JavaScriptException(ErrorType.TypeError, "The method 'return' is not generic.");
			return ((IteratorWrapper)thisObj).Return();
		}
	}

}
