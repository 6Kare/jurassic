/*
 * This file is auto-generated, do not modify directly.
 */

using System.Collections.Generic;
using Jurassic;

namespace Jurassic.Library
{

	public partial class DataViewInstance
	{
		private static List<PropertyNameAndValue> GetDeclarativeProperties(ScriptEngine engine)
		{
			return new List<PropertyNameAndValue>(26)
			{
				new PropertyNameAndValue("buffer", new PropertyDescriptor(new ClrStubFunction(engine, "get buffer", 0, __GETTER__Buffer), null, PropertyAttributes.Configurable)),
				new PropertyNameAndValue("byteOffset", new PropertyDescriptor(new ClrStubFunction(engine, "get byteOffset", 0, __GETTER__ByteOffset), null, PropertyAttributes.Configurable)),
				new PropertyNameAndValue("byteLength", new PropertyDescriptor(new ClrStubFunction(engine, "get byteLength", 0, __GETTER__ByteLength), null, PropertyAttributes.Configurable)),
				new PropertyNameAndValue("getInt8", new ClrStubFunction(engine, "getInt8", 1, __STUB__GetInt8), PropertyAttributes.NonEnumerable),
				new PropertyNameAndValue("getUint8", new ClrStubFunction(engine, "getUint8", 1, __STUB__GetUint8), PropertyAttributes.NonEnumerable),
				new PropertyNameAndValue("getInt16", new ClrStubFunction(engine, "getInt16", 1, __STUB__GetInt16), PropertyAttributes.NonEnumerable),
				new PropertyNameAndValue("getUint16", new ClrStubFunction(engine, "getUint16", 1, __STUB__GetUint16), PropertyAttributes.NonEnumerable),
				new PropertyNameAndValue("getInt32", new ClrStubFunction(engine, "getInt32", 1, __STUB__GetInt32), PropertyAttributes.NonEnumerable),
				new PropertyNameAndValue("getUint32", new ClrStubFunction(engine, "getUint32", 1, __STUB__GetUint32), PropertyAttributes.NonEnumerable),
				new PropertyNameAndValue("getFloat16", new ClrStubFunction(engine, "getFloat16", 1, __STUB__GetFloat16), PropertyAttributes.NonEnumerable),
				new PropertyNameAndValue("getFloat32", new ClrStubFunction(engine, "getFloat32", 1, __STUB__GetFloat32), PropertyAttributes.NonEnumerable),
				new PropertyNameAndValue("getFloat64", new ClrStubFunction(engine, "getFloat64", 1, __STUB__GetFloat64), PropertyAttributes.NonEnumerable),
				new PropertyNameAndValue("getBigInt64", new ClrStubFunction(engine, "getBigInt64", 1, __STUB__GetBigInt64), PropertyAttributes.NonEnumerable),
				new PropertyNameAndValue("getBigUint64", new ClrStubFunction(engine, "getBigUint64", 1, __STUB__GetBigUint64), PropertyAttributes.NonEnumerable),
				new PropertyNameAndValue("setInt8", new ClrStubFunction(engine, "setInt8", 2, __STUB__SetInt8), PropertyAttributes.NonEnumerable),
				new PropertyNameAndValue("setUint8", new ClrStubFunction(engine, "setUint8", 2, __STUB__SetUint8), PropertyAttributes.NonEnumerable),
				new PropertyNameAndValue("setInt16", new ClrStubFunction(engine, "setInt16", 2, __STUB__SetInt16), PropertyAttributes.NonEnumerable),
				new PropertyNameAndValue("setUint16", new ClrStubFunction(engine, "setUint16", 2, __STUB__SetUint16), PropertyAttributes.NonEnumerable),
				new PropertyNameAndValue("setInt32", new ClrStubFunction(engine, "setInt32", 2, __STUB__SetInt32), PropertyAttributes.NonEnumerable),
				new PropertyNameAndValue("setUint32", new ClrStubFunction(engine, "setUint32", 2, __STUB__SetUint32), PropertyAttributes.NonEnumerable),
				new PropertyNameAndValue("setFloat16", new ClrStubFunction(engine, "setFloat16", 2, __STUB__SetFloat16), PropertyAttributes.NonEnumerable),
				new PropertyNameAndValue("setFloat32", new ClrStubFunction(engine, "setFloat32", 2, __STUB__SetFloat32), PropertyAttributes.NonEnumerable),
				new PropertyNameAndValue("setFloat64", new ClrStubFunction(engine, "setFloat64", 2, __STUB__SetFloat64), PropertyAttributes.NonEnumerable),
				new PropertyNameAndValue("setBigInt64", new ClrStubFunction(engine, "setBigInt64", 2, __STUB__SetBigInt64), PropertyAttributes.NonEnumerable),
				new PropertyNameAndValue("setBigUint64", new ClrStubFunction(engine, "setBigUint64", 2, __STUB__SetBigUint64), PropertyAttributes.NonEnumerable),
			};
		}

		private static object __GETTER__Buffer(ScriptEngine engine, object thisObj, object[] args)
		{
			thisObj = TypeConverter.ToObject(engine, thisObj);
			if (!(thisObj is DataViewInstance))
				throw new JavaScriptException(ErrorType.TypeError, "The method 'get buffer' is not generic.");
			return ((DataViewInstance)thisObj).Buffer;
		}

		private static object __GETTER__ByteOffset(ScriptEngine engine, object thisObj, object[] args)
		{
			thisObj = TypeConverter.ToObject(engine, thisObj);
			if (!(thisObj is DataViewInstance))
				throw new JavaScriptException(ErrorType.TypeError, "The method 'get byteOffset' is not generic.");
			return ((DataViewInstance)thisObj).ByteOffset;
		}

		private static object __GETTER__ByteLength(ScriptEngine engine, object thisObj, object[] args)
		{
			thisObj = TypeConverter.ToObject(engine, thisObj);
			if (!(thisObj is DataViewInstance))
				throw new JavaScriptException(ErrorType.TypeError, "The method 'get byteLength' is not generic.");
			return ((DataViewInstance)thisObj).ByteLength;
		}

		private static object __STUB__GetInt8(ScriptEngine engine, object thisObj, object[] args)
		{
			thisObj = TypeConverter.ToObject(engine, thisObj);
			if (!(thisObj is DataViewInstance))
				throw new JavaScriptException(ErrorType.TypeError, "The method 'getInt8' is not generic.");
			switch (args.Length)
			{
				case 0:
					return ((DataViewInstance)thisObj).GetInt8(Undefined.Value);
				default:
					return ((DataViewInstance)thisObj).GetInt8(args[0]);
			}
		}

		private static object __STUB__GetUint8(ScriptEngine engine, object thisObj, object[] args)
		{
			thisObj = TypeConverter.ToObject(engine, thisObj);
			if (!(thisObj is DataViewInstance))
				throw new JavaScriptException(ErrorType.TypeError, "The method 'getUint8' is not generic.");
			switch (args.Length)
			{
				case 0:
					return ((DataViewInstance)thisObj).GetUint8(Undefined.Value);
				default:
					return ((DataViewInstance)thisObj).GetUint8(args[0]);
			}
		}

		private static object __STUB__GetInt16(ScriptEngine engine, object thisObj, object[] args)
		{
			thisObj = TypeConverter.ToObject(engine, thisObj);
			if (!(thisObj is DataViewInstance))
				throw new JavaScriptException(ErrorType.TypeError, "The method 'getInt16' is not generic.");
			switch (args.Length)
			{
				case 0:
					return ((DataViewInstance)thisObj).GetInt16(Undefined.Value, Undefined.Value);
				case 1:
					return ((DataViewInstance)thisObj).GetInt16(args[0], Undefined.Value);
				default:
					return ((DataViewInstance)thisObj).GetInt16(args[0], args[1]);
			}
		}

		private static object __STUB__GetUint16(ScriptEngine engine, object thisObj, object[] args)
		{
			thisObj = TypeConverter.ToObject(engine, thisObj);
			if (!(thisObj is DataViewInstance))
				throw new JavaScriptException(ErrorType.TypeError, "The method 'getUint16' is not generic.");
			switch (args.Length)
			{
				case 0:
					return ((DataViewInstance)thisObj).GetUint16(Undefined.Value, Undefined.Value);
				case 1:
					return ((DataViewInstance)thisObj).GetUint16(args[0], Undefined.Value);
				default:
					return ((DataViewInstance)thisObj).GetUint16(args[0], args[1]);
			}
		}

		private static object __STUB__GetInt32(ScriptEngine engine, object thisObj, object[] args)
		{
			thisObj = TypeConverter.ToObject(engine, thisObj);
			if (!(thisObj is DataViewInstance))
				throw new JavaScriptException(ErrorType.TypeError, "The method 'getInt32' is not generic.");
			switch (args.Length)
			{
				case 0:
					return ((DataViewInstance)thisObj).GetInt32(Undefined.Value, Undefined.Value);
				case 1:
					return ((DataViewInstance)thisObj).GetInt32(args[0], Undefined.Value);
				default:
					return ((DataViewInstance)thisObj).GetInt32(args[0], args[1]);
			}
		}

		private static object __STUB__GetUint32(ScriptEngine engine, object thisObj, object[] args)
		{
			thisObj = TypeConverter.ToObject(engine, thisObj);
			if (!(thisObj is DataViewInstance))
				throw new JavaScriptException(ErrorType.TypeError, "The method 'getUint32' is not generic.");
			switch (args.Length)
			{
				case 0:
					return ((DataViewInstance)thisObj).GetUint32(Undefined.Value, Undefined.Value);
				case 1:
					return ((DataViewInstance)thisObj).GetUint32(args[0], Undefined.Value);
				default:
					return ((DataViewInstance)thisObj).GetUint32(args[0], args[1]);
			}
		}

		private static object __STUB__GetFloat16(ScriptEngine engine, object thisObj, object[] args)
		{
			thisObj = TypeConverter.ToObject(engine, thisObj);
			if (!(thisObj is DataViewInstance))
				throw new JavaScriptException(ErrorType.TypeError, "The method 'getFloat16' is not generic.");
			switch (args.Length)
			{
				case 0:
					return ((DataViewInstance)thisObj).GetFloat16(Undefined.Value, Undefined.Value);
				case 1:
					return ((DataViewInstance)thisObj).GetFloat16(args[0], Undefined.Value);
				default:
					return ((DataViewInstance)thisObj).GetFloat16(args[0], args[1]);
			}
		}

		private static object __STUB__GetFloat32(ScriptEngine engine, object thisObj, object[] args)
		{
			thisObj = TypeConverter.ToObject(engine, thisObj);
			if (!(thisObj is DataViewInstance))
				throw new JavaScriptException(ErrorType.TypeError, "The method 'getFloat32' is not generic.");
			switch (args.Length)
			{
				case 0:
					return ((DataViewInstance)thisObj).GetFloat32(Undefined.Value, Undefined.Value);
				case 1:
					return ((DataViewInstance)thisObj).GetFloat32(args[0], Undefined.Value);
				default:
					return ((DataViewInstance)thisObj).GetFloat32(args[0], args[1]);
			}
		}

		private static object __STUB__GetFloat64(ScriptEngine engine, object thisObj, object[] args)
		{
			thisObj = TypeConverter.ToObject(engine, thisObj);
			if (!(thisObj is DataViewInstance))
				throw new JavaScriptException(ErrorType.TypeError, "The method 'getFloat64' is not generic.");
			switch (args.Length)
			{
				case 0:
					return ((DataViewInstance)thisObj).GetFloat64(Undefined.Value, Undefined.Value);
				case 1:
					return ((DataViewInstance)thisObj).GetFloat64(args[0], Undefined.Value);
				default:
					return ((DataViewInstance)thisObj).GetFloat64(args[0], args[1]);
			}
		}

		private static object __STUB__GetBigInt64(ScriptEngine engine, object thisObj, object[] args)
		{
			thisObj = TypeConverter.ToObject(engine, thisObj);
			if (!(thisObj is DataViewInstance))
				throw new JavaScriptException(ErrorType.TypeError, "The method 'getBigInt64' is not generic.");
			switch (args.Length)
			{
				case 0:
					return ((DataViewInstance)thisObj).GetBigInt64(Undefined.Value, Undefined.Value);
				case 1:
					return ((DataViewInstance)thisObj).GetBigInt64(args[0], Undefined.Value);
				default:
					return ((DataViewInstance)thisObj).GetBigInt64(args[0], args[1]);
			}
		}

		private static object __STUB__GetBigUint64(ScriptEngine engine, object thisObj, object[] args)
		{
			thisObj = TypeConverter.ToObject(engine, thisObj);
			if (!(thisObj is DataViewInstance))
				throw new JavaScriptException(ErrorType.TypeError, "The method 'getBigUint64' is not generic.");
			switch (args.Length)
			{
				case 0:
					return ((DataViewInstance)thisObj).GetBigUint64(Undefined.Value, Undefined.Value);
				case 1:
					return ((DataViewInstance)thisObj).GetBigUint64(args[0], Undefined.Value);
				default:
					return ((DataViewInstance)thisObj).GetBigUint64(args[0], args[1]);
			}
		}

		private static object __STUB__SetInt8(ScriptEngine engine, object thisObj, object[] args)
		{
			thisObj = TypeConverter.ToObject(engine, thisObj);
			if (!(thisObj is DataViewInstance))
				throw new JavaScriptException(ErrorType.TypeError, "The method 'setInt8' is not generic.");
			switch (args.Length)
			{
				case 0:
					((DataViewInstance)thisObj).SetInt8(Undefined.Value, Undefined.Value); return Undefined.Value;
				case 1:
					((DataViewInstance)thisObj).SetInt8(args[0], Undefined.Value); return Undefined.Value;
				default:
					((DataViewInstance)thisObj).SetInt8(args[0], args[1]); return Undefined.Value;
			}
		}

		private static object __STUB__SetUint8(ScriptEngine engine, object thisObj, object[] args)
		{
			thisObj = TypeConverter.ToObject(engine, thisObj);
			if (!(thisObj is DataViewInstance))
				throw new JavaScriptException(ErrorType.TypeError, "The method 'setUint8' is not generic.");
			switch (args.Length)
			{
				case 0:
					((DataViewInstance)thisObj).SetUint8(Undefined.Value, Undefined.Value); return Undefined.Value;
				case 1:
					((DataViewInstance)thisObj).SetUint8(args[0], Undefined.Value); return Undefined.Value;
				default:
					((DataViewInstance)thisObj).SetUint8(args[0], args[1]); return Undefined.Value;
			}
		}

		private static object __STUB__SetInt16(ScriptEngine engine, object thisObj, object[] args)
		{
			thisObj = TypeConverter.ToObject(engine, thisObj);
			if (!(thisObj is DataViewInstance))
				throw new JavaScriptException(ErrorType.TypeError, "The method 'setInt16' is not generic.");
			switch (args.Length)
			{
				case 0:
					((DataViewInstance)thisObj).SetInt16(Undefined.Value, Undefined.Value, Undefined.Value); return Undefined.Value;
				case 1:
					((DataViewInstance)thisObj).SetInt16(args[0], Undefined.Value, Undefined.Value); return Undefined.Value;
				case 2:
					((DataViewInstance)thisObj).SetInt16(args[0], args[1], Undefined.Value); return Undefined.Value;
				default:
					((DataViewInstance)thisObj).SetInt16(args[0], args[1], args[2]); return Undefined.Value;
			}
		}

		private static object __STUB__SetUint16(ScriptEngine engine, object thisObj, object[] args)
		{
			thisObj = TypeConverter.ToObject(engine, thisObj);
			if (!(thisObj is DataViewInstance))
				throw new JavaScriptException(ErrorType.TypeError, "The method 'setUint16' is not generic.");
			switch (args.Length)
			{
				case 0:
					((DataViewInstance)thisObj).SetUint16(Undefined.Value, Undefined.Value, Undefined.Value); return Undefined.Value;
				case 1:
					((DataViewInstance)thisObj).SetUint16(args[0], Undefined.Value, Undefined.Value); return Undefined.Value;
				case 2:
					((DataViewInstance)thisObj).SetUint16(args[0], args[1], Undefined.Value); return Undefined.Value;
				default:
					((DataViewInstance)thisObj).SetUint16(args[0], args[1], args[2]); return Undefined.Value;
			}
		}

		private static object __STUB__SetInt32(ScriptEngine engine, object thisObj, object[] args)
		{
			thisObj = TypeConverter.ToObject(engine, thisObj);
			if (!(thisObj is DataViewInstance))
				throw new JavaScriptException(ErrorType.TypeError, "The method 'setInt32' is not generic.");
			switch (args.Length)
			{
				case 0:
					((DataViewInstance)thisObj).SetInt32(Undefined.Value, Undefined.Value, Undefined.Value); return Undefined.Value;
				case 1:
					((DataViewInstance)thisObj).SetInt32(args[0], Undefined.Value, Undefined.Value); return Undefined.Value;
				case 2:
					((DataViewInstance)thisObj).SetInt32(args[0], args[1], Undefined.Value); return Undefined.Value;
				default:
					((DataViewInstance)thisObj).SetInt32(args[0], args[1], args[2]); return Undefined.Value;
			}
		}

		private static object __STUB__SetUint32(ScriptEngine engine, object thisObj, object[] args)
		{
			thisObj = TypeConverter.ToObject(engine, thisObj);
			if (!(thisObj is DataViewInstance))
				throw new JavaScriptException(ErrorType.TypeError, "The method 'setUint32' is not generic.");
			switch (args.Length)
			{
				case 0:
					((DataViewInstance)thisObj).SetUint32(Undefined.Value, Undefined.Value, Undefined.Value); return Undefined.Value;
				case 1:
					((DataViewInstance)thisObj).SetUint32(args[0], Undefined.Value, Undefined.Value); return Undefined.Value;
				case 2:
					((DataViewInstance)thisObj).SetUint32(args[0], args[1], Undefined.Value); return Undefined.Value;
				default:
					((DataViewInstance)thisObj).SetUint32(args[0], args[1], args[2]); return Undefined.Value;
			}
		}

		private static object __STUB__SetFloat16(ScriptEngine engine, object thisObj, object[] args)
		{
			thisObj = TypeConverter.ToObject(engine, thisObj);
			if (!(thisObj is DataViewInstance))
				throw new JavaScriptException(ErrorType.TypeError, "The method 'setFloat16' is not generic.");
			switch (args.Length)
			{
				case 0:
					((DataViewInstance)thisObj).SetFloat16(Undefined.Value, Undefined.Value, Undefined.Value); return Undefined.Value;
				case 1:
					((DataViewInstance)thisObj).SetFloat16(args[0], Undefined.Value, Undefined.Value); return Undefined.Value;
				case 2:
					((DataViewInstance)thisObj).SetFloat16(args[0], args[1], Undefined.Value); return Undefined.Value;
				default:
					((DataViewInstance)thisObj).SetFloat16(args[0], args[1], args[2]); return Undefined.Value;
			}
		}

		private static object __STUB__SetFloat32(ScriptEngine engine, object thisObj, object[] args)
		{
			thisObj = TypeConverter.ToObject(engine, thisObj);
			if (!(thisObj is DataViewInstance))
				throw new JavaScriptException(ErrorType.TypeError, "The method 'setFloat32' is not generic.");
			switch (args.Length)
			{
				case 0:
					((DataViewInstance)thisObj).SetFloat32(Undefined.Value, Undefined.Value, Undefined.Value); return Undefined.Value;
				case 1:
					((DataViewInstance)thisObj).SetFloat32(args[0], Undefined.Value, Undefined.Value); return Undefined.Value;
				case 2:
					((DataViewInstance)thisObj).SetFloat32(args[0], args[1], Undefined.Value); return Undefined.Value;
				default:
					((DataViewInstance)thisObj).SetFloat32(args[0], args[1], args[2]); return Undefined.Value;
			}
		}

		private static object __STUB__SetFloat64(ScriptEngine engine, object thisObj, object[] args)
		{
			thisObj = TypeConverter.ToObject(engine, thisObj);
			if (!(thisObj is DataViewInstance))
				throw new JavaScriptException(ErrorType.TypeError, "The method 'setFloat64' is not generic.");
			switch (args.Length)
			{
				case 0:
					((DataViewInstance)thisObj).SetFloat64(Undefined.Value, Undefined.Value, Undefined.Value); return Undefined.Value;
				case 1:
					((DataViewInstance)thisObj).SetFloat64(args[0], Undefined.Value, Undefined.Value); return Undefined.Value;
				case 2:
					((DataViewInstance)thisObj).SetFloat64(args[0], args[1], Undefined.Value); return Undefined.Value;
				default:
					((DataViewInstance)thisObj).SetFloat64(args[0], args[1], args[2]); return Undefined.Value;
			}
		}

		private static object __STUB__SetBigInt64(ScriptEngine engine, object thisObj, object[] args)
		{
			thisObj = TypeConverter.ToObject(engine, thisObj);
			if (!(thisObj is DataViewInstance))
				throw new JavaScriptException(ErrorType.TypeError, "The method 'setBigInt64' is not generic.");
			switch (args.Length)
			{
				case 0:
					((DataViewInstance)thisObj).SetBigInt64(Undefined.Value, Undefined.Value, Undefined.Value); return Undefined.Value;
				case 1:
					((DataViewInstance)thisObj).SetBigInt64(args[0], Undefined.Value, Undefined.Value); return Undefined.Value;
				case 2:
					((DataViewInstance)thisObj).SetBigInt64(args[0], args[1], Undefined.Value); return Undefined.Value;
				default:
					((DataViewInstance)thisObj).SetBigInt64(args[0], args[1], args[2]); return Undefined.Value;
			}
		}

		private static object __STUB__SetBigUint64(ScriptEngine engine, object thisObj, object[] args)
		{
			thisObj = TypeConverter.ToObject(engine, thisObj);
			if (!(thisObj is DataViewInstance))
				throw new JavaScriptException(ErrorType.TypeError, "The method 'setBigUint64' is not generic.");
			switch (args.Length)
			{
				case 0:
					((DataViewInstance)thisObj).SetBigUint64(Undefined.Value, Undefined.Value, Undefined.Value); return Undefined.Value;
				case 1:
					((DataViewInstance)thisObj).SetBigUint64(args[0], Undefined.Value, Undefined.Value); return Undefined.Value;
				case 2:
					((DataViewInstance)thisObj).SetBigUint64(args[0], args[1], Undefined.Value); return Undefined.Value;
				default:
					((DataViewInstance)thisObj).SetBigUint64(args[0], args[1], args[2]); return Undefined.Value;
			}
		}
	}

}
