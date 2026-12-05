using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Reflection;
using ErrorType = Jurassic.Library.ErrorType;

namespace Jurassic.Compiler
{

    /// <summary>
    /// This class is intended only for internal use.
    /// </summary>
    internal static class BinderUtilities
    {
        /// <summary>
        /// Given a set of methods and a set of arguments, determines whether one of the methods
        /// can be unambiguously selected.  Throws an exception if this is not the case.
        /// </summary>
        /// <param name="methodHandles"> An array of handles to the candidate methods. </param>
        /// <param name="engine"> The associated script engine. </param>
        /// <param name="thisValue"> The value of the "this" keyword. </param>
        /// <param name="arguments"> An array of parameter values. </param>
        /// <returns> The index of the selected method. </returns>
        public static int ResolveOverloads(RuntimeMethodHandle[] methodHandles, ScriptEngine engine, object thisValue, object[] arguments)
        {
            Type thisType = GetThisType(thisValue);

            // Get methods from the handles.
            var methods = new BinderMethod[methodHandles.Length];
            for (int i = 0; i < methodHandles.Length; i++)
                methods[i] = new BinderMethod(GetMethodFromHandle(methodHandles[i], thisType));

            // Keep a score for each method.  Add one point if a type conversion is required, or
            // a million points if a type conversion cannot be performed.
            int[] demeritPoints = new int[methods.Length];
            const int disqualification = 65536;
            for (int i = 0; i < methods.Length; i++)
            {
                IEnumerable<BinderArgument> binderArguments = methods[i].GetArguments(arguments.Length);
                foreach (var argument in binderArguments)
                {
                    // Get the input parameter.
                    object input;
                    switch (argument.Source)
                    {
                        case BinderArgumentSource.ThisValue:
                            input = thisValue;
                            break;
                        case BinderArgumentSource.InputParameter:
                            input = arguments[argument.InputParameterIndex];
                            break;
                        default:
                            continue;
                    }

                    // Unwrap the input parameter.
                    if (input is Jurassic.Library.ClrInstanceWrapper)
                        input = ((Jurassic.Library.ClrInstanceWrapper)input).WrappedInstance;

                    // Get the type of the output parameter.
                    Type outputType = argument.Type;
                    TypeCode typeCode = Type.GetTypeCode(outputType);


                    switch (typeCode)
                    {
                        case TypeCode.Boolean:
                            if ((input is bool) == false)
                                demeritPoints[i] += disqualification;
                            break;

                        case TypeCode.SByte:
                        case TypeCode.Byte:
                        case TypeCode.UInt16:
                        case TypeCode.UInt32:
                        case TypeCode.UInt64:
                        case TypeCode.Int16:
                        case TypeCode.Int32:
                        case TypeCode.Int64:
                        case TypeCode.Single:
                        case TypeCode.Decimal:
                        case TypeCode.Double:
                            // To fix ambiguous methods error when there are method with numeric parameters
                            // double has maximal priority
                            if (TypeUtilities.IsNumeric(input) == true)
                                demeritPoints[i] += GetNumericConversionDemerit(typeCode);
                            else
                                demeritPoints[i] += disqualification;
                            break;

                        case TypeCode.Char:
                            if (TypeUtilities.IsString(input) == true)
                                demeritPoints[i]++;
                            else
                                demeritPoints[i] += disqualification;
                            break;

                        case TypeCode.String:
                            if (TypeUtilities.IsString(input) == false && input != Null.Value)
                                demeritPoints[i] += disqualification;
                            break;

                        case TypeCode.DateTime:
                        case TypeCode.Object:
                            if (input == null || input == Undefined.Value)
                            {
                                demeritPoints[i] += disqualification;
                            }
                            else if (input == Null.Value)
                            {
                                if (outputType.IsValueType == true)
                                    demeritPoints[i] += disqualification;
                            }
                            else if (outputType.IsAssignableFrom(input.GetType()) == false)
                            {
                                demeritPoints[i] += disqualification;
                            }
                            else if (outputType != input.GetType())
                            {
                                // To fix ambiguous when the parameter is of type object and there is another method 
                                // with parameter which inherits object.
                                demeritPoints[i]++;
                            }
                            break;


                        case TypeCode.Empty:
                        case TypeCode.DBNull:
                            throw new NotSupportedException(string.Format("{0} is not a supported parameter type.", outputType));
                    }
                    // To fix ambiguous methods error when there are method with smilar parameters, for example int32[] and int32
                    if (argument.IsParamArrayArgument)
                    {
                        demeritPoints[i] += 100;
                    }
                }
                
            }

            // Find the method(s) with the fewest number of demerit points.
            int lowestScore;
            var lowestIndices = _LowestIndices(methods, demeritPoints, out lowestScore);

            // Try to get the method from the most close base type 
            if (lowestIndices.Count > 1)
            {
                for (int i = 0; i < demeritPoints.Length; i++)
                {
                    demeritPoints[i] = disqualification;
                }
                for (int i = 0; i < lowestIndices.Count; i++)
                {
                    int index = lowestIndices[i];
                    demeritPoints[index] = _CalcMethodDistance(thisType, methods[index].DeclaringType);
                }
                lowestIndices = _LowestIndices(methods, demeritPoints, out lowestScore);
            }

            // Try to get the method with most close arguments count
            if (lowestIndices.Count > 1)
            {
                for (int i = 0; i < demeritPoints.Length; i++)
                {
                    demeritPoints[i] = disqualification;
                }
                for (int i = 0; i < lowestIndices.Count; i++)
                {
                    int index = lowestIndices[i];
                    demeritPoints[index] = _CalcArgumentsPoint(methods[index], arguments.Length);
                }
                lowestIndices = _LowestIndices(methods, demeritPoints, out lowestScore);
            }

            // Throw an error if the match is ambiguous.
            if (lowestIndices.Count > 1)
            {
                var ambiguousMethods = new List<BinderMethod>(lowestIndices.Count);
                foreach (var index in lowestIndices)
                    ambiguousMethods.Add(methods[index]);
                throw new JavaScriptException(ErrorType.TypeError, "The method call is ambiguous between the following methods: " + StringHelpers.Join(", ", ambiguousMethods));
            }

            // Throw an error is there is an invalid argument.
            if (lowestIndices.Count == 1 && lowestScore >= disqualification)
                throw new JavaScriptException(ErrorType.TypeError, string.Format("The best method overload {0} has some invalid arguments", methods[lowestIndices[0]]));

            return lowestIndices[0];
        }


        private static List<int> _LowestIndices(BinderMethod[] methods, int[] demeritPoints, out int lowestScore)
        {
            lowestScore = int.MaxValue;
            List<int> lowestIndices = new List<int>();
            for (int i = 0; i < methods.Length; i++)
            {
                if (demeritPoints[i] < lowestScore)
                {
                    lowestScore = demeritPoints[i];
                    lowestIndices.Clear();
                }
                if (demeritPoints[i] <= lowestScore)
                    lowestIndices.Add(i);
            }

            return lowestIndices;
        }


        /// <summary>
        /// Gets the CLR type the method is called on: the wrapped type for static calls, the
        /// type of the wrapped instance for instance calls.
        /// </summary>
        private static Type GetThisType(object thisValue)
        {
            switch (thisValue)
            {
                case Library.ClrInstanceWrapper instanceWrapper:
                    return instanceWrapper.WrappedInstance?.GetType();
                case Library.ClrStaticTypeWrapper staticTypeWrapper:
                    return staticTypeWrapper.WrappedType;
                case Library.ClrInstanceTypeWrapper instanceTypeWrapper:
                    return instanceTypeWrapper.WrappedType;
                default:
                    return thisValue?.GetType();
            }
        }

        private static readonly ConcurrentDictionary<(RuntimeMethodHandle, Type), MethodBase> methodsOfGenericTypes = new();

        /// <summary>
        /// Gets the method for a method handle. A method of a generic type (or a type with a
        /// generic base type) can only be resolved together with its constructed declaring type,
        /// which is looked up in the hierarchy of the type the method is called on.
        /// </summary>
        private static MethodBase GetMethodFromHandle(RuntimeMethodHandle handle, Type thisType)
        {
            if (!HasGenericTypeInHierarchy(thisType))
                return MethodBase.GetMethodFromHandle(handle);
            return methodsOfGenericTypes.GetOrAdd((handle, thisType), static key =>
            {
                // The handle is only compatible with its declaring type or a type derived from it.
                for (var type = key.Item2; type != null; type = type.BaseType)
                {
                    try
                    {
                        return MethodBase.GetMethodFromHandle(key.Item1, type.TypeHandle);
                    }
                    catch (ArgumentException)
                    {
                    }
                }
                return MethodBase.GetMethodFromHandle(key.Item1);
            });
        }

        private static bool HasGenericTypeInHierarchy(Type type)
        {
            for (; type != null; type = type.BaseType)
                if (type.IsGenericType)
                    return true;
            return false;
        }

        /// <summary>
        /// Gets the demerit points for converting a number to the given numeric type: the
        /// conversion to double (the type of a JS number) is preferred.
        /// </summary>
        private static int GetNumericConversionDemerit(TypeCode typeCode)
        {
            switch (typeCode)
            {
                case TypeCode.SByte: return 10;
                case TypeCode.Byte: return 9;
                case TypeCode.UInt16: return 8;
                case TypeCode.UInt32: return 7;
                case TypeCode.UInt64: return 6;
                case TypeCode.Int16: return 5;
                case TypeCode.Int32: return 4;
                case TypeCode.Int64: return 3;
                case TypeCode.Single: return 2;
                case TypeCode.Decimal: return 1;
                default: return 0;
            }
        }


        private static int _CalcMethodDistance(Type thisType, Type declaringType)
        {
            Type currentType = thisType;

            int result = 0;
            while (currentType != null && currentType != declaringType)
            {
                result++;
                currentType = currentType.BaseType;
            }

            return result;
        }


        private static int _CalcArgumentsPoint(BinderMethod method, int argumentsCount)
        {
            int points = Math.Max(method.GetParameters().Length - argumentsCount, 0);
            return points;
        }
    }

}
