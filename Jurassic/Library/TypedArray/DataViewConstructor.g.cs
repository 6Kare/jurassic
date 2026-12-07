/*
 * This file is auto-generated, do not modify directly.
 */

using System.Collections.Generic;
using Jurassic;

namespace Jurassic.Library
{

	public partial class DataViewConstructor
	{

		private static object __STUB__Call(ScriptEngine engine, object thisObj, object[] args)
		{
			thisObj = TypeConverter.ToObject(engine, thisObj);
			if (!(thisObj is DataViewConstructor))
				throw new JavaScriptException(ErrorType.TypeError, "The method 'Call' is not generic.");
			return ((DataViewConstructor)thisObj).Call();
		}

		private static ObjectInstance __STUB__Construct(ScriptEngine engine, FunctionInstance thisObj, FunctionInstance newTarget, object[] args)
		{
			switch (args.Length)
			{
				case 0:
					return ((DataViewConstructor)thisObj).Construct(newTarget, Undefined.Value, Undefined.Value, Undefined.Value);
				case 1:
					return ((DataViewConstructor)thisObj).Construct(newTarget, args[0], Undefined.Value, Undefined.Value);
				case 2:
					return ((DataViewConstructor)thisObj).Construct(newTarget, args[0], args[1], Undefined.Value);
				default:
					return ((DataViewConstructor)thisObj).Construct(newTarget, args[0], args[1], args[2]);
			}
		}
	}

}
