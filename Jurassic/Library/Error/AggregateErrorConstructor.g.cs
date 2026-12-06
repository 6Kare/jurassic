/*
 * This file is auto-generated, do not modify directly.
 */

using System.Collections.Generic;
using Jurassic;

namespace Jurassic.Library
{

	public partial class AggregateErrorConstructor
	{

		private static object __STUB__Call(ScriptEngine engine, object thisObj, object[] args)
		{
			thisObj = TypeConverter.ToObject(engine, thisObj);
			if (!(thisObj is AggregateErrorConstructor))
				throw new JavaScriptException(ErrorType.TypeError, "The method 'Call' is not generic.");
			switch (args.Length)
			{
				case 0:
					return ((AggregateErrorConstructor)thisObj).Call(Undefined.Value, null, null);
				case 1:
					return ((AggregateErrorConstructor)thisObj).Call(args[0], null, null);
				case 2:
					return ((AggregateErrorConstructor)thisObj).Call(args[0], TypeUtilities.IsUndefined(args[1]) ? null : args[1], null);
				default:
					return ((AggregateErrorConstructor)thisObj).Call(args[0], TypeUtilities.IsUndefined(args[1]) ? null : args[1], TypeUtilities.IsUndefined(args[2]) ? null : args[2]);
			}
		}

		private static ObjectInstance __STUB__Construct(ScriptEngine engine, FunctionInstance thisObj, FunctionInstance newTarget, object[] args)
		{
			switch (args.Length)
			{
				case 0:
					return ((AggregateErrorConstructor)thisObj).Construct(Undefined.Value, null, null);
				case 1:
					return ((AggregateErrorConstructor)thisObj).Construct(args[0], null, null);
				case 2:
					return ((AggregateErrorConstructor)thisObj).Construct(args[0], TypeUtilities.IsUndefined(args[1]) ? null : args[1], null);
				default:
					return ((AggregateErrorConstructor)thisObj).Construct(args[0], TypeUtilities.IsUndefined(args[1]) ? null : args[1], TypeUtilities.IsUndefined(args[2]) ? null : args[2]);
			}
		}
	}

}
