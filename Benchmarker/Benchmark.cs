using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

namespace Benchmarker
{
    /// <summary>
    /// The timings of one phase of a benchmark (e.g. "compile" or "run") over the measured
    /// iterations.
    /// </summary>
    internal sealed class PhaseResult
    {
        public List<double> Samples { get; } = new List<double>();

        public double Min => this.Samples.Min();

        public double Median
        {
            get
            {
                var sorted = this.Samples.OrderBy(s => s).ToArray();
                int middle = sorted.Length / 2;
                return sorted.Length % 2 == 1 ? sorted[middle] : (sorted[middle - 1] + sorted[middle]) / 2;
            }
        }

        public double Mean => this.Samples.Average();

        public double StandardDeviation
        {
            get
            {
                if (this.Samples.Count < 2)
                    return 0;
                double mean = this.Mean;
                return Math.Sqrt(this.Samples.Sum(s => (s - mean) * (s - mean)) / (this.Samples.Count - 1));
            }
        }
    }

    /// <summary>
    /// A benchmark: one iteration runs one or more timed phases.
    /// </summary>
    internal abstract class Benchmark
    {
        protected Benchmark(string suite, string name)
        {
            this.Suite = suite;
            this.Name = name;
        }

        /// <summary>
        /// The suite, e.g. "sunspider" or "host".
        /// </summary>
        public string Suite { get; }

        /// <summary>
        /// The name of the benchmark, unique within the suite.
        /// </summary>
        public string Name { get; }

        public string FullName => this.Suite + "/" + this.Name;

        /// <summary>
        /// Runs one iteration and reports the time of each phase (in milliseconds).
        /// </summary>
        /// <param name="record"> Called with the phase name and its time. </param>
        public abstract void RunIteration(Action<string, double> record);

        /// <summary>
        /// Times an action, in milliseconds.
        /// </summary>
        protected static double Time(Action action)
        {
            var stopwatch = Stopwatch.StartNew();
            action();
            return stopwatch.Elapsed.TotalMilliseconds;
        }
    }
}
