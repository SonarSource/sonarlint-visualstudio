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
using SonarLint.VisualStudio.Core.Notifications;
using SonarLint.VisualStudio.Integration.Resources;
using SonarLint.VisualStudio.Integration.SupportedLanguages;
using SonarLint.VisualStudio.SLCore.Common.Helpers;
using SonarLint.VisualStudio.SLCore.Common.Models;
using SonarLint.VisualStudio.SLCore.Configuration;
using SonarLint.VisualStudio.SLCore.Listener.Languages;

namespace SonarLint.VisualStudio.SLCore.Listeners.Implementation;

internal interface ISuggestEnablingLanguagesNotification
{
    void Suggest(string configurationScopeId, IReadOnlyCollection<Language> languages, LanguageEnablementTrigger trigger);
}

[Export(typeof(ISuggestEnablingLanguagesNotification))]
[PartCreationPolicy(CreationPolicy.Shared)]
[method: ImportingConstructor]
internal sealed class SuggestEnablingLanguagesNotification(
    INotificationService notificationService,
    IEnabledLanguagesService enabledLanguagesService,
    ISLCoreLanguageProvider languageProvider,
    // Lazy: the window service needs the SLCore handler, which needs the listeners, so importing it eagerly would be a cycle MEF rejects
    Lazy<ISupportedLanguagesWindowService> supportedLanguagesWindowService) : ISuggestEnablingLanguagesNotification
{
    public void Suggest(string configurationScopeId, IReadOnlyCollection<Language> languages, LanguageEnablementTrigger trigger)
    {
        if (languages == null || languages.Count == 0)
        {
            return;
        }

        var standalone = languageProvider.LanguagesInStandaloneMode.ToHashSet();
        var enabled = enabledLanguagesService.EffectiveEnabledLanguages().ToHashSet();
        var pending = languages
            .Where(language => standalone.Contains(language) && !enabled.Contains(language) && !enabledLanguagesService.IsDismissed(language))
            .Distinct()
            .ToList();

        if (pending.Count == 0)
        {
            return;
        }

        var notification = new VisualStudio.Core.Notifications.Notification(
            id: $"SuggestEnablingLanguages.{configurationScopeId}.{trigger}.{string.Join(".", pending)}",
            message: GetMessage(pending),
            actions:
            [
                new NotificationAction(Strings.SuggestEnablingLanguages_Enable, _ => enabledLanguagesService.EnableLanguages(pending), true),
                new NotificationAction(Strings.SuggestEnablingLanguages_ManageLanguages, _ => supportedLanguagesWindowService.Value.Show(), true),
                new NotificationAction(Strings.SuggestEnablingLanguages_DontShowAgain, _ => enabledLanguagesService.Dismiss(pending), true)
            ],
            showOncePerSession: false,
            closeOnSolutionClose: false);

        notificationService.ShowNotification(notification);
    }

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
