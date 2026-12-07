/*
 * This file is auto-generated, do not modify directly.
 */

using System.Collections.Generic;
using Jurassic;

namespace Jurassic.Library
{

	public partial class ErrorConstructor
	{

		private static object __STUB__CallJS(ScriptEngine engine, object thisObj, object[] args)
		{
			thisObj = TypeConverter.ToObject(engine, thisObj);
			if (!(thisObj is ErrorConstructor))
				throw new JavaScriptException(ErrorType.TypeError, "The method 'CallJS' is not generic.");
			switch (args.Length)
			{
				case 0:
					return ((ErrorConstructor)thisObj).CallJS(null, null);
				case 1:
					return ((ErrorConstructor)thisObj).CallJS(TypeUtilities.IsUndefined(args[0]) ? null : args[0], null);
				default:
					return ((ErrorConstructor)thisObj).CallJS(TypeUtilities.IsUndefined(args[0]) ? null : args[0], TypeUtilities.IsUndefined(args[1]) ? null : args[1]);
			}
		}

		private static ObjectInstance __STUB__ConstructJS(ScriptEngine engine, FunctionInstance thisObj, FunctionInstance newTarget, object[] args)
		{
			switch (args.Length)
			{
				case 0:
					return ((ErrorConstructor)thisObj).ConstructJS(null, null);
				case 1:
					return ((ErrorConstructor)thisObj).ConstructJS(TypeUtilities.IsUndefined(args[0]) ? null : args[0], null);
				default:
					return ((ErrorConstructor)thisObj).ConstructJS(TypeUtilities.IsUndefined(args[0]) ? null : args[0], TypeUtilities.IsUndefined(args[1]) ? null : args[1]);
			}
		}
	}

}
