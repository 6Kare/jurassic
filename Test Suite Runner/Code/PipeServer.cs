using System;
using System.IO;
using System.IO.Pipes;
using System.Diagnostics;
using System.Text;

namespace Jurassic.TestSuiteRunner
{
    /// <summary>
    /// A class that can send messages over a pipe.
    /// </summary>
    public class PipeServer : IDisposable
    {
        private string clientParams;
        private string heapLimit;
        private AnonymousPipeServerStream inPipe;
        private AnonymousPipeServerStream outPipe;
        private Process childProcess;

        /// <summary>
        /// Initializes a new pipe server.
        /// </summary>
        /// <param name="clientParams"> One-time initialization data that will be passed to the
        /// child process. </param>
        /// <param name="heapLimit"> The GC heap hard limit of the child process (the value of
        /// DOTNET_GCHeapHardLimit, e.g. "0x40000000"), or <c>null</c> for no limit. </param>
        public PipeServer(string clientParams, string heapLimit = null)
        {
            this.clientParams = clientParams;
            this.heapLimit = heapLimit;
        }

        /// <summary>
        /// Cleans up resources.
        /// </summary>
        public void Dispose()
        {
            if (childProcess != null)
            {
                childProcess.Dispose();
                childProcess = null;
                inPipe.Dispose();
                inPipe = null;
                outPipe.Dispose();
                outPipe = null;
            }
        }

        /// <summary>
        /// Sends a message to the child process.
        /// </summary>
        /// <typeparam name="TRequest"> The type of the outgoing request message. </typeparam>
        /// <typeparam name="TResponse"> The type of the incoming response message. </typeparam>
        /// <param name="message"> The message to send. </param>
        /// <param name="timeout"> The maximum time to wait for a response, or <c>null</c> to wait
        /// forever. If the time runs out, the child process is killed (a new one is started by the
        /// next call) and a <see cref="TimeoutException"/> is thrown. </param>
        /// <returns> A response message from the child process. </returns>
        public string Send(string message, TimeSpan? timeout = null)
        {
            // Star the child process if it's not running.
            if (this.childProcess == null)
                StartChildProcess();

            try
            {
                // Send the message.
                var writer = new BinaryWriter(this.outPipe, Encoding.UTF8);    // Note: disposing closes the stream.
                writer.Write(message);
                writer.Flush();

                // Read the incoming response.
                var reader = new BinaryReader(this.inPipe, Encoding.UTF8);     // Note: disposing closes the stream.
                if (timeout == null)
                    return reader.ReadString();
                var readTask = System.Threading.Tasks.Task.Run(() => reader.ReadString());
                try
                {
                    if (readTask.Wait(timeout.Value))
                        return readTask.Result;
                }
                catch (AggregateException ex) when (ex.InnerException is IOException)
                {
                    throw ex.InnerException;
                }

                // The child process is stuck: kill it. The pending read then fails, which is expected.
                readTask.ContinueWith(t => t.Exception, System.Threading.Tasks.TaskContinuationOptions.OnlyOnFaulted);
                KillChildProcess();
                throw new TimeoutException($"No response from the worker process within {timeout.Value.TotalSeconds} seconds.");
            }
            catch (IOException)
            {
                Dispose();
                throw;
            }
        }

        /// <summary>
        /// Kills the child process (if it is running) and cleans up.
        /// </summary>
        private void KillChildProcess()
        {
            try
            {
                if (this.childProcess != null && !this.childProcess.HasExited)
                    this.childProcess.Kill(entireProcessTree: true);
            }
            catch (InvalidOperationException)
            {
                // The process has already exited.
            }
            Dispose();
        }

        /// <summary>
        /// Starts the child (worker) process.
        /// </summary>
        private void StartChildProcess()
        {
            this.inPipe = new AnonymousPipeServerStream(PipeDirection.In, HandleInheritability.Inheritable);
            this.outPipe = new AnonymousPipeServerStream(PipeDirection.Out, HandleInheritability.Inheritable);

            // Start a copy of this process and pass it the pipe handle. The process is either the
            // dotnet host running this assembly or the app host executable.
            var childProcess = new Process();
            var processPath = Environment.ProcessPath;
            childProcess.StartInfo.FileName = processPath;
            if (Path.GetFileNameWithoutExtension(processPath).Equals("dotnet", StringComparison.OrdinalIgnoreCase))
                childProcess.StartInfo.ArgumentList.Add(typeof(PipeServer).Assembly.Location);
            childProcess.StartInfo.ArgumentList.Add("--pipe");
            childProcess.StartInfo.ArgumentList.Add(this.outPipe.GetClientHandleAsString());
            childProcess.StartInfo.ArgumentList.Add(this.inPipe.GetClientHandleAsString());
            childProcess.StartInfo.ArgumentList.Add(clientParams);
            childProcess.StartInfo.UseShellExecute = false;
            if (heapLimit != null)
                childProcess.StartInfo.Environment["DOTNET_GCHeapHardLimit"] = heapLimit;

            // A crashing worker (e.g. a stack overflow) prints a very long trace; discard it.
            childProcess.StartInfo.RedirectStandardOutput = true;
            childProcess.StartInfo.RedirectStandardError = true;
            childProcess.Start();
            childProcess.BeginOutputReadLine();
            childProcess.BeginErrorReadLine();
            this.childProcess = childProcess;

            // Clean up.
            this.inPipe.DisposeLocalCopyOfClientHandle();
            this.outPipe.DisposeLocalCopyOfClientHandle();
        }
    }
}