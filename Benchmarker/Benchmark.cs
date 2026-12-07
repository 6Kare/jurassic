using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

namespace Benchmarker
{
    /// <summary>
    /// What one phase of one iteration cost: the time, the bytes allocated and the number of
    /// garbage collections of each generation.
    /// </summary>
    internal readonly struct Measurement
    {
        public Measurement(double milliseconds, long allocatedBytes, int gen0, int gen1, int gen2)
        {
            this.Milliseconds = milliseconds;
            this.AllocatedBytes = allocatedBytes;
            this.Gen0 = gen0;
            this.Gen1 = gen1;
            this.Gen2 = gen2;
        }

        public double Milliseconds { get; }
        public long AllocatedBytes { get; }
        public int Gen0 { get; }
        public int Gen1 { get; }
        public int Gen2 { get; }
    }

    /// <summary>
    /// The timings of one phase of a benchmark (e.g. "compile" or "run") over the measured
    /// iterations.
    /// </summary>
    internal sealed class PhaseResult
    {
        public List<double> Samples { get; } = new List<double>();
        public List<Measurement> Measurements { get; } = new List<Measurement>();

        public void Add(Measurement measurement)
        {
            this.Samples.Add(measurement.Milliseconds);
            this.Measurements.Add(measurement);
        }

        /// <summary>
        /// The median of the bytes allocated per iteration.
        /// </summary>
        public long AllocatedBytes => MedianOf(this.Measurements.Select(m => m.AllocatedBytes));

        /// <summary>
        /// The medians of the garbage collection counts per iteration.
        /// </summary>
        public long Gen0 => MedianOf(this.Measurements.Select(m => (long)m.Gen0));
        public long Gen1 => MedianOf(this.Measurements.Select(m => (long)m.Gen1));
        public long Gen2 => MedianOf(this.Measurements.Select(m => (long)m.Gen2));

        private static long MedianOf(IEnumerable<long> values)
        {
            var sorted = values.OrderBy(v => v).ToArray();
            return sorted[sorted.Length / 2];
        }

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
        /// Runs one iteration and reports what each phase cost.
        /// </summary>
        /// <param name="record"> Called with the phase name and its measurement. </param>
        public abstract void RunIteration(Action<string, Measurement> record);

        /// <summary>
        /// Runs an action and measures its time, the bytes it allocated and the garbage
        /// collections that happened.
        /// </summary>
        /// <param name="action"> The action. </param>
        /// <param name="allThreads"> <c>true</c> to count the bytes allocated by all threads
        /// (less precise), <c>false</c> for the current thread only. </param>
        protected static Measurement Measure(Action action, bool allThreads = false)
        {
            int gen0 = GC.CollectionCount(0), gen1 = GC.CollectionCount(1), gen2 = GC.CollectionCount(2);
            long allocated = allThreads ? GC.GetTotalAllocatedBytes(precise: false) : GC.GetAllocatedBytesForCurrentThread();
            var stopwatch = Stopwatch.StartNew();
            action();
            double milliseconds = stopwatch.Elapsed.TotalMilliseconds;
            allocated = (allThreads ? GC.GetTotalAllocatedBytes(precise: false) : GC.GetAllocatedBytesForCurrentThread()) - allocated;
            return new Measurement(milliseconds, allocated,
                GC.CollectionCount(0) - gen0, GC.CollectionCount(1) - gen1, GC.CollectionCount(2) - gen2);
        }
    }
}
