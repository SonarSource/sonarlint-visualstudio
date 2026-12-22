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

using Moq;
using SonarLint.VisualStudio.Core.Analysis;

namespace SonarLint.VisualStudio.Core.UnitTests.Analysis
{
    [TestClass]
    public class SchedulerTests
    {
        private Mock<Action<CancellationToken>> onExplicitCancel;
        private Scheduler testSubject;

        public TestContext TestContext { get; set; }

        [TestInitialize]
        public void TestInitialize()
        {
            onExplicitCancel = new Mock<Action<CancellationToken>>();
            testSubject = new Scheduler(onExplicitCancel.Object);
        }

        [TestMethod]
        public async Task Schedule_JobReachedTimeout_JobCancelledDueToTimeOut()
        {
            var job = SetupJobAction(out var getToken);

            testSubject.Schedule("test path", job.Object, 1000);

            var token = getToken();
            token.IsCancellationRequested.Should().BeFalse();

            // wait for job to time out
            await Task.Delay(3000, TestContext.CancellationToken);

            token.IsCancellationRequested.Should().BeTrue();
            onExplicitCancel.Verify(x=> x(token), Times.Never);
        }

        [TestMethod]
        public void Schedule_JobDidNotReachTimeout_JobCancelledDueToSecondRetrigger()
        {
            var firstJob = SetupJobAction(out var getFirstToken);
            var secondJob = SetupJobAction(out _);

            testSubject.Schedule("test path", firstJob.Object, 3000);

            var firstToken = getFirstToken();
            firstToken.IsCancellationRequested.Should().BeFalse();

            testSubject.Schedule("test path", secondJob.Object, Timeout.Infinite);

            firstToken.IsCancellationRequested.Should().BeTrue();
            onExplicitCancel.Verify(x => x(firstToken), Times.Once);
        }

        [TestMethod]
        public void Schedule_MultipleCalls_Sequential_EachJobIsCalled()
        {
            var firstJob = SetupJobAction(out var getFirstToken);
            var secondJob = SetupJobAction(out var getSecondToken);
            var thirdJob = SetupJobAction(out var getThirdToken);

            testSubject.Schedule("test path", firstJob.Object, Timeout.Infinite);
            testSubject.Schedule("test path", secondJob.Object, Timeout.Infinite);
            testSubject.Schedule("test path", thirdJob.Object, Timeout.Infinite);

            var firstToken = getFirstToken();
            firstJob.Verify(x => x(firstToken), Times.Once);

            var secondToken = getSecondToken();
            secondJob.Verify(x => x(secondToken), Times.Once);

            var thirdToken = getThirdToken();
            thirdJob.Verify(x => x(thirdToken), Times.Once);
        }

        [TestMethod]
        public void Schedule_MultipleCalls_Sequential_TimeOut_EachJobIsCancelled()
        {
            var firstJob = SetupJobAction(out var getFirstToken);
            var secondJob = SetupJobAction(out var getSecondToken);
            var thirdJob = SetupJobAction(out var getThirdToken);

            testSubject.Schedule("test path", firstJob.Object, 1);

            var firstToken = getFirstToken();
            firstToken.WaitHandle.WaitOne(1000);
            firstToken.IsCancellationRequested.Should().BeTrue();
            firstJob.Verify(x => x(firstToken), Times.Once);

            testSubject.Schedule("test path", secondJob.Object, 1);

            var secondToken = getSecondToken();
            secondToken.WaitHandle.WaitOne(1000);
            secondToken.IsCancellationRequested.Should().BeTrue();
            secondJob.Verify(x => x(secondToken), Times.Once);

            testSubject.Schedule("test path", thirdJob.Object, Timeout.Infinite);

            var thirdToken = getThirdToken();
            thirdToken.IsCancellationRequested.Should().BeFalse();
            thirdJob.Verify(x => x(thirdToken), Times.Once);
        }

        [TestMethod]
        public void Schedule_MultipleCalls_Sequential_EachCallHasNewToken()
        {
            var firstJob = SetupJobAction(out var getFirstToken);
            var secondJob = SetupJobAction(out var getSecondToken);
            var thirdJob = SetupJobAction(out var getThirdToken);

            testSubject.Schedule("test path", firstJob.Object, Timeout.Infinite);
            testSubject.Schedule("test path", secondJob.Object, Timeout.Infinite);
            testSubject.Schedule("test path", thirdJob.Object, Timeout.Infinite);

            var firstToken = getFirstToken();
            var secondToken = getSecondToken();
            var thirdToken = getThirdToken();

            firstToken.Should().NotBeEquivalentTo(secondToken);
            secondToken.Should().NotBeEquivalentTo(thirdToken);
        }

        [TestMethod]
        public void Schedule_MultipleCalls_Sequential_EachJobIsFinished()
        {
            var firstJob = SetupJobAction(out var getFirstToken);
            var secondJob = SetupJobAction(out var getSecondToken);
            var thirdJob = SetupJobAction(out var getThirdToken);

            testSubject.Schedule("test path", firstJob.Object, Timeout.Infinite);

            var firstToken = getFirstToken();
            firstToken.IsCancellationRequested.Should().BeFalse();

            testSubject.Schedule("test path", secondJob.Object, Timeout.Infinite);

            var secondToken = getSecondToken();
            secondToken.IsCancellationRequested.Should().BeFalse();

            testSubject.Schedule("test path", thirdJob.Object, Timeout.Infinite);

            var thirdToken = getThirdToken();
            thirdToken.IsCancellationRequested.Should().BeFalse();
        }

        [TestMethod]
        public void Schedule_MultipleCalls_Parallel_EachJobIsCalled()
        {
            var firstJob = SetupJobAction(out var getFirstToken, sleepInMiliseconds: 300);
            var secondJob = SetupJobAction(out var getSecondToken, sleepInMiliseconds: 200);
            var thirdJob = SetupJobAction(out var getThirdToken, sleepInMiliseconds: 100);

            var firstJobTask = Task.Factory.StartNew(() => testSubject.Schedule("test path", firstJob.Object, Timeout.Infinite), TestContext.CancellationToken);
            var secondJobTask = Task.Factory.StartNew(() => testSubject.Schedule("test path", secondJob.Object, Timeout.Infinite), TestContext.CancellationToken);
            var thirdJobTask = Task.Factory.StartNew(() => testSubject.Schedule("test path", thirdJob.Object, Timeout.Infinite), TestContext.CancellationToken);

            Task.WaitAll(new[] { firstJobTask, secondJobTask, thirdJobTask }, TestContext.CancellationToken);

            var firstToken = getFirstToken();
            firstJob.Verify(x => x(firstToken), Times.Once);

            var secondToken = getSecondToken();
            secondJob.Verify(x => x(secondToken), Times.Once);

            var thirdToken = getThirdToken();
            thirdJob.Verify(x => x(thirdToken), Times.Once);
        }

        [TestMethod]
        public void Schedule_MultipleCalls_Parallel_EachCallHasNewToken()
        {
            var firstJob = SetupJobAction(out var getFirstToken, sleepInMiliseconds: 300);
            var secondJob = SetupJobAction(out var getSecondToken, sleepInMiliseconds: 200);
            var thirdJob = SetupJobAction(out var getThirdToken, sleepInMiliseconds: 100);

            var firstJobTask = Task.Factory.StartNew(() => testSubject.Schedule("test path", firstJob.Object, Timeout.Infinite), TestContext.CancellationToken);
            var secondJobTask = Task.Factory.StartNew(() => testSubject.Schedule("test path", secondJob.Object, Timeout.Infinite), TestContext.CancellationToken);
            var thirdJobTask = Task.Factory.StartNew(() => testSubject.Schedule("test path", thirdJob.Object, Timeout.Infinite), TestContext.CancellationToken);

            Task.WaitAll(new[] { firstJobTask, secondJobTask, thirdJobTask }, TestContext.CancellationToken);

            var firstToken = getFirstToken();
            var secondToken = getSecondToken();
            var thirdToken = getThirdToken();

            firstToken.Should().NotBeEquivalentTo(secondToken);
            secondToken.Should().NotBeEquivalentTo(thirdToken);
        }

        [TestMethod]
        public void Schedule_MultipleCalls_Parallel_PreviousJobIsCancelledAndOnlyLatestIsFinished()
        {
            var firstJob = SetupJobAction(out var getFirstToken, sleepInMiliseconds: 300);
            var secondJob = SetupJobAction(out var getSecondToken, sleepInMiliseconds: 100);
            var thirdJob = SetupJobAction(out var getThirdToken, sleepInMiliseconds: 200);

            var firstJobTask = Task.Factory.StartNew(() => testSubject.Schedule("test path", firstJob.Object, Timeout.Infinite), TestContext.CancellationToken);
            var secondJobTask = Task.Factory.StartNew(() => testSubject.Schedule("test path", secondJob.Object, Timeout.Infinite), TestContext.CancellationToken);
            var thirdJobTask = Task.Factory.StartNew(() => testSubject.Schedule("test path", thirdJob.Object, Timeout.Infinite), TestContext.CancellationToken);

            Task.WaitAll([firstJobTask, secondJobTask, thirdJobTask], TestContext.CancellationToken);

            var tokens = new List<CancellationToken>
            {
                getFirstToken(),
                getSecondToken(),
                getThirdToken()
            };

            tokens.Count(x => !x.IsCancellationRequested).Should().Be(1, "Only one token should not be cancelled");
        }

        [TestMethod]
        public void Schedule_MultipleCalls_Parallel_JobIdIsNotCaseSensitive()
        {
            var firstJob = SetupJobAction(out var getFirstToken, sleepInMiliseconds: 300);
            var secondJob = SetupJobAction(out var getSecondToken, sleepInMiliseconds: 100);

            var firstJobTask = Task.Factory.StartNew(() => testSubject.Schedule("test path", firstJob.Object, Timeout.Infinite), TestContext.CancellationToken);
            var secondJobTask = Task.Factory.StartNew(() => testSubject.Schedule("test PATH", secondJob.Object, Timeout.Infinite), TestContext.CancellationToken);

            Task.WaitAll([firstJobTask, secondJobTask], TestContext.CancellationToken);

            var tokens = new List<CancellationToken>
            {
                getFirstToken(),
                getSecondToken(),
            };

            tokens.Count(x => !x.IsCancellationRequested).Should().Be(1, "Only one token should not be cancelled");
        }

        private static Mock<Action<CancellationToken>> SetupJobAction(out Func<CancellationToken> getCreatedToken, int? sleepInMiliseconds = null)
        {
            CancellationToken cancellationToken;
            var action = new Mock<Action<CancellationToken>>();
            action
                .Setup(x => x(It.IsAny<CancellationToken>()))
                .Callback((CancellationToken token) =>
                {
                    if (sleepInMiliseconds.HasValue)
                    {
                        Thread.Sleep(sleepInMiliseconds.Value);
                    }
                    cancellationToken = token;
                });

            getCreatedToken = () => cancellationToken;

            return action;
        }
    }
}
