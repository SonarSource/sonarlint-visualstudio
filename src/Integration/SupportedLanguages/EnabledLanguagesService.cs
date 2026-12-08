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
using Microsoft.VisualStudio.Threading;
using SonarLint.VisualStudio.Core;
using SonarLint.VisualStudio.SLCore;
using SonarLint.VisualStudio.SLCore.Configuration;
using SonarLint.VisualStudio.SLCore.Core;
using SonarLint.VisualStudio.SLCore.Service.Plugin;
using Language = SonarLint.VisualStudio.SLCore.Common.Models.Language;
using ErrorHandler = Microsoft.VisualStudio.ErrorHandler;

namespace SonarLint.VisualStudio.Integration.SupportedLanguages;

[Export(typeof(IEnabledLanguagesService))]
[PartCreationPolicy(CreationPolicy.Shared)]
[method: ImportingConstructor]
internal sealed class EnabledLanguagesService(
    ISonarLintSettings settings,
    ISLCoreLanguageProvider languageProvider,
    ISLCoreServiceProvider serviceProvider,
    IThreadHandling threadHandling,
    ILogger logger) : IEnabledLanguagesService
{
    public IReadOnlyCollection<Language> EffectiveEnabledLanguages() => CurrentOrCatalog();

    public void SetLanguageEnabled(Language language, bool enabled)
    {
        var next = CurrentOrCatalog();
        if (enabled)
        {
            next.Add(language);
        }
        else
        {
            next.Remove(language);
        }

        PersistAndSend(next);
    }

    public void SaveSelection(IReadOnlyCollection<Language> selected) => PersistAndSend(new HashSet<Language>(selected));

    private HashSet<Language> CurrentOrCatalog()
    {
        var standalone = Standalone();
        var stored = EnabledLanguagesSerializer.Deserialize(settings.EnabledLanguages);
        if (stored == null)
        {
            return standalone;
        }

        return stored.Where(standalone.Contains).ToHashSet();
    }

    private HashSet<Language> Standalone() => languageProvider.LanguagesInStandaloneMode.ToHashSet();

    private void PersistAndSend(HashSet<Language> languages)
    {
        var standalone = Standalone();
        languages.RemoveWhere(language => !standalone.Contains(language));
        if (languages.Count == standalone.Count)
        {
            settings.EnabledLanguages = null;
            Send(null);
            return;
        }

        settings.EnabledLanguages = EnabledLanguagesSerializer.Serialize(languages);
        Send(languages.OrderBy(language => language.ToString(), StringComparer.Ordinal).ToList());
    }

    private void Send(IReadOnlyCollection<Language> enabledLanguages) =>
        threadHandling.RunOnBackgroundThread(() =>
        {
            try
            {
                if (!serviceProvider.TryGetTransientService(out IPluginSLCoreService pluginService))
                {
                    logger.WriteLine(SLCoreStrings.ServiceProviderNotInitialized);
                    return;
                }

                pluginService.SetEnabledLanguages(new SetEnabledLanguagesParams(enabledLanguages));
            }
            catch (Exception e) when (!ErrorHandler.IsCriticalException(e))
            {
                logger.WriteLine("{0}", e);
            }
        }).Forget();
}
