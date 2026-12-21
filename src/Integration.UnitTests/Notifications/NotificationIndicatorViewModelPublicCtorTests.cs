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

using SonarLint.VisualStudio.ConnectedMode;
using SonarLint.VisualStudio.Core;
using SonarLint.VisualStudio.Core.Binding;
using SonarLint.VisualStudio.Core.SmartNotification;
using SonarLint.VisualStudio.Integration.Notifications;
using SonarLint.VisualStudio.TestInfrastructure;

namespace SonarLint.VisualStudio.Integration.UnitTests.Notifications;

/// <summary>
/// Covers the public, production (4-argument) constructor of <see cref="NotificationIndicatorViewModel"/>.
/// </summary>
/// <remarks>
/// Unlike <see cref="NotificationIndicatorViewModelTests"/>, which exercises the internal constructor with
/// fully-controllable test doubles for threading and timer concerns, these tests go through the public
/// constructor so that its constructor-chaining (to ThreadHandling.Instance, a real TimerWrapper and
/// the Visual Studio ThreadHelper.JoinableTaskFactory) is covered too.
///
/// To keep these tests deterministic and independent of the timer actually firing or of real UI-thread
/// marshalling taking place, the assertions below only cover behaviour that does not depend on the
/// auto-close timer elapsing, and the current thread is marked as the UI thread (following the same
/// convention used elsewhere in the test suite, e.g. in RunOnUIThreadTests) so that any internal
/// "is this the UI thread" checks succeed synchronously rather than attempting a real thread switch.
/// </remarks>
[TestClass]
public class NotificationIndicatorViewModelPublicCtorTests
{
    private ISmartNotificationService smartNotificationService;
    private IActiveSolutionBoundTracker activeSolutionBoundTracker;
    private IBrowserService browserService;
    private IServerConnectionsRepositoryAdapter serverConnectionsRepositoryAdapter;
    private NotificationIndicatorViewModel testSubject;

    [TestInitialize]
    public void TestInitialize()
    {
        // Mirrors the convention used elsewhere in the test suite (e.g. RunOnUIThreadTests) for making
        // Microsoft.VisualStudio.Shell.ThreadHelper believe the current thread is the UI thread, so that
        // any UI-thread checks performed internally succeed synchronously instead of attempting a real
        // (and in a unit test, impossible) thread switch.
        ThreadHelper.SetCurrentThreadAsUIThread();

        smartNotificationService = Substitute.For<ISmartNotificationService>();
        browserService = Substitute.For<IBrowserService>();
        activeSolutionBoundTracker = Substitute.For<IActiveSolutionBoundTracker>();
        serverConnectionsRepositoryAdapter = Substitute.For<IServerConnectionsRepositoryAdapter>();

        // activeSolutionBoundTracker.CurrentConfiguration is not stubbed, so it returns null, which means
        // the constructor's call to UpdateViewModel(null) will not attempt to clear notifications (both the
        // existing and the new "current connection id" are null), keeping construction side-effect free.

        // This goes through the public, production 4-argument constructor.
        testSubject = new NotificationIndicatorViewModel(smartNotificationService, browserService, activeSolutionBoundTracker, serverConnectionsRepositoryAdapter);
    }

    [TestCleanup]
    public void TestCleanup() => testSubject.Dispose();

    [TestMethod]
    public void Ctor_PublicConstructor_CreatesNavigateToNotificationCommand() => testSubject.NavigateToNotification.Should().NotBeNull();

    [TestMethod]
    public void NavigateToNotification_CanExecute_AnyParameter_ReturnsTrue()
    {
        var notification = CreateNotification();

        testSubject.NavigateToNotification.CanExecute(notification).Should().BeTrue();
        testSubject.NavigateToNotification.CanExecute(null).Should().BeTrue();
    }

    [TestMethod]
    public void NavigateToNotification_Execute_NavigatesToNotificationLink()
    {
        var notification = CreateNotification("http://localhost:12345/some/path");

        testSubject.NavigateToNotification.Execute(notification);

        browserService.Received(1).Navigate("http://localhost:12345/some/path");
    }

    [TestMethod]
    public void NavigateToNotification_Execute_HidesTooltip()
    {
        testSubject.IsToolTipVisible = true;
        var notification = CreateNotification();

        testSubject.NavigateToNotification.Execute(notification);

        testSubject.IsToolTipVisible.Should().BeFalse();
    }

    private static SmartNotification CreateNotification(string link = "http://localhost") =>
        new("test", link, [], "QUALITY_GATE", "connectionId", DateTimeOffset.Now);
}
