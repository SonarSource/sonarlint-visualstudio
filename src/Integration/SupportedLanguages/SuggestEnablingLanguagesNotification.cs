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

using System.ComponentModel.Composition;
using SonarLint.VisualStudio.Core;
using SonarLint.VisualStudio.Core.ConfigurationScope;
using SonarLint.VisualStudio.Core.Notifications;
using SonarLint.VisualStudio.Integration.Resources;
using SonarLint.VisualStudio.SLCore.Common.Helpers;
using SonarLint.VisualStudio.SLCore.Configuration;
using Language = SonarLint.VisualStudio.SLCore.Common.Models.Language;

namespace SonarLint.VisualStudio.Integration.SupportedLanguages;

public interface ISuggestEnablingLanguagesNotification
{
    void Suggest(string configurationScopeId, IReadOnlyCollection<Language> languages);
}

[Export(typeof(ISuggestEnablingLanguagesNotification))]
[PartCreationPolicy(CreationPolicy.Shared)]
[method: ImportingConstructor]
internal sealed class SuggestEnablingLanguagesNotification(
    INotificationService notificationService,
    IEnabledLanguagesService enabledLanguagesService,
    IDisabledNotificationsStorage disabledNotificationsStorage,
    IActiveConfigScopeTracker activeConfigScopeTracker,
    ISupportedLanguagesWindowService supportedLanguagesWindowService) : ISuggestEnablingLanguagesNotification
{
    private const string NotificationId = "SuggestEnablingLanguages";

    public void Suggest(string configurationScopeId, IReadOnlyCollection<Language> languages)
    {
        if (languages == null || languages.Count == 0 || activeConfigScopeTracker.Current?.Id != configurationScopeId)
        {
            return;
        }

        var pending = enabledLanguagesService
            .GetDisabledStandaloneLanguages(languages)
            .Where(language => !disabledNotificationsStorage.IsNotificationDisabled(GetDontShowAgainId(language)))
            .ToList();

        if (pending.Count == 0)
        {
            return;
        }

        var notification = new Notification(
            id: NotificationId,
            message: GetMessage(pending),
            actions:
            [
                new NotificationAction(Strings.SuggestEnablingLanguages_Enable, _ => enabledLanguagesService.EnableLanguages(pending), true),
                new NotificationAction(Strings.SuggestEnablingLanguages_ManageLanguages, _ => supportedLanguagesWindowService.Show(), true),
                new NotificationAction(CoreStrings.Notifications_DontShowAgainAction, _ => DontShowAgain(pending), true)
            ],
            showOncePerSession: false);

        notificationService.ShowNotification(notification);
    }

    private void DontShowAgain(IEnumerable<Language> languages)
    {
        foreach (var language in languages)
        {
            disabledNotificationsStorage.DisableNotification(GetDontShowAgainId(language));
        }
    }

    private static string GetDontShowAgainId(Language language) => $"{NotificationId}.{language}";

    private static string GetMessage(IReadOnlyCollection<Language> languages)
    {
        var names = languages.Select(DisplayName).OrderBy(name => name, StringComparer.OrdinalIgnoreCase).ToList();
        if (names.Count == 1)
        {
            return string.Format(Strings.SuggestEnablingLanguages_MessageSingle, names[0]);
        }

        var list = string.Format(Strings.SuggestEnablingLanguages_ListEnd, string.Join(", ", names.Take(names.Count - 1)), names[names.Count - 1]);
        return string.Format(Strings.SuggestEnablingLanguages_MessageMultiple, list);
    }

    private static string DisplayName(Language language)
    {
        var coreLanguage = language.ConvertToCoreLanguage();
        return coreLanguage.Equals(SonarLint.VisualStudio.Core.Language.Unknown) ? language.ToString() : coreLanguage.Name;
    }
}
