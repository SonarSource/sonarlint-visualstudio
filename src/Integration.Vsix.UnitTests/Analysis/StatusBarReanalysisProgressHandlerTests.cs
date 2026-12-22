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
using FluentAssertions;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using SonarLint.VisualStudio.Core;
using SonarLint.VisualStudio.TestInfrastructure;
using SonarLint.VisualStudio.Integration.UnitTests;

namespace SonarLint.VisualStudio.Integration.Vsix.Analysis.UnitTests
{
    [TestClass]
    public class StatusBarReanalysisProgressHandlerTests
    {
        private ConfigurableVsStatusbar dummyStatusBar;
        private TestLogger logger;
        private IThreadHandling threadHandling;

        [TestInitialize]
        public void TestInitialize()
        {
            threadHandling = Substitute.For<IThreadHandling>();
            dummyStatusBar = new ConfigurableVsStatusbar(123);
            logger = new TestLogger();
        }

        [TestMethod]
        public void LifeCycle()
        {
            // Arrange
            var testSubject = new StatusBarReanalysisProgressHandler(dummyStatusBar, logger, threadHandling);

            // 1. Initial request
            ReportProgress(testSubject, JobRunnerProgress.RunnerState.Running, 0, 2);
            dummyStatusBar.CheckLastCallWasSetupCall(0, 2);

            // 2a. Progress updates
            ReportProgress(testSubject, JobRunnerProgress.RunnerState.Running, 1, 2);
            dummyStatusBar.CheckLastCallWasInProgressCall(1, 2);

            // 2b. Progress updates
            ReportProgress(testSubject, JobRunnerProgress.RunnerState.Running, 2, 2);
            dummyStatusBar.CheckLastCallWasInProgressCall(2, 2);

            // 3. Finished -> clean up and reset the statusbar
            ReportProgress(testSubject, JobRunnerProgress.RunnerState.Finished, 111, 222);

            dummyStatusBar.CheckLastCallWasCleanup();
            dummyStatusBar.ProgressCallCount.Should().Be(4);

            // 4. Dispose - should be a no-op in this case
            testSubject.Dispose();
            dummyStatusBar.ProgressCallCount.Should().Be(4); // status bar should not be called since already cleaned up
        }

        [TestMethod]
        public void LifeCycle_Dispose_ClearsStatusBar()
        {
            // Arrange
            var testSubject = new StatusBarReanalysisProgressHandler(dummyStatusBar, logger, threadHandling);

            // 1. Initial request
            ReportProgress(testSubject, JobRunnerProgress.RunnerState.Running, 0, 1000);
            dummyStatusBar.CheckLastCallWasSetupCall(0, 1000);

            // 2. Progress updates
            ReportProgress(testSubject, JobRunnerProgress.RunnerState.Running, 100, 1000);
            dummyStatusBar.CheckLastCallWasInProgressCall(100, 1000);

            dummyStatusBar.ProgressCallCount.Should().Be(2);

            // 3. Dispose
            testSubject.Dispose();

            dummyStatusBar.CheckLastCallWasCleanup();
            dummyStatusBar.ProgressCallCount.Should().Be(3);

            // 4. Any further notifications should be ignored
            ReportProgress(testSubject, JobRunnerProgress.RunnerState.Running, 111, 222);
            ReportProgress(testSubject, JobRunnerProgress.RunnerState.Faulted, 333, 444);
            ReportProgress(testSubject, JobRunnerProgress.RunnerState.Finished, 555, 666);
            dummyStatusBar.ProgressCallCount.Should().Be(3); // no further calls
        }

        [TestMethod]
        public void LifeCycle_ProgressStateFaulted_ClearsStatusBar()
        {
            // Arrange
            var testSubject = new StatusBarReanalysisProgressHandler(dummyStatusBar, logger, threadHandling);

            // 1. Initial request
            ReportProgress(testSubject, JobRunnerProgress.RunnerState.Running, 0, 1000);
            dummyStatusBar.CheckLastCallWasSetupCall(0, 1000);

            // 2. Progress updates
            ReportProgress(testSubject, JobRunnerProgress.RunnerState.Running, 100, 1000);
            dummyStatusBar.CheckLastCallWasInProgressCall(100, 1000);

            dummyStatusBar.ProgressCallCount.Should().Be(2);

            // 3. Report a fault -  should cause statusbar cleanup
            ReportProgress(testSubject, JobRunnerProgress.RunnerState.Faulted, 100, 1000);

            dummyStatusBar.CheckLastCallWasCleanup();
            dummyStatusBar.ProgressCallCount.Should().Be(3);

            // 4. Any further notifications should be ignored
            ReportProgress(testSubject, JobRunnerProgress.RunnerState.Running, 111, 222);
            ReportProgress(testSubject, JobRunnerProgress.RunnerState.Finished, 555, 666);
            dummyStatusBar.ProgressCallCount.Should().Be(3); // no further calls
        }

        [TestMethod]
        public void LifeCycle_ProgressChanged_NonCriticalException_Suppressed()
        {
            // Arrange
            bool opExecuted = false;
            dummyStatusBar.ProgressOperation = () =>
            {
                opExecuted = true;
                throw new InvalidOperationException("xxx");
            };

            var testSubject = new StatusBarReanalysisProgressHandler(dummyStatusBar, logger, threadHandling);

            // Act and Assert: exception should be suppressed
            ReportProgress(testSubject, JobRunnerProgress.RunnerState.Running, 0, 1000);
            opExecuted.Should().BeTrue();

            logger.AssertPartialOutputStringExists("xxx");
        }

        [TestMethod]
        public void LifeCycle_ProgressChanged_CriticalException_NotSuppressed()
        {
            // Arrange
            dummyStatusBar.ProgressOperation = () => throw new StackOverflowException("xxx");

            var testSubject = new StatusBarReanalysisProgressHandler(dummyStatusBar, logger, threadHandling);

            // Act and Assert: exception should not be suppressed
            dummyStatusBar.ProgressOperation = () => throw new StackOverflowException("xxx");

            Action act = () => ReportProgress(testSubject, JobRunnerProgress.RunnerState.Running, 1, 2);
            act.Should().Throw<StackOverflowException>().And.Message.Should().Be("xxx");

            logger.AssertPartialOutputStringDoesNotExist("xxx");
        }

        [TestMethod]
        public void Report_ChecksIsOnUIThread()
        {
            var testSubject = new StatusBarReanalysisProgressHandler(dummyStatusBar, logger, threadHandling);

            ReportProgress(testSubject, JobRunnerProgress.RunnerState.Running, 0, 1);

            threadHandling.Received().ThrowIfNotOnUIThread();
        }

        [TestMethod]
        public void Report_NotOnUIThread_ExceptionSuppressedAndStatusBarNotUpdated()
        {
            threadHandling.When(x => x.ThrowIfNotOnUIThread()).Do(_ => throw new InvalidOperationException("not on UI thread"));
            var testSubject = new StatusBarReanalysisProgressHandler(dummyStatusBar, logger, threadHandling);

            ReportProgress(testSubject, JobRunnerProgress.RunnerState.Running, 0, 1);

            dummyStatusBar.ProgressCallCount.Should().Be(0);
            logger.AssertPartialOutputStringExists("not on UI thread");
        }

        [TestMethod]
        public void Dispose_NotOnUIThread_DoesNotThrowAndResetsState()
        {
            var testSubject = new StatusBarReanalysisProgressHandler(dummyStatusBar, logger, threadHandling);
            ReportProgress(testSubject, JobRunnerProgress.RunnerState.Running, 0, 1000);
            dummyStatusBar.ProgressCallCount.Should().Be(1);
            threadHandling.When(x => x.ThrowIfNotOnUIThread()).Do(_ => throw new InvalidOperationException("not on UI thread"));

            Action act = () => testSubject.Dispose();

            act.Should().NotThrow();
            dummyStatusBar.ProgressCallCount.Should().Be(1);
            logger.AssertPartialOutputStringExists("not on UI thread");

            act.Should().NotThrow();
            dummyStatusBar.ProgressCallCount.Should().Be(1);
        }

        private void ReportProgress(StatusBarReanalysisProgressHandler handler, JobRunnerProgress.RunnerState runnerState, int completedOperations, int totalOperations)
        {
            handler.Report(new JobRunnerProgress(runnerState, completedOperations, totalOperations));
        }
    }
}
