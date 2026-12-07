using System;
using System.Globalization;

namespace Jurassic.Library
{
    /// <summary>
    /// The prototype for the Date object.
    /// </summary>
    public partial class DateInstance : ObjectInstance
    {
        /// <summary>
        /// The time value: the number of milliseconds since January 1, 1970, 00:00:00 UTC, or NaN
        /// if the date is invalid.  It is always an integer between -8.64e15 and 8.64e15
        /// (TimeClip), so dates outside the range of .NET's DateTime are supported.
        /// </summary>
        private double time;



        //     INITIALIZATION
        //_________________________________________________________________________________________

        /// <summary>
        /// Creates a new Date instance and initializes it to the current time.
        /// </summary>
        /// <param name="prototype"> The next object in the prototype chain. </param>
        public DateInstance(ObjectInstance prototype)
            : this(prototype, GetNow(), clipped: true)
        {
        }

        /// <summary>
        /// Creates a new Date instance from the given date value.
        /// </summary>
        /// <param name="prototype"> The next object in the prototype chain. </param>
        /// <param name="value"> The number of milliseconds since January 1, 1970, 00:00:00 UTC. </param>
        public DateInstance(ObjectInstance prototype, double value)
            : this(prototype, TimeClip(value), clipped: true)
        {
        }

        /// <summary>
        /// Creates a new Date instance from the given date string.
        /// </summary>
        /// <param name="prototype"> The next object in the prototype chain. </param>
        /// <param name="dateStr"> A string representing a date, expressed in RFC 1123 format. </param>
        public DateInstance(ObjectInstance prototype, string dateStr)
            : this(prototype, DateParser.Parse(dateStr), clipped: true)
        {
        }

        /// <summary>
        /// Creates a new Date instance from various date components, expressed in local time.
        /// </summary>
        /// <param name="prototype"> The next object in the prototype chain. </param>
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
        public DateInstance(ObjectInstance prototype, int year, int month, int day = 1, int hour = 0,
            int minute = 0, int second = 0, int millisecond = 0)
            : this(prototype, FromComponents(new double[] { year, month, day, hour, minute, second, millisecond }, local: true), clipped: true)
        {
        }

        /// <summary>
        /// Creates a new Date instance from a time value that TimeClip has already been applied to.
        /// </summary>
        /// <param name="prototype"> The next object in the prototype chain. </param>
        /// <param name="timeValue"> The time value. </param>
        /// <param name="clipped"> Distinguishes this constructor from the public one. </param>
        private DateInstance(ObjectInstance prototype, double timeValue, bool clipped)
            : base(prototype)
        {
            this.time = timeValue;
        }

        /// <summary>
        /// Creates the Date prototype object.
        /// </summary>
        /// <param name="engine"> The script environment. </param>
        /// <param name="constructor"> A reference to the constructor that owns the prototype. </param>
        internal static ObjectInstance CreatePrototype(ScriptEngine engine, DateConstructor constructor)
        {
            var result = engine.Object.Construct();
            var properties = GetDeclarativeProperties(engine);
            properties.Add(new PropertyNameAndValue("constructor", constructor, PropertyAttributes.NonEnumerable));
            result.InitializeProperties(properties);

            // Date.prototype[Symbol.toPrimitive] is not writable.
            var toPrimitive = result.GetOwnPropertyDescriptor(Symbol.ToPrimitive);
            result.DefineProperty(Symbol.ToPrimitive, new PropertyDescriptor(toPrimitive.Value, PropertyAttributes.Configurable), throwOnError: true);

            // Annex B: toGMTString is the same function object as toUTCString.
            result.DefineProperty("toGMTString", new PropertyDescriptor(result["toUTCString"], PropertyAttributes.NonEnumerable), throwOnError: true);
            return result;
        }



        //     .NET ACCESSOR PROPERTIES
        //_________________________________________________________________________________________

        /// <summary>
        /// Gets the date represented by this object in standard .NET DateTime format, in local
        /// time.  Returns <c>DateTime.MinValue</c> if the date is invalid or outside the range of
        /// DateTime (years 1 to 9999).
        /// </summary>
        public DateTime Value
        {
            get
            {
                if (double.IsNaN(this.time) || this.time < MinDateTimeMilliseconds || this.time > MaxDateTimeMilliseconds)
                    return DateTime.MinValue;
                return ToDateTime(this.time, DateTimeKind.Utc).ToLocalTime();
            }
        }

        /// <summary>
        /// Gets the date represented by this object as the number of milliseconds elapsed since
        /// January 1, 1970, 00:00:00 UTC.
        /// </summary>
        public double ValueInMilliseconds
        {
            get { return this.time; }
        }

        /// <summary>
        /// Gets a value indicating whether the date instance is valid.  A date can be invalid if
        /// NaN is passed to any of the constructor parameters.
        /// </summary>
        public bool IsValid
        {
            get { return !double.IsNaN(this.time); }
        }



        //     JAVASCRIPT FUNCTIONS
        //_________________________________________________________________________________________


        /// <summary>
        /// Returns the year component of this date, according to local time.
        /// </summary>
        /// <returns> The year component of this date, according to local time. </returns>
        [JSInternalFunction(Name = "getFullYear")]
        public double GetFullYear()
        {
            return GetDateComponent(DateComponent.Year, DateTimeKind.Local);
        }

        /// <summary>
        /// Returns the year component of this date as an offset from 1900, according to local time.
        /// </summary>
        /// <returns> The year component of this date as an offset from 1900, according to local time. </returns>
        [JSInternalFunction(Deprecated = true, Name = "getYear")]
        public double GetYear()
        {
            return GetDateComponent(DateComponent.Year, DateTimeKind.Local) - 1900;
        }

        /// <summary>
        /// Returns the month component of this date, according to local time.
        /// </summary>
        /// <returns> The month component (0-11) of this date, according to local time. </returns>
        [JSInternalFunction(Name = "getMonth")]
        public double GetMonth()
        {
            return GetDateComponent(DateComponent.Month, DateTimeKind.Local);
        }

        /// <summary>
        /// Returns the day of the month component of this date, according to local time.
        /// </summary>
        /// <returns> The day of the month component (1-31) of this date, according to local time. </returns>
        [JSInternalFunction(Name = "getDate")]
        public double GetDate()
        {
            return GetDateComponent(DateComponent.Day, DateTimeKind.Local);
        }

        /// <summary>
        /// Returns the day of the week component of this date, according to local time.
        /// </summary>
        /// <returns> The day of the week component (0-6) of this date, according to local time. </returns>
        [JSInternalFunction(Name = "getDay")]
        public double GetDay()
        {
            return GetDateComponent(DateComponent.DayOfWeek, DateTimeKind.Local);
        }

        /// <summary>
        /// Returns the hour component of this date, according to local time.
        /// </summary>
        /// <returns> The hour component (0-23) of this date, according to local time. </returns>
        [JSInternalFunction(Name = "getHours")]
        public double GetHours()
        {
            return GetDateComponent(DateComponent.Hour, DateTimeKind.Local);
        }

        /// <summary>
        /// Returns the minute component of this date, according to local time.
        /// </summary>
        /// <returns> The minute component (0-59) of this date, according to local time. </returns>
        [JSInternalFunction(Name = "getMinutes")]
        public double GetMinutes()
        {
            return GetDateComponent(DateComponent.Minute, DateTimeKind.Local);
        }

        /// <summary>
        /// Returns the seconds component of this date, according to local time.
        /// </summary>
        /// <returns> The seconds component (0-59) of this date, according to local time. </returns>
        [JSInternalFunction(Name = "getSeconds")]
        public double GetSeconds()
        {
            return GetDateComponent(DateComponent.Second, DateTimeKind.Local);
        }

        /// <summary>
        /// Returns the millisecond component of this date, according to local time.
        /// </summary>
        /// <returns> The millisecond component (0-999) of this date, according to local time. </returns>
        [JSInternalFunction(Name = "getMilliseconds")]
        public double GetMilliseconds()
        {
            return GetDateComponent(DateComponent.Millisecond, DateTimeKind.Local);
        }

        /// <summary>
        /// Returns the number of milliseconds since January 1, 1970, 00:00:00 UTC.
        /// </summary>
        /// <returns> The number of milliseconds since January 1, 1970, 00:00:00 UTC. </returns>
        [JSInternalFunction(Name = "getTime")]
        public double GetTime()
        {
            return this.ValueInMilliseconds;
        }

        /// <summary>
        /// Returns the time-zone offset in minutes for the current locale.
        /// </summary>
        /// <returns> The time-zone offset in minutes for the current locale. </returns>
        [JSInternalFunction(Name = "getTimezoneOffset")]
        public double GetTimezoneOffset()
        {
            if (double.IsNaN(this.time))
                return double.NaN;
            return (this.time - LocalTime(this.time)) / MsPerMinute;
        }

        /// <summary>
        /// Returns the year component of this date, according to universal time.
        /// </summary>
        /// <returns> The year component of this date, according to universal time. </returns>
        [JSInternalFunction(Name = "getUTCFullYear")]
        public double GetUTCFullYear()
        {
            return GetDateComponent(DateComponent.Year, DateTimeKind.Utc);
        }

        /// <summary>
        /// Returns the month component of this date, according to universal time.
        /// </summary>
        /// <returns> The month component (0-11) of this date, according to universal time. </returns>
        [JSInternalFunction(Name = "getUTCMonth")]
        public double GetUTCMonth()
        {
            return GetDateComponent(DateComponent.Month, DateTimeKind.Utc);
        }

        /// <summary>
        /// Returns the day of the month component of this date, according to universal time.
        /// </summary>
        /// <returns> The day of the month component (1-31) of this date, according to universal time. </returns>
        [JSInternalFunction(Name = "getUTCDate")]
        public double GetUTCDate()
        {
            return GetDateComponent(DateComponent.Day, DateTimeKind.Utc);
        }

        /// <summary>
        /// Returns the day of the week component of this date, according to universal time.
        /// </summary>
        /// <returns> The day of the week component (0-6) of this date, according to universal time. </returns>
        [JSInternalFunction(Name = "getUTCDay")]
        public double GetUTCDay()
        {
            return GetDateComponent(DateComponent.DayOfWeek, DateTimeKind.Utc);
        }

        /// <summary>
        /// Returns the hour component of this date, according to universal time.
        /// </summary>
        /// <returns> The hour component (0-23) of this date, according to universal time. </returns>
        [JSInternalFunction(Name = "getUTCHours")]
        public double GetUTCHours()
        {
            return GetDateComponent(DateComponent.Hour, DateTimeKind.Utc);
        }

        /// <summary>
        /// Returns the minute component of this date, according to universal time.
        /// </summary>
        /// <returns> The minute component (0-59) of this date, according to universal time. </returns>
        [JSInternalFunction(Name = "getUTCMinutes")]
        public double GetUTCMinutes()
        {
            return GetDateComponent(DateComponent.Minute, DateTimeKind.Utc);
        }

        /// <summary>
        /// Returns the seconds component of this date, according to universal time.
        /// </summary>
        /// <returns> The seconds component (0-59) of this date, according to universal time. </returns>
        [JSInternalFunction(Name = "getUTCSeconds")]
        public double GetUTCSeconds()
        {
            return GetDateComponent(DateComponent.Second, DateTimeKind.Utc);
        }

        /// <summary>
        /// Returns the millisecond component of this date, according to universal time.
        /// </summary>
        /// <returns> The millisecond component (0-999) of this date, according to universal time. </returns>
        [JSInternalFunction(Name = "getUTCMilliseconds")]
        public double GetUTCMilliseconds()
        {
            return GetDateComponent(DateComponent.Millisecond, DateTimeKind.Utc);
        }

        /// <summary>
        /// Sets the full year (4 digits for 4-digit years) of this date, according to local time.
        /// </summary>
        /// <param name="year"> The 4 digit year. </param>
        /// <returns> The number of milliseconds elapsed since January 1, 1970, 00:00:00 UTC for
        /// the new date. </returns>
        public double SetFullYear(double year)
        {
            return SetDateComponents(DateComponent.Year, DateTimeKind.Local, year);
        }

        /// <summary>
        /// Sets the full year (4 digits for 4-digit years) of this date, according to local time.
        /// </summary>
        /// <param name="year"> The 4 digit year. </param>
        /// <param name="month"> The month (0-11). </param>
        /// <returns> The number of milliseconds elapsed since January 1, 1970, 00:00:00 UTC for
        /// the new date. </returns>
        public double SetFullYear(double year, double month)
        {
            return SetDateComponents(DateComponent.Year, DateTimeKind.Local, year, month);
        }

        /// <summary>
        /// Sets the full year (4 digits for 4-digit years) of this date, according to local time.
        /// </summary>
        /// <param name="year"> The 4 digit year. </param>
        /// <param name="month"> The month (0-11). </param>
        /// <param name="day"> The day of the month (1-31). </param>
        /// <returns> The number of milliseconds elapsed since January 1, 1970, 00:00:00 UTC for
        /// the new date. </returns>
        public double SetFullYear(double year, double month, double day)
        {
            return SetDateComponents(DateComponent.Year, DateTimeKind.Local, year, month, day);
        }

        /// <summary>
        /// Sets the month of this date, according to local time.
        /// </summary>
        /// <param name="month"> The month (0-11). </param>
        /// <returns> The number of milliseconds elapsed since January 1, 1970, 00:00:00 UTC for
        /// the new date. </returns>
        public double SetMonth(double month)
        {
            return SetDateComponents(DateComponent.Month, DateTimeKind.Local, month);
        }

        /// <summary>
        /// Sets the month of this date, according to local time.
        /// </summary>
        /// <param name="month"> The month (0-11). </param>
        /// <param name="day"> The day of the month (1-31). </param>
        /// <returns> The number of milliseconds elapsed since January 1, 1970, 00:00:00 UTC for
        /// the new date. </returns>
        public double SetMonth(double month, double day)
        {
            return SetDateComponents(DateComponent.Month, DateTimeKind.Local, month, day);
        }

        /// <summary>
        /// Sets the day of this date, according to local time.
        /// </summary>
        /// <param name="day"> The day of the month (1-31). </param>
        /// <returns> The number of milliseconds elapsed since January 1, 1970, 00:00:00 UTC for
        /// the new date. </returns>
        public double SetDate(double day)
        {
            return SetDateComponents(DateComponent.Day, DateTimeKind.Local, day);
        }

        /// <summary>
        /// Sets the hours component of this date, according to local time.
        /// </summary>
        /// <param name="hour"> The number of hours since midnight (0-23). </param>
        /// <returns> The number of milliseconds elapsed since January 1, 1970, 00:00:00 UTC for
        /// the new date. </returns>
        public double SetHours(double hour)
        {
            return SetDateComponents(DateComponent.Hour, DateTimeKind.Local, hour);
        }

        /// <summary>
        /// Sets the hours component of this date, according to local time.
        /// </summary>
        /// <param name="hour"> The number of hours since midnight (0-23). </param>
        /// <param name="minute"> The number of minutes since the hour (0-59). </param>
        /// <returns> The number of milliseconds elapsed since January 1, 1970, 00:00:00 UTC for
        /// the new date. </returns>
        public double SetHours(double hour, double minute)
        {
            return SetDateComponents(DateComponent.Hour, DateTimeKind.Local, hour, minute);
        }

        /// <summary>
        /// Sets the hours component of this date, according to local time.
        /// </summary>
        /// <param name="hour"> The number of hours since midnight (0-23). </param>
        /// <param name="minute"> The number of minutes since the hour (0-59). </param>
        /// <param name="second"> The number of seconds since the minute (0-59). </param>
        /// <returns> The number of milliseconds elapsed since January 1, 1970, 00:00:00 UTC for
        /// the new date. </returns>
        public double SetHours(double hour, double minute, double second)
        {
            return SetDateComponents(DateComponent.Hour, DateTimeKind.Local, hour, minute, second);
        }

        /// <summary>
        /// Sets the hours component of this date, according to local time.
        /// </summary>
        /// <param name="hour"> The number of hours since midnight (0-23). </param>
        /// <param name="minute"> The number of minutes since the hour (0-59). </param>
        /// <param name="second"> The number of seconds since the minute (0-59). </param>
        /// <param name="millisecond"> The number of milliseconds since the second (0-999). </param>
        /// <returns> The number of milliseconds elapsed since January 1, 1970, 00:00:00 UTC for
        /// the new date. </returns>
        public double SetHours(double hour, double minute, double second, double millisecond)
        {
            return SetDateComponents(DateComponent.Hour, DateTimeKind.Local, hour, minute, second, millisecond);
        }

        /// <summary>
        /// Sets the minutes component of this date, according to local time.
        /// </summary>
        /// <param name="minute"> The number of minutes since the hour (0-59). </param>
        /// <returns> The number of milliseconds elapsed since January 1, 1970, 00:00:00 UTC for
        /// the new date. </returns>
        public double SetMinutes(double minute)
        {
            return SetDateComponents(DateComponent.Minute, DateTimeKind.Local, minute);
        }

        /// <summary>
        /// Sets the minutes component of this date, according to local time.
        /// </summary>
        /// <param name="minute"> The number of minutes since the hour (0-59). </param>
        /// <param name="second"> The number of seconds since the minute (0-59). </param>
        /// <returns> The number of milliseconds elapsed since January 1, 1970, 00:00:00 UTC for
        /// the new date. </returns>
        public double SetMinutes(double minute, double second)
        {
            return SetDateComponents(DateComponent.Minute, DateTimeKind.Local, minute, second);
        }

        /// <summary>
        /// Sets the minutes component of this date, according to local time.
        /// </summary>
        /// <param name="minute"> The number of minutes since the hour (0-59). </param>
        /// <param name="second"> The number of seconds since the minute (0-59). </param>
        /// <param name="millisecond"> The number of milliseconds since the second (0-999). </param>
        /// <returns> The number of milliseconds elapsed since January 1, 1970, 00:00:00 UTC for
        /// the new date. </returns>
        public double SetMinutes(double minute, double second, double millisecond)
        {
            return SetDateComponents(DateComponent.Minute, DateTimeKind.Local, minute, second, millisecond);
        }

        /// <summary>
        /// Sets the seconds component of this date, according to local time.
        /// </summary>
        /// <param name="second"> The number of seconds since the minute (0-59). </param>
        /// <returns> The number of milliseconds elapsed since January 1, 1970, 00:00:00 UTC for
        /// the new date. </returns>
        public double SetSeconds(double second)
        {
            return SetDateComponents(DateComponent.Second, DateTimeKind.Local, second);
        }

        /// <summary>
        /// Sets the seconds component of this date, according to local time.
        /// </summary>
        /// <param name="second"> The number of seconds since the minute (0-59). </param>
        /// <param name="millisecond"> The number of milliseconds since the second (0-999). </param>
        /// <returns> The number of milliseconds elapsed since January 1, 1970, 00:00:00 UTC for
        /// the new date. </returns>
        public double SetSeconds(double second, double millisecond)
        {
            return SetDateComponents(DateComponent.Second, DateTimeKind.Local, second, millisecond);
        }

        /// <summary>
        /// Sets the milliseconds component of this date, according to local time.
        /// </summary>
        /// <param name="millisecond"> The number of milliseconds since the second (0-999). </param>
        /// <returns> The number of milliseconds elapsed since January 1, 1970, 00:00:00 UTC for
        /// the new date. </returns>
        public double SetMilliseconds(double millisecond)
        {
            return SetDateComponents(DateComponent.Millisecond, DateTimeKind.Local, millisecond);
        }

        /// <summary>
        /// Sets the full year (4 digits for 4-digit years) of this date, according to universal time.
        /// </summary>
        /// <param name="year"> The 4 digit year. </param>
        /// <returns> The number of milliseconds elapsed since January 1, 1970, 00:00:00 UTC for
        /// the new date. </returns>
        public double SetUTCFullYear(double year)
        {
            return SetDateComponents(DateComponent.Year, DateTimeKind.Utc, year);
        }

        /// <summary>
        /// Sets the full year (4 digits for 4-digit years) of this date, according to universal time.
        /// </summary>
        /// <param name="year"> The 4 digit year. </param>
        /// <param name="month"> The month (0-11). </param>
        /// <returns> The number of milliseconds elapsed since January 1, 1970, 00:00:00 UTC for
        /// the new date. </returns>
        public double SetUTCFullYear(double year, double month)
        {
            return SetDateComponents(DateComponent.Year, DateTimeKind.Utc, year, month);
        }

        /// <summary>
        /// Sets the full year (4 digits for 4-digit years) of this date, according to universal time.
        /// </summary>
        /// <param name="year"> The 4 digit year. </param>
        /// <param name="month"> The month (0-11). </param>
        /// <param name="day"> The day of the month (1-31). </param>
        /// <returns> The number of milliseconds elapsed since January 1, 1970, 00:00:00 UTC for
        /// the new date. </returns>
        public double SetUTCFullYear(double year, double month, double day)
        {
            return SetDateComponents(DateComponent.Year, DateTimeKind.Utc, year, month, day);
        }

        /// <summary>
        /// Sets the month of this date, according to universal time.
        /// </summary>
        /// <param name="month"> The month (0-11). </param>
        /// <returns> The number of milliseconds elapsed since January 1, 1970, 00:00:00 UTC for
        /// the new date. </returns>
        public double SetUTCMonth(double month)
        {
            return SetDateComponents(DateComponent.Month, DateTimeKind.Utc, month);
        }

        /// <summary>
        /// Sets the month of this date, according to universal time.
        /// </summary>
        /// <param name="month"> The month (0-11). </param>
        /// <param name="day"> The day of the month (1-31). </param>
        /// <returns> The number of milliseconds elapsed since January 1, 1970, 00:00:00 UTC for
        /// the new date. </returns>
        public double SetUTCMonth(double month, double day)
        {
            return SetDateComponents(DateComponent.Month, DateTimeKind.Utc, month, day);
        }

        /// <summary>
        /// Sets the day of this date, according to universal time.
        /// </summary>
        /// <param name="day"> The day of the month (1-31). </param>
        /// <returns> The number of milliseconds elapsed since January 1, 1970, 00:00:00 UTC for
        /// the new date. </returns>
        public double SetUTCDate(double day)
        {
            return SetDateComponents(DateComponent.Day, DateTimeKind.Utc, day);
        }

        /// <summary>
        /// Sets the hours component of this date, according to universal time.
        /// </summary>
        /// <param name="hour"> The number of hours since midnight (0-23). </param>
        /// <returns> The number of milliseconds elapsed since January 1, 1970, 00:00:00 UTC for
        /// the new date. </returns>
        public double SetUTCHours(double hour)
        {
            return SetDateComponents(DateComponent.Hour, DateTimeKind.Utc, hour);
        }

        /// <summary>
        /// Sets the hours component of this date, according to universal time.
        /// </summary>
        /// <param name="hour"> The number of hours since midnight (0-23). </param>
        /// <param name="minute"> The number of minutes since the hour (0-59). </param>
        /// <returns> The number of milliseconds elapsed since January 1, 1970, 00:00:00 UTC for
        /// the new date. </returns>
        public double SetUTCHours(double hour, double minute)
        {
            return SetDateComponents(DateComponent.Hour, DateTimeKind.Utc, hour, minute);
        }

        /// <summary>
        /// Sets the hours component of this date, according to universal time.
        /// </summary>
        /// <param name="hour"> The number of hours since midnight (0-23). </param>
        /// <param name="minute"> The number of minutes since the hour (0-59). </param>
        /// <param name="second"> The number of seconds since the minute (0-59). </param>
        /// <returns> The number of milliseconds elapsed since January 1, 1970, 00:00:00 UTC for
        /// the new date. </returns>
        public double SetUTCHours(double hour, double minute, double second)
        {
            return SetDateComponents(DateComponent.Hour, DateTimeKind.Utc, hour, minute, second);
        }

        /// <summary>
        /// Sets the hours component of this date, according to universal time.
        /// </summary>
        /// <param name="hour"> The number of hours since midnight (0-23). </param>
        /// <param name="minute"> The number of minutes since the hour (0-59). </param>
        /// <param name="second"> The number of seconds since the minute (0-59). </param>
        /// <param name="millisecond"> The number of milliseconds since the second (0-999). </param>
        /// <returns> The number of milliseconds elapsed since January 1, 1970, 00:00:00 UTC for
        /// the new date. </returns>
        public double SetUTCHours(double hour, double minute, double second, double millisecond)
        {
            return SetDateComponents(DateComponent.Hour, DateTimeKind.Utc, hour, minute, second, millisecond);
        }

        /// <summary>
        /// Sets the minutes component of this date, according to universal time.
        /// </summary>
        /// <param name="minute"> The number of minutes since the hour (0-59). </param>
        /// <returns> The number of milliseconds elapsed since January 1, 1970, 00:00:00 UTC for
        /// the new date. </returns>
        public double SetUTCMinutes(double minute)
        {
            return SetDateComponents(DateComponent.Minute, DateTimeKind.Utc, minute);
        }

        /// <summary>
        /// Sets the minutes component of this date, according to universal time.
        /// </summary>
        /// <param name="minute"> The number of minutes since the hour (0-59). </param>
        /// <param name="second"> The number of seconds since the minute (0-59). </param>
        /// <returns> The number of milliseconds elapsed since January 1, 1970, 00:00:00 UTC for
        /// the new date. </returns>
        public double SetUTCMinutes(double minute, double second)
        {
            return SetDateComponents(DateComponent.Minute, DateTimeKind.Utc, minute, second);
        }

        /// <summary>
        /// Sets the minutes component of this date, according to universal time.
        /// </summary>
        /// <param name="minute"> The number of minutes since the hour (0-59). </param>
        /// <param name="second"> The number of seconds since the minute (0-59). </param>
        /// <param name="millisecond"> The number of milliseconds since the second (0-999). </param>
        /// <returns> The number of milliseconds elapsed since January 1, 1970, 00:00:00 UTC for
        /// the new date. </returns>
        public double SetUTCMinutes(double minute, double second, double millisecond)
        {
            return SetDateComponents(DateComponent.Minute, DateTimeKind.Utc, minute, second, millisecond);
        }

        /// <summary>
        /// Sets the seconds component of this date, according to universal time.
        /// </summary>
        /// <param name="second"> The number of seconds since the minute (0-59). </param>
        /// <returns> The number of milliseconds elapsed since January 1, 1970, 00:00:00 UTC for
        /// the new date. </returns>
        public double SetUTCSeconds(double second)
        {
            return SetDateComponents(DateComponent.Second, DateTimeKind.Utc, second);
        }

        /// <summary>
        /// Sets the seconds component of this date, according to universal time.
        /// </summary>
        /// <param name="second"> The number of seconds since the minute (0-59). </param>
        /// <param name="millisecond"> The number of milliseconds since the second (0-999). </param>
        /// <returns> The number of milliseconds elapsed since January 1, 1970, 00:00:00 UTC for
        /// the new date. </returns>
        public double SetUTCSeconds(double second, double millisecond)
        {
            return SetDateComponents(DateComponent.Second, DateTimeKind.Utc, second, millisecond);
        }

        /// <summary>
        /// Sets the milliseconds component of this date, according to universal time.
        /// </summary>
        /// <param name="millisecond"> The number of milliseconds since the second (0-999). </param>
        /// <returns> The number of milliseconds elapsed since January 1, 1970, 00:00:00 UTC for
        /// the new date. </returns>
        public double SetUTCMilliseconds(double millisecond)
        {
            return SetDateComponents(DateComponent.Millisecond, DateTimeKind.Utc, millisecond);
        }

        //     JAVASCRIPT SETTERS
        //_________________________________________________________________________________________

        // The JavaScript setters read the date value before the arguments are converted to
        // numbers (which can run user code), and only convert the arguments that are present.

        [JSInternalFunction(Name = "setFullYear", Flags = JSFunctionFlags.MutatesThisObject, Length = 3)]
        private double SetFullYearJS(params object[] args)
        {
            return SetDateComponents(DateComponent.Year, DateTimeKind.Local, 3, args);
        }

        [JSInternalFunction(Name = "setMonth", Flags = JSFunctionFlags.MutatesThisObject, Length = 2)]
        private double SetMonthJS(params object[] args)
        {
            return SetDateComponents(DateComponent.Month, DateTimeKind.Local, 2, args);
        }

        [JSInternalFunction(Name = "setDate", Flags = JSFunctionFlags.MutatesThisObject, Length = 1)]
        private double SetDateJS(params object[] args)
        {
            return SetDateComponents(DateComponent.Day, DateTimeKind.Local, 1, args);
        }

        [JSInternalFunction(Name = "setHours", Flags = JSFunctionFlags.MutatesThisObject, Length = 4)]
        private double SetHoursJS(params object[] args)
        {
            return SetDateComponents(DateComponent.Hour, DateTimeKind.Local, 4, args);
        }

        [JSInternalFunction(Name = "setMinutes", Flags = JSFunctionFlags.MutatesThisObject, Length = 3)]
        private double SetMinutesJS(params object[] args)
        {
            return SetDateComponents(DateComponent.Minute, DateTimeKind.Local, 3, args);
        }

        [JSInternalFunction(Name = "setSeconds", Flags = JSFunctionFlags.MutatesThisObject, Length = 2)]
        private double SetSecondsJS(params object[] args)
        {
            return SetDateComponents(DateComponent.Second, DateTimeKind.Local, 2, args);
        }

        [JSInternalFunction(Name = "setMilliseconds", Flags = JSFunctionFlags.MutatesThisObject, Length = 1)]
        private double SetMillisecondsJS(params object[] args)
        {
            return SetDateComponents(DateComponent.Millisecond, DateTimeKind.Local, 1, args);
        }

        [JSInternalFunction(Name = "setUTCFullYear", Flags = JSFunctionFlags.MutatesThisObject, Length = 3)]
        private double SetUTCFullYearJS(params object[] args)
        {
            return SetDateComponents(DateComponent.Year, DateTimeKind.Utc, 3, args);
        }

        [JSInternalFunction(Name = "setUTCMonth", Flags = JSFunctionFlags.MutatesThisObject, Length = 2)]
        private double SetUTCMonthJS(params object[] args)
        {
            return SetDateComponents(DateComponent.Month, DateTimeKind.Utc, 2, args);
        }

        [JSInternalFunction(Name = "setUTCDate", Flags = JSFunctionFlags.MutatesThisObject, Length = 1)]
        private double SetUTCDateJS(params object[] args)
        {
            return SetDateComponents(DateComponent.Day, DateTimeKind.Utc, 1, args);
        }

        [JSInternalFunction(Name = "setUTCHours", Flags = JSFunctionFlags.MutatesThisObject, Length = 4)]
        private double SetUTCHoursJS(params object[] args)
        {
            return SetDateComponents(DateComponent.Hour, DateTimeKind.Utc, 4, args);
        }

        [JSInternalFunction(Name = "setUTCMinutes", Flags = JSFunctionFlags.MutatesThisObject, Length = 3)]
        private double SetUTCMinutesJS(params object[] args)
        {
            return SetDateComponents(DateComponent.Minute, DateTimeKind.Utc, 3, args);
        }

        [JSInternalFunction(Name = "setUTCSeconds", Flags = JSFunctionFlags.MutatesThisObject, Length = 2)]
        private double SetUTCSecondsJS(params object[] args)
        {
            return SetDateComponents(DateComponent.Second, DateTimeKind.Utc, 2, args);
        }

        [JSInternalFunction(Name = "setUTCMilliseconds", Flags = JSFunctionFlags.MutatesThisObject, Length = 1)]
        private double SetUTCMillisecondsJS(params object[] args)
        {
            return SetDateComponents(DateComponent.Millisecond, DateTimeKind.Utc, 1, args);
        }

        [JSInternalFunction(Deprecated = true, Name = "setYear", Flags = JSFunctionFlags.MutatesThisObject, Length = 1)]
        private double SetYearJS(object year)
        {
            var dateValue = this.time;
            double y = TypeConverter.ToNumber(year);
            this.time = dateValue;
            return SetYear(y);
        }

        /// <summary>
        /// Converts the present arguments to numbers, then sets the date components starting
        /// with <paramref name="firstComponent"/> using the date value read before the conversion.
        /// </summary>
        private double SetDateComponents(DateComponent firstComponent, DateTimeKind localOrUniversal, int maxCount, object[] args)
        {
            var dateValue = this.time;
            int count = Math.Max(1, Math.Min(args.Length, maxCount));
            var componentValues = new double[count];
            for (int i = 0; i < count; i++)
                componentValues[i] = TypeConverter.ToNumber(i < args.Length ? args[i] : Undefined.Value);
            if (double.IsNaN(dateValue) && firstComponent != DateComponent.Year)
                return double.NaN;
            this.time = dateValue;
            return SetDateComponents(firstComponent, localOrUniversal, componentValues);
        }


        /// <summary>
        /// Sets the date and time value of ths date.
        /// </summary>
        /// <param name="millisecond"> The number of milliseconds since January 1, 1970, 00:00:00 UTC. </param>
        /// <returns> The number of milliseconds elapsed since January 1, 1970, 00:00:00 UTC for
        /// the new date. </returns>
        [JSInternalFunction(Name = "setTime", Flags = JSFunctionFlags.MutatesThisObject)]
        public double SetTime(double millisecond)
        {
            this.time = TimeClip(millisecond);
            return this.time;
        }

        /// <summary>
        /// Returns the date as a string.
        /// </summary>
        /// <returns> The date as a string. </returns>
        [JSInternalFunction(Name = "toDateString")]
        public string ToDateString()
        {
            if (double.IsNaN(this.time))
                return "Invalid Date";
            return DateString(LocalTime(this.time));
        }

        /// <summary>
        /// Returns the date as a string using GMT (Greenwich Mean Time).  In JavaScript,
        /// Date.prototype.toGMTString is the same function as Date.prototype.toUTCString.
        /// </summary>
        /// <returns> The date as a string. </returns>
        public string ToGMTString()
        {
            return ToUTCString();
        }

        /// <summary>
        /// Returns the date as a string in the simplified ISO 8601 format, in UTC.
        /// </summary>
        /// <returns> The date as a string. </returns>
        [JSInternalFunction(Name = "toISOString")]
        public string ToISOString()
        {
            double t = this.time;
            if (double.IsNaN(t))
                throw new JavaScriptException(ErrorType.RangeError, "The date is invalid");
            GetYearMonthDate(t, out double year, out int month, out double date);
            string yearString = year >= 0 && year <= 9999
                ? year.ToString("0000", CultureInfo.InvariantCulture)
                : (year < 0 ? "-" : "+") + Math.Abs(year).ToString("000000", CultureInfo.InvariantCulture);
            double timeWithinDay = TimeWithinDay(t);
            return string.Format(CultureInfo.InvariantCulture, "{0}-{1:00}-{2:00}T{3:00}:{4:00}:{5:00}.{6:000}Z",
                yearString, month + 1, date, HourFromTime(timeWithinDay), MinFromTime(timeWithinDay),
                SecFromTime(timeWithinDay), MsFromTime(timeWithinDay));
        }

        /// <summary>
        /// Used by the JSON.stringify to transform objects prior to serialization.
        /// </summary>
        /// <param name="thisObject"> The object that is being operated on. </param>
        /// <param name="key"> Unused. </param>
        /// <returns> The date as a serializable string. </returns>
        [JSInternalFunction(Name = "toJSON", Flags = JSFunctionFlags.HasThisObject)]
        public static object ToJSON(ObjectInstance thisObject, string key)
        {
            var number = TypeConverter.ToPrimitive(thisObject, PrimitiveTypeHint.Number);
            if (number is double && (double.IsInfinity((double)number) || double.IsNaN((double)number)))
                return Null.Value;
            return thisObject.CallMemberFunction("toISOString");
        }

        /// <summary>
        /// Returns the date as a string using the current locale settings.
        /// </summary>
        /// <returns></returns>
        [JSInternalFunction(Name = "toLocaleDateString")]
        public string ToLocaleDateString()
        {
            if (double.IsNaN(this.time))
                return "Invalid Date";
            if (!TryGetLocalDateTime(out var dateTime))
                return ToDateString();
            return dateTime.ToString("D", System.Globalization.DateTimeFormatInfo.CurrentInfo);
        }

        /// <summary>
        /// Returns the date and time as a string using the current locale settings.
        /// </summary>
        /// <returns></returns>
        [JSInternalFunction(Name = "toLocaleString")]
        public new string ToLocaleString()
        {
            if (double.IsNaN(this.time))
                return "Invalid Date";
            if (!TryGetLocalDateTime(out var dateTime))
                return ToString(this);
            return dateTime.ToString("F", System.Globalization.DateTimeFormatInfo.CurrentInfo);
        }

        /// <summary>
        /// Returns the time as a string using the current locale settings.
        /// </summary>
        /// <returns></returns>
        [JSInternalFunction(Name = "toLocaleTimeString")]
        public string ToLocaleTimeString()
        {
            if (double.IsNaN(this.time))
                return "Invalid Date";
            if (!TryGetLocalDateTime(out var dateTime))
                return ToTimeString();
            return dateTime.ToString("T", System.Globalization.DateTimeFormatInfo.CurrentInfo);
        }

        /// <summary>
        /// Returns a string representing the date and time.
        /// </summary>
        /// <param name="thisRef"> The object that is being operated on. </param>
        /// <returns> A string representing the date and time. </returns>
        [JSInternalFunction(Name = "toString", Flags = JSFunctionFlags.HasThisObject)]
        public static string ToString(object thisRef)
        {
            // As of ES2018, the this value must be a Date.
            if ((thisRef is DateInstance) == false)
                throw new JavaScriptException(ErrorType.TypeError, "Date.prototype.toString called on an object that is not a Date.");

            double t = ((DateInstance)thisRef).time;
            if (double.IsNaN(t))
                return "Invalid Date";
            double local = LocalTime(t);
            return DateString(local) + " " + TimeString(local) + TimeZoneString(t);
        }

        /// <summary>
        /// Returns the time as a string.
        /// </summary>
        /// <returns></returns>
        [JSInternalFunction(Name = "toTimeString")]
        public string ToTimeString()
        {
            if (double.IsNaN(this.time))
                return "Invalid Date";
            return TimeString(LocalTime(this.time)) + TimeZoneString(this.time);
        }

        /// <summary>
        /// Returns the date as a string using UTC (universal time).
        /// </summary>
        /// <returns></returns>
        [JSInternalFunction(Name = "toUTCString")]
        public string ToUTCString()
        {
            double t = this.time;
            if (double.IsNaN(t))
                return "Invalid Date";
            GetYearMonthDate(t, out double year, out int month, out double date);
            return string.Format(CultureInfo.InvariantCulture, "{0}, {1:00} {2} {3} {4}",
                DayNames[WeekDay(t)], date, MonthNames[month], FormatYear(year), TimeString(t));
        }

        /// <summary>
        /// Returns the primitive value of this object.
        /// </summary>
        /// <returns> The primitive value of this object. </returns>
        [JSInternalFunction(Name = "valueOf")]
        public new double ValueOf()
        {
            return this.ValueInMilliseconds;
        }

        /// <summary>
        /// Returns a primitive value that represents the current object.  Used by the addition and
        /// equality operators.
        /// </summary>
        /// <param name="engine"> The current script environment. </param>
        /// <param name="thisObj"> The object to operate on. </param>
        /// <param name="hint"> Specifies the conversion behaviour.  Must be "default", "string" or "number". </param>
        /// <returns></returns>
        [JSInternalFunction(Name = "@@toPrimitive", IsWritable = false, Flags = JSFunctionFlags.HasEngineParameter | JSFunctionFlags.HasThisObject, RequiredArgumentCount = 1)]
        private static object ToPrimitive(ScriptEngine engine, object thisObj, object hint)
        {
            if (!(thisObj is ObjectInstance obj))
                throw new JavaScriptException(ErrorType.TypeError, "Date.prototype[Symbol.toPrimitive] called on a non-object.");

            // The "default" hint results in a conversion to a string, not a number.
            var hintString = hint is string || hint is ConcatenatedString ? hint.ToString() : null;
            if (hintString == "default" || hintString == "string")
                return obj.GetPrimitiveValuePreES6(PrimitiveTypeHint.String);
            if (hintString == "number")
                return obj.GetPrimitiveValuePreES6(PrimitiveTypeHint.Number);
            throw new JavaScriptException(ErrorType.TypeError, "Invalid type hint.");
        }



        //     STATIC JAVASCRIPT METHODS (FROM DATECONSTRUCTOR)
        //_________________________________________________________________________________________

        /// <summary>
        /// Returns the current date and time as the number of milliseconds elapsed since January 1,
        /// 1970, 00:00:00 UTC.
        /// </summary>
        /// <returns> The current date and time as the number of milliseconds elapsed since January 1,
        /// 1970, 00:00:00 UTC. </returns>
        public static double Now()
        {
            return GetNow();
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
            return FromComponents(new double[] { year, month, day, hour, minute, second, millisecond }, local: false);
        }

        /// <summary>
        /// Parses a string representation of a date, and returns the number of milliseconds since
        /// January 1, 1970, 00:00:00 UTC.
        /// </summary>
        /// <param name="dateStr"> A string representing a date, expressed in RFC 1123 format. </param>
        public static double Parse(string dateStr)
        {
            return DateParser.Parse(dateStr);
        }



        //     PRIVATE IMPLEMENTATION METHODS
        //_________________________________________________________________________________________


        private enum DateComponent
        {
            Year = 0,
            Month = 1,
            Day = 2,
            Hour = 3,
            Minute = 4,
            Second = 5,
            Millisecond = 6,
            DayOfWeek,
        }

        /// <summary>
        /// Gets a single component of this date.
        /// </summary>
        /// <param name="component"> The date component to extract. </param>
        /// <param name="localOrUniversal"> Indicates whether to retrieve the component in local
        /// or universal time. </param>
        /// <returns> The date component value, or <c>NaN</c> if the date is invalid. </returns>
        private double GetDateComponent(DateComponent component, DateTimeKind localOrUniversal)
        {
            double t = this.time;
            if (double.IsNaN(t))
                return double.NaN;
            if (localOrUniversal == DateTimeKind.Local)
                t = LocalTime(t);

            switch (component)
            {
                case DateComponent.Year:
                    return YearFromTime(t);
                case DateComponent.Month:
                    GetYearMonthDate(t, out _, out int month, out _);
                    return month;
                case DateComponent.Day:
                    GetYearMonthDate(t, out _, out _, out double date);
                    return date;
                case DateComponent.DayOfWeek:
                    return WeekDay(t);
                case DateComponent.Hour:
                    return HourFromTime(TimeWithinDay(t));
                case DateComponent.Minute:
                    return MinFromTime(TimeWithinDay(t));
                case DateComponent.Second:
                    return SecFromTime(TimeWithinDay(t));
                case DateComponent.Millisecond:
                    return MsFromTime(TimeWithinDay(t));
                default:
                    throw new ArgumentOutOfRangeException(nameof(component));
            }
        }

        /// <summary>
        /// Sets one or more components of this date.
        /// </summary>
        /// <param name="firstComponent"> The first date component to set. </param>
        /// <param name="localOrUniversal"> Indicates whether to set the component(s) in local
        /// or universal time. </param>
        /// <param name="componentValues"> One or more date component values. </param>
        /// <returns> The number of milliseconds elapsed since January 1, 1970, 00:00:00 UTC for
        /// the new date. </returns>
        private double SetDateComponents(DateComponent firstComponent, DateTimeKind localOrUniversal, params double[] componentValues)
        {
            // An invalid date stays invalid, except that setting the year starts from +0.
            double t = this.time;
            if (double.IsNaN(t))
            {
                if (firstComponent != DateComponent.Year)
                    return double.NaN;
                t = 0;
            }
            else if (localOrUniversal == DateTimeKind.Local)
                t = LocalTime(t);

            // Get the current component values of the date, and overwrite them with the new ones.
            GetYearMonthDate(t, out double year, out int month, out double date);
            double timeWithinDay = TimeWithinDay(t);
            var components = new double[]
            {
                year, month, date,
                HourFromTime(timeWithinDay), MinFromTime(timeWithinDay),
                SecFromTime(timeWithinDay), MsFromTime(timeWithinDay),
            };
            for (int i = 0; i < componentValues.Length; i++)
                components[(int)firstComponent + i] = componentValues[i];

            this.time = FromComponents(components, localOrUniversal == DateTimeKind.Local, mapTwoDigitYear: false);
            return this.time;
        }

        /// <summary>
        /// Sets the year of this date, according to local time (Annex B setYear).
        /// </summary>
        /// <param name="year"> The year.  Numbers from 0 to 99 are years from 1900 to 1999. </param>
        /// <returns> The number of milliseconds elapsed since January 1, 1970, 00:00:00 UTC for
        /// the new date. </returns>
        public double SetYear(double year)
        {
            if (double.IsNaN(year))
            {
                this.time = double.NaN;
                return double.NaN;
            }
            double integer = ToIntegerOrInfinity(year);
            double fullYear = integer >= 0 && integer <= 99 ? 1900 + integer : year;
            double t = double.IsNaN(this.time) ? 0 : LocalTime(this.time);
            GetYearMonthDate(t, out _, out int month, out double date);
            this.time = TimeClip(UtcFromLocal(MakeDate(MakeDay(fullYear, month, date), TimeWithinDay(t))));
            return this.time;
        }



        //     TIME VALUE ALGORITHMS (ECMA-262, 21.4.1)
        //_________________________________________________________________________________________

        private const double MsPerSecond = 1000;
        private const double MsPerMinute = 60000;
        private const double MsPerHour = 3600000;
        private const double MsPerDay = 86400000;
        private const long UnixEpochTicks = 621355968000000000;

        // The range of time values that can be converted to a DateTime, with a margin of two days
        // so that converting to local time cannot overflow.
        private const double MinDateTimeMilliseconds = -62135596800000 + 2 * MsPerDay;
        private const double MaxDateTimeMilliseconds = 253402300799999 - 2 * MsPerDay;

        private static readonly int[] CumulativeDays = { 0, 31, 59, 90, 120, 151, 181, 212, 243, 273, 304, 334, 365 };
        private static readonly string[] DayNames = { "Sun", "Mon", "Tue", "Wed", "Thu", "Fri", "Sat" };
        private static readonly string[] MonthNames = { "Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec" };

        /// <summary>
        /// Converts a value to an integer by truncating it; NaN becomes 0.
        /// </summary>
        private static double ToIntegerOrInfinity(double value)
        {
            if (double.IsNaN(value))
                return 0;
            return Math.Truncate(value) + 0.0;
        }

        private static double Day(double t)
        {
            return Math.Floor(t / MsPerDay);
        }

        private static double TimeWithinDay(double t)
        {
            double result = t % MsPerDay;
            return result < 0 ? result + MsPerDay : result + 0.0;
        }

        private static bool IsLeapYear(double year)
        {
            return year % 4 == 0 && (year % 100 != 0 || year % 400 == 0);
        }

        private static double DayFromYear(double year)
        {
            return 365 * (year - 1970) + Math.Floor((year - 1969) / 4) - Math.Floor((year - 1901) / 100) + Math.Floor((year - 1601) / 400);
        }

        private static double YearFromTime(double t)
        {
            double day = Day(t);
            double year = Math.Floor(day / 365.2425) + 1970;
            while (DayFromYear(year) > day)
                year--;
            while (DayFromYear(year + 1) <= day)
                year++;
            return year;
        }

        /// <summary>
        /// Computes the year, the month (0-11) and the day of the month (1-31) of a time value.
        /// </summary>
        private static void GetYearMonthDate(double t, out double year, out int month, out double date)
        {
            year = YearFromTime(t);
            double dayWithinYear = Day(t) - DayFromYear(year);
            int leap = IsLeapYear(year) ? 1 : 0;
            month = 11;
            for (int m = 0; m < 11; m++)
            {
                if (dayWithinYear < CumulativeDays[m + 1] + (m >= 1 ? leap : 0))
                {
                    month = m;
                    break;
                }
            }
            date = dayWithinYear - CumulativeDays[month] - (month >= 2 ? leap : 0) + 1;
        }

        private static int WeekDay(double t)
        {
            double result = (Day(t) + 4) % 7;
            return (int)(result < 0 ? result + 7 : result);
        }

        private static double HourFromTime(double timeWithinDay)
        {
            return Math.Floor(timeWithinDay / MsPerHour);
        }

        private static double MinFromTime(double timeWithinDay)
        {
            return Math.Floor(timeWithinDay / MsPerMinute) % 60;
        }

        private static double SecFromTime(double timeWithinDay)
        {
            return Math.Floor(timeWithinDay / MsPerSecond) % 60;
        }

        private static double MsFromTime(double timeWithinDay)
        {
            return timeWithinDay % MsPerSecond;
        }

        /// <summary>
        /// Implements MakeTime(hour, min, sec, ms).
        /// </summary>
        internal static double MakeTime(double hour, double minute, double second, double millisecond)
        {
            if (!IsFinite(hour) || !IsFinite(minute) || !IsFinite(second) || !IsFinite(millisecond))
                return double.NaN;
            return ((Math.Truncate(hour) * MsPerHour + Math.Truncate(minute) * MsPerMinute) + Math.Truncate(second) * MsPerSecond) + Math.Truncate(millisecond);
        }

        /// <summary>
        /// Implements MakeDay(year, month, date).
        /// </summary>
        internal static double MakeDay(double year, double month, double date)
        {
            if (!IsFinite(year) || !IsFinite(month) || !IsFinite(date))
                return double.NaN;
            double y = Math.Truncate(year);
            double m = Math.Truncate(month);
            double dt = Math.Truncate(date);
            double ym = y + Math.Floor(m / 12);
            // Years this far away cannot produce a valid time value.
            if (!IsFinite(ym) || Math.Abs(ym) > 1000000)
                return double.NaN;
            int mn = (int)(m % 12);
            if (mn < 0)
                mn += 12;
            double day = DayFromYear(ym) + CumulativeDays[mn] + (mn >= 2 && IsLeapYear(ym) ? 1 : 0);
            return day + dt - 1;
        }

        /// <summary>
        /// Implements MakeDate(day, time).
        /// </summary>
        internal static double MakeDate(double day, double time)
        {
            if (!IsFinite(day) || !IsFinite(time))
                return double.NaN;
            double result = day * MsPerDay + time;
            return IsFinite(result) ? result : double.NaN;
        }

        /// <summary>
        /// Implements TimeClip(time): returns NaN if the time is outside the range of dates,
        /// otherwise the time truncated to an integer.
        /// </summary>
        internal static double TimeClip(double time)
        {
            if (!IsFinite(time) || Math.Abs(time) > 8.64e15)
                return double.NaN;
            return Math.Truncate(time) + 0.0;
        }

        private static bool IsFinite(double value)
        {
            return !double.IsNaN(value) && !double.IsInfinity(value);
        }

        /// <summary>
        /// Computes a time value from the year, month, day, hour, minute, second and millisecond
        /// (the Date constructor and Date.UTC).  Years from 0 to 99 are years from 1900 to 1999.
        /// </summary>
        /// <param name="components"> The seven components; NaN for a missing year or month. </param>
        /// <param name="local"> <c>true</c> if the components are in local time. </param>
        /// <param name="mapTwoDigitYear"> <c>false</c> to use years from 0 to 99 as they are
        /// (the setters). </param>
        /// <returns> The time value, or NaN. </returns>
        internal static double FromComponents(double[] components, bool local, bool mapTwoDigitYear = true)
        {
            double year = components[0];
            if (mapTwoDigitYear && !double.IsNaN(year))
            {
                double integer = ToIntegerOrInfinity(year);
                if (integer >= 0 && integer <= 99)
                    year = 1900 + integer;
            }
            double date = MakeDate(MakeDay(year, components[1], components[2]),
                MakeTime(components[3], components[4], components[5], components[6]));
            return TimeClip(local ? UtcFromLocal(date) : date);
        }

        /// <summary>
        /// Converts a time value to a DateTime, clamping it to the range of DateTime.
        /// </summary>
        private static DateTime ToDateTime(double t, DateTimeKind kind)
        {
            double clamped = Math.Max(MinDateTimeMilliseconds, Math.Min(MaxDateTimeMilliseconds, t));
            return new DateTime(UnixEpochTicks + (long)Math.Floor(clamped) * TimeSpan.TicksPerMillisecond, kind);
        }

        /// <summary>
        /// Returns the offset of the local time zone from UTC, in milliseconds, at the given time
        /// value.  Times outside the range of DateTime use the offset at the nearest date in range.
        /// </summary>
        private static double LocalOffset(double t)
        {
            return TimeZoneInfo.Local.GetUtcOffset(ToDateTime(t, DateTimeKind.Utc)).TotalMilliseconds;
        }

        /// <summary>
        /// Implements LocalTime(t): converts a time value to local time.
        /// </summary>
        private static double LocalTime(double t)
        {
            return t + LocalOffset(t);
        }

        /// <summary>
        /// Implements UTC(t): converts a local time to a time value.
        /// </summary>
        internal static double UtcFromLocal(double t)
        {
            if (!IsFinite(t))
                return double.NaN;
            return t - TimeZoneInfo.Local.GetUtcOffset(ToDateTime(t, DateTimeKind.Unspecified)).TotalMilliseconds;
        }

        /// <summary>
        /// Gets this date as a local DateTime, if it is within the range of DateTime.
        /// </summary>
        private bool TryGetLocalDateTime(out DateTime dateTime)
        {
            double local = LocalTime(this.time);
            if (local < MinDateTimeMilliseconds || local > MaxDateTimeMilliseconds)
            {
                dateTime = default;
                return false;
            }
            dateTime = ToDateTime(local, DateTimeKind.Local);
            return true;
        }

        /// <summary>
        /// Gets the current time value.
        /// </summary>
        /// <returns> The current time value. </returns>
        private static double GetNow()
        {
            return Math.Floor((DateTime.UtcNow.Ticks - UnixEpochTicks) / (double)TimeSpan.TicksPerMillisecond);
        }

        /// <summary>
        /// Formats a year with at least four digits and a minus sign for negative years.
        /// </summary>
        private static string FormatYear(double year)
        {
            return (year < 0 ? "-" : "") + Math.Abs(year).ToString("0000", CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// Implements DateString(tv): e.g. "Tue Feb 01 2022".
        /// </summary>
        private static string DateString(double t)
        {
            GetYearMonthDate(t, out double year, out int month, out double date);
            return string.Format(CultureInfo.InvariantCulture, "{0} {1} {2:00} {3}",
                DayNames[WeekDay(t)], MonthNames[month], date, FormatYear(year));
        }

        /// <summary>
        /// Implements TimeString(tv): e.g. "13:45:00 GMT".
        /// </summary>
        private static string TimeString(double t)
        {
            double timeWithinDay = TimeWithinDay(t);
            return string.Format(CultureInfo.InvariantCulture, "{0:00}:{1:00}:{2:00} GMT",
                HourFromTime(timeWithinDay), MinFromTime(timeWithinDay), SecFromTime(timeWithinDay));
        }

        /// <summary>
        /// Implements TimeZoneString(tv): e.g. "+1200 (New Zealand Standard Time)".
        /// </summary>
        private static string TimeZoneString(double t)
        {
            var timeZone = TimeZoneInfo.Local;
            var dateTime = ToDateTime(t, DateTimeKind.Utc);
            int offsetInMinutes = (int)Math.Round(timeZone.GetUtcOffset(dateTime).TotalMinutes);
            string zoneName = timeZone.IsDaylightSavingTime(dateTime) ? timeZone.DaylightName : timeZone.StandardName;
            int absoluteOffset = Math.Abs(offsetInMinutes);
            return string.Format(CultureInfo.InvariantCulture, "{0}{1:00}{2:00} ({3})",
                offsetInMinutes < 0 ? "-" : "+", absoluteOffset / 60, absoluteOffset % 60, zoneName);
        }

    }
}
