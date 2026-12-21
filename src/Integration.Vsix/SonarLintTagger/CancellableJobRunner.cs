/*
 * SonarLint for Visual Studio
 * Copyright (C) SonarSource Sàrl
 * mailto:info AT sonarsource DOT com
 *
 * This program is free software; you can redistribute it and/or
 * modify it under the terms of the GNU Lesser General Public
 * License as published by the Free Software Foundation; either
 * version 3 of the License, or (at your option) any later version.
 *
 * This program is distributed in the hope that it will be useful,
 * but WITHOUT ANY WARRANTY; without even the implied warranty of
 * MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the GNU
 * Lesser General Public License for more details.
 *
 * You should have received a copy of the GNU Lesser General Public License
 * along with this program; if not, write to the Free Software Foundation,
 * Inc., 51 Franklin Street, Fifth Floor, Boston, MA  02110-1301, USA.
 */

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Microsoft.VisualStudio.Threading;
using SonarLint.VisualStudio.Core;
using SonarLint.VisualStudio.Integration.Vsix.Resources;

using ErrorHandler = Microsoft.VisualStudio.ErrorHandler;

namespace SonarLint.VisualStudio.Integration.Vsix
{
    public struct JobRunnerProgress
    {
        public enum RunnerState
        {
            NotStarted, Running, Finished, Cancelled, Faulted
        }

        public JobRunnerProgress(RunnerState currentState, int completed, int totalOperations)
        {
            CurrentState = currentState;
            CompletedOperations = completed;
            TotalOperations = totalOperations;
        }

        public RunnerState CurrentState { get; }
        public int CompletedOperations { get; }
        public int TotalOperations { get; }
    }

    /// <summary>
    /// Runs a series of operations on a separate background thread.
    /// Can be cancelled.
    /// </summary>
    internal sealed class CancellableJobRunner
    {
        // Not overriding Equals etc - this type is only used for progress reporting.
        // It's not intended to be stored or compared




        private readonly IEnumerable<Action> operations;
        private readonly ILogger logger;
        private readonly string jobDescription;
        private readonly IProgress<JobRunnerProgress> progress;

        private CancellationTokenSource cancellationSource;
        private DateTime startTime;

        private int completedOperations;
        private readonly int totalOperations;

        internal /* for testing */ WaitHandle TestingWaitHandle
        {
            get
            {
                // NB this will throw if the cancellation source has
                // been disposed but not yet nulled out
                return cancellationSource?.Token.WaitHandle;
            }
        }
        internal /* for testing */ JobRunnerProgress.RunnerState State { get; private set; }

        public static CancellableJobRunner Start(string jobDescription, IEnumerable<Action> operations, IProgress<JobRunnerProgress> progress, ILogger logger)
        {
            var runner = new CancellableJobRunner(jobDescription, operations, progress, logger);

            runner.ExecuteAsync()
                .Forget(); // kick off the re-analysis process and return

            return runner;
        }

        private CancellableJobRunner(string jobDescription, IEnumerable<Action> operations, IProgress<JobRunnerProgress> progress, ILogger logger)
        {
            this.jobDescription = jobDescription;
            this.operations = operations;
            this.progress = progress;
            this.logger = logger;
            State = JobRunnerProgress.RunnerState.NotStarted;

            totalOperations = operations.Count();
            completedOperations = 0;

            cancellationSource = new CancellationTokenSource();
        }

        private async System.Threading.Tasks.Task ExecuteAsync()
        {
            State = JobRunnerProgress.RunnerState.Running;

            // See https://github.com/microsoft/vs-threading/blob/master/doc/cookbook_vs.md for
            // info on VS threading.
            await System.Threading.Tasks.Task.Yield(); // Get off the caller's callstack

            try
            {
                startTime = DateTime.UtcNow;
                logger.WriteLine(Strings.JobRunner_StartingJob, jobDescription, startTime.ToLongTimeString());

                progress?.Report(new JobRunnerProgress(State, completedOperations, totalOperations));
                foreach (var op in operations)
                {
                    if (cancellationSource.Token.IsCancellationRequested)
                    {
                        break;
                    }

                    op();

                    if (cancellationSource.Token.IsCancellationRequested)
                    {
                        break;
                    }

                    completedOperations++;
                    progress?.Report(new JobRunnerProgress(State, completedOperations, totalOperations));
                }

                if (!cancellationSource.Token.IsCancellationRequested)
                {
                    State = JobRunnerProgress.RunnerState.Finished;
                    var elapsedTime = DateTime.UtcNow - startTime;
                    logger.WriteLine(Strings.JobRunner_FinishedJob,
                        jobDescription, startTime.ToLongTimeString(), (long)elapsedTime.TotalMilliseconds);
                    progress?.Report(new JobRunnerProgress(State, completedOperations, totalOperations));
                }

            }
            catch (Exception ex) when (!ErrorHandler.IsCriticalException(ex))
            {
                State = JobRunnerProgress.RunnerState.Faulted;
                progress?.Report(new JobRunnerProgress(State, completedOperations, totalOperations));
                logger.WriteLine(Strings.JobRunner_ExecutionError, jobDescription, startTime.ToLongTimeString(), ex.Message);
            }
            finally
            {
                // We're cancelling here purely for testing purposes: tests can wait on the token WaitHandle
                // to know that the job runner has finished. Ugly, but it means we can write reliable tests.
                cancellationSource.Cancel();
                cancellationSource?.Dispose();
                cancellationSource = null;
            }
        }

        public void Cancel()
        {
            // Cancel called by the owner, but the work might already have finished
            try
            {
                if (!cancellationSource?.Token.IsCancellationRequested ?? false)
                {
                    State = JobRunnerProgress.RunnerState.Cancelled;
                    logger.WriteLine(Strings.JobRunner_CancellingJob, jobDescription, startTime.ToLongTimeString());
#pragma warning disable S2589
                    // Job completion can clear the cancellation source between the initial check and the later cancellation call.
                    cancellationSource?.Cancel();
#pragma warning restore S2589
                    progress?.Report(new JobRunnerProgress(State, completedOperations, totalOperations));
                }
            }
            catch (ObjectDisposedException)
            {
                // Guard against a possible race condition - the job might have finished and
                // dispose the source but not set the source to null at the point this method
                // calls cancel
            }
            catch (Exception ex) when (!ErrorHandler.IsCriticalException(ex))
            {
                logger.WriteLine(Strings.JobRunner_ExecutionError, ex.Message);
            }
        }
    }
}
