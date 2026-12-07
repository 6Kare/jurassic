using System;
using System.Collections.Generic;

namespace Jurassic.Library
{
    /// <summary>
    /// Represents the built-in javascript Date object.
    /// </summary>
    public partial class DateConstructor : ClrStubFunction
    {
        //     INITIALIZATION
        //_________________________________________________________________________________________


        /// <summary>
        /// Creates a new Date object.
        /// </summary>
        /// <param name="prototype"> The next object in the prototype chain. </param>
        internal DateConstructor(ObjectInstance prototype)
            : base(prototype, __STUB__Construct, __STUB__Call)
        {
            // Initialize the constructor properties.
            var properties = GetDeclarativeProperties(Engine);
            InitializeConstructorProperties(properties, "Date", 7, DateInstance.CreatePrototype(Engine, this));
            InitializeProperties(properties);
        }



        //     JAVASCRIPT INTERNAL FUNCTIONS
        //_________________________________________________________________________________________


        /// <summary>
        /// Called when the Date object is invoked like a function, e.g. var x = Date().
        /// Returns a string representing the current time.
        /// </summary>
        [JSCallFunction]
        public string Call()
        {
            return DateInstance.ToString(new DateInstance(this.InstancePrototype));
        }

        /// <summary>
        /// Creates a new Date object and sets its value to the current time.
        /// </summary>
        public DateInstance Construct()
        {
            return new DateInstance(this.InstancePrototype);
        }

        /// <summary>
        /// Creates a new Date object from a millisecond value.
        /// </summary>
        /// <param name="milliseconds"> The number of milliseconds since 1 January 1970 00:00:00 UTC. </param>
        public DateInstance Construct(double milliseconds)
        {
            return new DateInstance(this.InstancePrototype, milliseconds);
        }

        /// <summary>
        /// Creates a new Date object from a string.
        /// </summary>
        /// <param name="dateStr"> A string representing a date, expressed in RFC 1123 format. </param>
        public DateInstance Construct(string dateStr)
        {
            return new DateInstance(this.InstancePrototype, dateStr);
        }

        /// <summary>
        /// Creates a new Date object from various date components, expressed in local time.
        /// </summary>
        /// <param name="year"> The full year. </param>
        /// <param name="month"> The month as an integer between 0 and 11 (january to december). </param>
        /// <param name="day"> The day of the month, from 1 to 31.  Defaults to 1. </param>
        /// <param name="hour"> The number of hours since midnight, from 0 to 23.  Defaults to 0. </param>
        /// <param name="minute"> The number of minutes, from 0 to 59.  Defaults to 0. </param>
        /// <param name="second"> The number of seconds, from 0 to 59.  Defaults to 0. </param>
        /// <param name="millisecond"> The number of milliseconds, from 0 to 999.  Defaults to 0. </param>
        /// <remarks>
        /// If any of the parameters are out of range, then the other values are modified accordingly.
        /// </remarks>
        public DateInstance Construct(int year, int month, int day = 1, int hour = 0,
            int minute = 0, int second = 0, int millisecond = 0)
        {
            return new DateInstance(this.InstancePrototype, year, month, day, hour, minute, second, millisecond);
        }

        /// <summary>
        /// Creates a new Date object from various date components, expressed in local time.
        /// </summary>
        /// <param name="components"> An array containing date components, in the following order:
        /// year, month, day, hour, minute, second and millisecond. </param>
        /// <remarks>
        /// If any of the parameters are out of range, then the other values are modified accordingly.
        /// </remarks>
        [JSConstructorFunction]
        public DateInstance Construct(params object[] components)
        {
            if (components.Length == 0)
                return Construct();
            if (components.Length == 1)
            {
                // A Date is copied without calling its methods; other values are converted to
                // a primitive first, and a string is parsed.
                if (components[0] is DateInstance date)
                    return Construct(date.ValueInMilliseconds);
                var primitive = TypeConverter.ToPrimitive(components[0], PrimitiveTypeHint.None);
                if (TypeUtilities.IsString(primitive))
                    return Construct(TypeConverter.ToString(primitive));
                return Construct(TypeConverter.ToNumber(primitive));
            }
            return Construct(DateInstance.FromComponents(ToComponents(components), local: true));
        }

        /// <summary>
        /// Converts the arguments of the Date constructor or Date.UTC to numbers, in order, with
        /// the defaults for missing values (NaN for the year and the month, 1 for the day, 0 for
        /// the rest).
        /// </summary>
        private static double[] ToComponents(object[] args)
        {
            var result = new double[] { double.NaN, double.NaN, 1, 0, 0, 0, 0 };
            for (int i = 0; i < Math.Min(args.Length, 7); i++)
                result[i] = TypeConverter.ToNumber(args[i]);
            return result;
        }




        //     JAVASCRIPT FUNCTIONS
        //_________________________________________________________________________________________


        /// <summary>
        /// Returns the current date and time as the number of milliseconds elapsed since January 1,
        /// 1970, 00:00:00 UTC.
        /// </summary>
        /// <returns> The current date and time as the number of milliseconds elapsed since January 1,
        /// 1970, 00:00:00 UTC. </returns>
        [JSInternalFunction(Name = "now")]
        public static double Now()
        {
            return DateInstance.Now();
        }

        /// <summary>
        /// Given the components of a UTC date, returns the number of milliseconds since January 1,
        /// 1970, 00:00:00 UTC to that date.
        /// </summary>
        /// <param name="year"> The full year. </param>
        /// <param name="month"> The month as an integer between 0 and 11 (january to december). </param>
        /// <param name="day"> The day of the month, from 1 to 31.  Defaults to 1. </param>
        /// <param name="hour"> The number of hours since midnight, from 0 to 23.  Defaults to 0. </param>
        /// <param name="minute"> The number of minutes, from 0 to 59.  Defaults to 0. </param>
        /// <param name="second"> The number of seconds, from 0 to 59.  Defaults to 0. </param>
        /// <param name="millisecond"> The number of milliseconds, from 0 to 999.  Defaults to 0. </param>
        /// <returns> The number of milliseconds since January 1, 1970, 00:00:00 UTC to the given
        /// date. </returns>
        /// <remarks>
        /// This method differs from the Date constructor in two ways:
        /// 1. The date components are specified in UTC time rather than local time.
        /// 2. A number is returned instead of a Date instance.
        /// 
        /// If any of the parameters are out of range, then the other values are modified accordingly.
        /// </remarks>
        public static double UTC(int year, int month, int day = 1, int hour = 0,
            int minute = 0, int second = 0, int millisecond = 0)
        {
            return DateInstance.UTC(year, month, day, hour, minute, second, millisecond);
        }

        /// <summary>
        /// Implements Date.UTC: the arguments are converted to numbers in order; a missing year
        /// gives NaN, a missing month 0.
        /// </summary>
        [JSInternalFunction(Name = "UTC", Length = 7)]
        internal static double UTCJS(params object[] args)
        {
            var components = ToComponents(args);
            if (args.Length < 2)
                components[1] = 0;
            return DateInstance.FromComponents(components, local: false);
        }

        /// <summary>
        /// Parses a string representation of a date, and returns the number of milliseconds since
        /// January 1, 1970, 00:00:00 UTC.
        /// </summary>
        /// <param name="dateStr"> A string representing a date, expressed in RFC 1123 format. </param>
        [JSInternalFunction(Name = "parse")]
        public static double Parse(string dateStr)
        {
            return DateInstance.Parse(dateStr);
        }
    }
}
