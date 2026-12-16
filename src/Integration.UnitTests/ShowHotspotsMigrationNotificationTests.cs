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

using SonarLint.VisualStudio.Core;
using SonarLint.VisualStudio.Core.Notifications;
using SonarLint.VisualStudio.Integration.Resources;
using SonarLint.VisualStudio.TestInfrastructure;

namespace SonarLint.VisualStudio.Integration.UnitTests;

[TestClass]
public class ShowHotspotsMigrationNotificationTests
{
    private const string Text = "Security Hotspots are deprecated. An administrator should migrate them.";
    private const string DocsUrl = "https://docs.example.com/hotspots-migration";
    private const string NotificationId = "sonarlint.hotspots.migration.my-connection.id";

    private INotificationService notificationService;
    private IDoNotShowAgainNotificationAction doNotShowAgainNotificationAction;
    private IBrowserService browserService;
    private ShowHotspotsMigrationNotification testSubject;
    private INotification shownNotification;

    [TestInitialize]
    public void TestInitialize()
    {
        notificationService = Substitute.For<INotificationService>();
        notificationService.When(x => x.ShowNotification(Arg.Any<INotification>())).Do(call => shownNotification = call.Arg<INotification>());
        doNotShowAgainNotificationAction = Substitute.For<IDoNotShowAgainNotificationAction>();
        browserService = Substitute.For<IBrowserService>();
        testSubject = new ShowHotspotsMigrationNotification(notificationService, doNotShowAgainNotificationAction, browserService);
    }

    [TestMethod]
    public void MefCtor_CheckExports() =>
        MefTestHelpers.CheckTypeCanBeImported<ShowHotspotsMigrationNotification, IShowHotspotsMigrationNotification>(
            MefTestHelpers.CreateExport<INotificationService>(),
            MefTestHelpers.CreateExport<IDoNotShowAgainNotificationAction>(),
            MefTestHelpers.CreateExport<IBrowserService>());

    [TestMethod]
    public void MefCtor_CheckIsSingleton() =>
        MefTestHelpers.CheckIsSingletonMefComponent<ShowHotspotsMigrationNotification>();

    [TestMethod]
    public void ShowHotspotsMigrationMessage_ShowsNotificationWithCorrectMessageAndId()
    {
        testSubject.ShowHotspotsMigrationMessage(Text, DocsUrl, NotificationId);

        notificationService.Received(1).ShowNotification(Arg.Is<INotification>(n =>
            n.Id == NotificationId &&
            n.Message == Text));
    }

    [TestMethod]
    public void ShowHotspotsMigrationMessage_ConfiguresNotificationCorrectly()
    {
        testSubject.ShowHotspotsMigrationMessage(Text, DocsUrl, NotificationId);

        notificationService.Received(1).ShowNotification(Arg.Is<INotification>(n =>
            !n.CloseOnSolutionClose));
    }

    [TestMethod]
    public void ShowHotspotsMigrationMessage_HasLearnMoreAndDoNotShowAgainActions()
    {
        testSubject.ShowHotspotsMigrationMessage(Text, DocsUrl, NotificationId);

        var actions = GetNotification().Actions.ToList();
        actions.Should().HaveCount(2);
        actions[0].CommandText.Should().Be(Strings.HotspotsMigrationNotification_LearnMoreAction);
        actions[0].ShouldDismissAfterAction.Should().BeFalse();
        actions[1].Should().BeSameAs(doNotShowAgainNotificationAction);
    }

    [TestMethod]
    public void ShowHotspotsMigrationMessage_LearnMoreAction_OpensDocsUrlInBrowser()
    {
        testSubject.ShowHotspotsMigrationMessage(Text, DocsUrl, NotificationId);
        var notification = GetNotification();
        var learnMoreAction = notification.Actions.First(a => a.CommandText == Strings.HotspotsMigrationNotification_LearnMoreAction);
        browserService.DidNotReceiveWithAnyArgs().Navigate(default);

        learnMoreAction.Action(notification);

        browserService.Received(1).Navigate(DocsUrl);
    }

    private INotification GetNotification() => shownNotification;
}
