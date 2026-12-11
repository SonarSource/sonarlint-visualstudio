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
using SonarLint.VisualStudio.Core.ConfigurationScope;
using SonarLint.VisualStudio.Core.Notifications;
using SonarLint.VisualStudio.Integration.Resources;
using SonarLint.VisualStudio.Integration.SupportedLanguages;
using SonarLint.VisualStudio.SLCore.Configuration;
using SonarLint.VisualStudio.TestInfrastructure;
using Language = SonarLint.VisualStudio.SLCore.Common.Models.Language;

namespace SonarLint.VisualStudio.Integration.UnitTests.SupportedLanguages;

[TestClass]
public class SuggestEnablingLanguagesNotificationTests
{
    private const string ConfigurationScopeId = "scope";

    private INotificationService notificationService;
    private IEnabledLanguagesService enabledLanguagesService;
    private IDisabledNotificationsStorage disabledNotificationsStorage;
    private IActiveConfigScopeTracker activeConfigScopeTracker;
    private ISupportedLanguagesWindowService supportedLanguagesWindowService;
    private SuggestEnablingLanguagesNotification testSubject;

    [TestInitialize]
    public void TestInitialize()
    {
        notificationService = Substitute.For<INotificationService>();
        enabledLanguagesService = Substitute.For<IEnabledLanguagesService>();
        disabledNotificationsStorage = Substitute.For<IDisabledNotificationsStorage>();
        activeConfigScopeTracker = Substitute.For<IActiveConfigScopeTracker>();
        supportedLanguagesWindowService = Substitute.For<ISupportedLanguagesWindowService>();
        activeConfigScopeTracker.Current.Returns(new ConfigurationScope(ConfigurationScopeId));
        enabledLanguagesService.GetDisabledStandaloneLanguages(Arg.Any<IEnumerable<Language>>()).Returns(callInfo => callInfo.Arg<IEnumerable<Language>>().ToList());
        testSubject = new SuggestEnablingLanguagesNotification(notificationService, enabledLanguagesService, disabledNotificationsStorage, activeConfigScopeTracker, supportedLanguagesWindowService);
    }

    [TestMethod]
    public void MefCtor_CheckIsExported() =>
        MefTestHelpers.CheckTypeCanBeImported<SuggestEnablingLanguagesNotification, ISuggestEnablingLanguagesNotification>(
            MefTestHelpers.CreateExport<INotificationService>(),
            MefTestHelpers.CreateExport<IEnabledLanguagesService>(),
            MefTestHelpers.CreateExport<IDisabledNotificationsStorage>(),
            MefTestHelpers.CreateExport<IActiveConfigScopeTracker>(),
            MefTestHelpers.CreateExport<ISupportedLanguagesWindowService>());

    [TestMethod]
    public void MefCtor_CheckIsSingleton() => MefTestHelpers.CheckIsSingletonMefComponent<SuggestEnablingLanguagesNotification>();

    [TestMethod]
    public void Suggest_ShowsOneNotificationListingLanguages_WithTheThreeActionsInOrder()
    {
        testSubject.Suggest(ConfigurationScopeId, [Language.JS, Language.CSS]);

        notificationService.Received(1).ShowNotification(Arg.Is<Notification>(notification =>
            notification.Id == "SuggestEnablingLanguages"
            && notification.Message == "We detected the usage of CSS and JavaScript. Would you like to enable these languages for analysis?"
            && notification.ShowOncePerSession == false
            && notification.CloseOnSolutionClose
            && notification.Actions.Select(action => action.CommandText).SequenceEqual(new[]
            {
                "Enable",
                "Manage languages",
                CoreStrings.Notifications_DontShowAgainAction
            })));
    }

    [TestMethod]
    public void Suggest_ThreeLanguages_AreSortedAndJoinedWithCommasAndAnd()
    {
        testSubject.Suggest(ConfigurationScopeId, [Language.JS, Language.CS, Language.CSS]);

        notificationService.Received(1).ShowNotification(Arg.Is<Notification>(notification =>
            notification.Message == "We detected the usage of C#, CSS and JavaScript. Would you like to enable these languages for analysis?"));
    }

    [TestMethod]
    public void Suggest_AsksTheServiceForTheLanguagesThatCanBeEnabled()
    {
        enabledLanguagesService.GetDisabledStandaloneLanguages(Arg.Any<IEnumerable<Language>>()).Returns([Language.JS]);

        testSubject.Suggest(ConfigurationScopeId, [Language.JAVA, Language.JS]);

        enabledLanguagesService.Received(1).GetDisabledStandaloneLanguages(Arg.Is<IEnumerable<Language>>(languages => languages.SequenceEqual(new[] { Language.JAVA, Language.JS })));
        notificationService.Received(1).ShowNotification(Arg.Is<Notification>(notification =>
            notification.Message == string.Format(Strings.SuggestEnablingLanguages_MessageSingle, "JavaScript")));
    }

    [TestMethod]
    public void Suggest_WhenNoLanguageCanBeEnabled_DoesNotShowNotification()
    {
        enabledLanguagesService.GetDisabledStandaloneLanguages(Arg.Any<IEnumerable<Language>>()).Returns([]);

        testSubject.Suggest(ConfigurationScopeId, [Language.JAVA, Language.JS]);

        notificationService.DidNotReceive().ShowNotification(Arg.Any<INotification>());
    }

    [TestMethod]
    public void Suggest_NoLanguages_DoesNotShowNotification()
    {
        testSubject.Suggest(ConfigurationScopeId, []);

        notificationService.DidNotReceive().ShowNotification(Arg.Any<INotification>());
    }

    [TestMethod]
    public void Suggest_ConfigurationScopeIsNotTheActiveOne_DoesNotShowNotification()
    {
        testSubject.Suggest("another scope", [Language.JS]);

        notificationService.DidNotReceive().ShowNotification(Arg.Any<INotification>());
    }

    [TestMethod]
    public void Suggest_NoActiveConfigurationScope_DoesNotShowNotification()
    {
        activeConfigScopeTracker.Current.Returns((ConfigurationScope)null);

        testSubject.Suggest(ConfigurationScopeId, [Language.JS]);

        notificationService.DidNotReceive().ShowNotification(Arg.Any<INotification>());
    }

    [TestMethod]
    public void Suggest_SkipsLanguagesTheUserDoesNotWantToBeAskedAbout()
    {
        disabledNotificationsStorage.IsNotificationDisabled("SuggestEnablingLanguages.CSS").Returns(true);

        testSubject.Suggest(ConfigurationScopeId, [Language.CSS, Language.JS]);

        notificationService.Received(1).ShowNotification(Arg.Is<Notification>(notification =>
            notification.Message == string.Format(Strings.SuggestEnablingLanguages_MessageSingle, "JavaScript")));
    }

    [TestMethod]
    public void Suggest_AllLanguagesDisabledByTheUser_DoesNotShowNotification()
    {
        disabledNotificationsStorage.IsNotificationDisabled("SuggestEnablingLanguages.JS").Returns(true);

        testSubject.Suggest(ConfigurationScopeId, [Language.JS]);

        notificationService.DidNotReceive().ShowNotification(Arg.Any<INotification>());
    }

    [TestMethod]
    public void EnableAction_EnablesTheSuggestedLanguages()
    {
        testSubject.Suggest(ConfigurationScopeId, [Language.JAVA, Language.JS]);
        var notification = GetShownNotification();

        notification.Actions.Single(action => action.CommandText == Strings.SuggestEnablingLanguages_Enable).Action(notification);

        enabledLanguagesService.Received(1).EnableLanguages(Arg.Is<IReadOnlyCollection<Language>>(languages => languages.SequenceEqual(new[] { Language.JAVA, Language.JS })));
        disabledNotificationsStorage.DidNotReceive().DisableNotification(Arg.Any<string>());
    }

    [TestMethod]
    public void ManageLanguagesAction_OpensTheWindow()
    {
        testSubject.Suggest(ConfigurationScopeId, [Language.JS]);
        var notification = GetShownNotification();

        notification.Actions.Single(action => action.CommandText == Strings.SuggestEnablingLanguages_ManageLanguages).Action(notification);

        supportedLanguagesWindowService.Received(1).Show();
        enabledLanguagesService.DidNotReceive().EnableLanguages(Arg.Any<IReadOnlyCollection<Language>>());
        disabledNotificationsStorage.DidNotReceive().DisableNotification(Arg.Any<string>());
    }

    [TestMethod]
    public void DontShowAgainAction_DisablesTheSuggestionOfEachLanguage()
    {
        testSubject.Suggest(ConfigurationScopeId, [Language.CSS, Language.JS]);
        var notification = GetShownNotification();

        notification.Actions.Single(action => action.CommandText == CoreStrings.Notifications_DontShowAgainAction).Action(notification);

        disabledNotificationsStorage.Received(1).DisableNotification("SuggestEnablingLanguages.CSS");
        disabledNotificationsStorage.Received(1).DisableNotification("SuggestEnablingLanguages.JS");
        enabledLanguagesService.DidNotReceive().EnableLanguages(Arg.Any<IReadOnlyCollection<Language>>());
    }

    [TestMethod]
    public void ClosingTheBar_DoesNotDisableTheSuggestions()
    {
        testSubject.Suggest(ConfigurationScopeId, [Language.JS]);
        var notification = GetShownNotification();

        notification.OnClose?.Invoke();

        disabledNotificationsStorage.DidNotReceive().DisableNotification(Arg.Any<string>());
    }

    private Notification GetShownNotification() => (Notification)notificationService.ReceivedCalls().Single(call => call.GetMethodInfo().Name == nameof(INotificationService.ShowNotification)).GetArguments()[0];
}
