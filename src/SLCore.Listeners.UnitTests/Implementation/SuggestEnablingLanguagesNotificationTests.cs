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

using SonarLint.VisualStudio.Core.Notifications;
using SonarLint.VisualStudio.Integration.Resources;
using SonarLint.VisualStudio.Integration.SupportedLanguages;
using SonarLint.VisualStudio.SLCore.Common.Models;
using SonarLint.VisualStudio.SLCore.Configuration;
using SonarLint.VisualStudio.SLCore.Listener.Languages;

namespace SonarLint.VisualStudio.SLCore.Listeners.UnitTests.Implementation;

[TestClass]
public class SuggestEnablingLanguagesNotificationTests
{
    private const string ConfigurationScopeId = "scope";

    private INotificationService notificationService;
    private IEnabledLanguagesService enabledLanguagesService;
    private ISLCoreLanguageProvider languageProvider;
    private SuggestEnablingLanguagesNotification testSubject;

    [TestInitialize]
    public void TestInitialize()
    {
        notificationService = Substitute.For<INotificationService>();
        enabledLanguagesService = Substitute.For<IEnabledLanguagesService>();
        languageProvider = Substitute.For<ISLCoreLanguageProvider>();
        languageProvider.LanguagesInStandaloneMode.Returns(new[] { Language.JS, Language.CSS, Language.CS });
        enabledLanguagesService.EffectiveEnabledLanguages().Returns(Array.Empty<Language>());
        testSubject = new SuggestEnablingLanguagesNotification(notificationService, enabledLanguagesService, languageProvider);
    }

    [TestMethod]
    public void MefCtor_CheckIsExported() =>
        MefTestHelpers.CheckTypeCanBeImported<SuggestEnablingLanguagesNotification, ISuggestEnablingLanguagesNotification>(
            MefTestHelpers.CreateExport<INotificationService>(),
            MefTestHelpers.CreateExport<IEnabledLanguagesService>(),
            MefTestHelpers.CreateExport<ISLCoreLanguageProvider>());

    [TestMethod]
    public void MefCtor_CheckIsSingleton() => MefTestHelpers.CheckIsSingletonMefComponent<SuggestEnablingLanguagesNotification>();

    [TestMethod]
    public void Suggest_ShowsOneNotificationListingLanguages_WithEnableAction()
    {
        testSubject.Suggest(ConfigurationScopeId, [Language.CSS, Language.JS], LanguageEnablementTrigger.FILE_OPENED);

        notificationService.Received(1).ShowNotification(Arg.Is<VisualStudio.Core.Notifications.Notification>(notification =>
            notification.Message == string.Format(Strings.SuggestEnablingLanguages_Message, "CSS, JavaScript")
            && notification.Actions.Select(action => action.CommandText).SequenceEqual(new[]
            {
                Strings.SuggestEnablingLanguages_Enable,
                Strings.SuggestEnablingLanguages_DontShowAgain
            })));
    }

    [TestMethod]
    public void Suggest_SkipsDismissedLanguages()
    {
        enabledLanguagesService.IsDismissed(Language.CSS).Returns(true);

        testSubject.Suggest(ConfigurationScopeId, [Language.CSS, Language.JS], LanguageEnablementTrigger.PROJECT_FILES);

        notificationService.Received(1).ShowNotification(Arg.Is<VisualStudio.Core.Notifications.Notification>(notification =>
            notification.Message == string.Format(Strings.SuggestEnablingLanguages_Message, "JavaScript")));
    }

    [TestMethod]
    public void Suggest_AllLanguagesDismissed_DoesNotShowNotification()
    {
        enabledLanguagesService.IsDismissed(Language.JS).Returns(true);

        testSubject.Suggest(ConfigurationScopeId, [Language.JS], LanguageEnablementTrigger.PROJECT_FILES);

        notificationService.DidNotReceive().ShowNotification(Arg.Any<INotification>());
    }

    [TestMethod]
    public void EnableAction_UnionsLanguagesIntoTheSavedSet()
    {
        testSubject.Suggest(ConfigurationScopeId, [Language.JAVA, Language.JS], LanguageEnablementTrigger.FILE_OPENED);
        var notification = (VisualStudio.Core.Notifications.Notification)notificationService.ReceivedCalls().Single().GetArguments()[0];

        notification.Actions.Single(action => action.CommandText == Strings.SuggestEnablingLanguages_Enable).Action(notification);
        notification.OnClose?.Invoke();

        enabledLanguagesService.Received(1).EnableLanguages(Arg.Is<IReadOnlyCollection<Language>>(languages => languages.SequenceEqual(new[] { Language.JS })));
        enabledLanguagesService.DidNotReceive().Dismiss(Arg.Any<IReadOnlyCollection<Language>>());
    }

    [TestMethod]
    public void DontShowAgain_PersistsDismissedLanguageNames()
    {
        testSubject.Suggest(ConfigurationScopeId, [Language.CSS, Language.JS], LanguageEnablementTrigger.PROJECT_FILES);
        var notification = (VisualStudio.Core.Notifications.Notification)notificationService.ReceivedCalls().Single().GetArguments()[0];

        notification.Actions.Single(action => action.CommandText == Strings.SuggestEnablingLanguages_DontShowAgain).Action(notification);

        enabledLanguagesService.Received(1).Dismiss(Arg.Is<IReadOnlyCollection<Language>>(languages =>
            languages.SequenceEqual(new[] { Language.CSS, Language.JS })));
        enabledLanguagesService.DidNotReceive().EnableLanguages(Arg.Any<IReadOnlyCollection<Language>>());
    }

    [TestMethod]
    public void ClosingTheBar_DoesNotDismissTheLanguages()
    {
        testSubject.Suggest(ConfigurationScopeId, [Language.JS], LanguageEnablementTrigger.FILE_OPENED);
        var notification = (VisualStudio.Core.Notifications.Notification)notificationService.ReceivedCalls().Single().GetArguments()[0];

        notification.OnClose?.Invoke();

        enabledLanguagesService.DidNotReceive().Dismiss(Arg.Any<IReadOnlyCollection<Language>>());
    }

    [TestMethod]
    public void Suggest_SkipsLanguagesThatAreNotStandalone()
    {
        testSubject.Suggest(ConfigurationScopeId, [Language.JAVA, Language.JS], LanguageEnablementTrigger.PROJECT_FILES);

        notificationService.Received(1).ShowNotification(Arg.Is<VisualStudio.Core.Notifications.Notification>(notification =>
            notification.Message == string.Format(Strings.SuggestEnablingLanguages_Message, "JavaScript")));
    }

    [TestMethod]
    public void Suggest_SkipsLanguagesThatAreAlreadyEnabled()
    {
        enabledLanguagesService.EffectiveEnabledLanguages().Returns(new[] { Language.JS });

        testSubject.Suggest(ConfigurationScopeId, [Language.JS, Language.CSS], LanguageEnablementTrigger.FILE_OPENED);

        notificationService.Received(1).ShowNotification(Arg.Is<VisualStudio.Core.Notifications.Notification>(notification =>
            notification.Message == string.Format(Strings.SuggestEnablingLanguages_Message, "CSS")));
    }

    [TestMethod]
    public void Suggest_WhenNoLanguageWouldBeAdded_DoesNotShowNotification()
    {
        enabledLanguagesService.EffectiveEnabledLanguages().Returns(new[] { Language.JS });

        testSubject.Suggest(ConfigurationScopeId, [Language.JAVA, Language.JS, Language.JS], LanguageEnablementTrigger.PROJECT_FILES);

        notificationService.DidNotReceive().ShowNotification(Arg.Any<INotification>());
    }
}
