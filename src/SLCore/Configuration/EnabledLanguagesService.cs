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
using SonarLint.VisualStudio.Integration;
using SonarLint.VisualStudio.SLCore.Core;
using SonarLint.VisualStudio.SLCore.Service.Plugin;
using Language = SonarLint.VisualStudio.SLCore.Common.Models.Language;

namespace SonarLint.VisualStudio.SLCore.Configuration;

[Export(typeof(IEnabledLanguagesService))]
[PartCreationPolicy(CreationPolicy.Shared)]
internal sealed class EnabledLanguagesService : IEnabledLanguagesService
{
    // Languages enabled when the user has never saved a selection. Only these analyzers are pulled by default.
    private static readonly Language[] DefaultLanguages = [Language.CS, Language.VBNET, Language.SECRETS];

    private readonly ISonarLintSettings settings;
    private readonly ISLCoreLanguageProvider languageProvider;
    private readonly ISLCoreServiceProvider serviceProvider;
    private readonly IThreadHandling threadHandling;
    private readonly ILogger logger;
    private readonly object sendLock = new();

    [ImportingConstructor]
    public EnabledLanguagesService(
        ISonarLintSettings settings,
        ISLCoreLanguageProvider languageProvider,
        ISLCoreServiceProvider serviceProvider,
        IThreadHandling threadHandling,
        ILogger logger)
    {
        this.settings = settings;
        this.languageProvider = languageProvider;
        this.serviceProvider = serviceProvider;
        this.threadHandling = threadHandling;
        this.logger = logger.ForContext(nameof(EnabledLanguagesService));
    }

    public IReadOnlyCollection<Language> StandaloneLanguages => languageProvider.LanguagesInStandaloneMode;

    public IReadOnlyCollection<Language> EffectiveEnabledLanguages()
    {
        var enabled = EnabledLanguagesSerializer.Deserialize(settings.EnabledLanguages) ?? DefaultLanguages;
        return OnlyStandalone(enabled);
    }

    public void SaveSelection(IReadOnlyCollection<Language> selected)
    {
        // The selection is always stored, even when it covers every standalone language: no stored value means the default languages.
        settings.EnabledLanguages = EnabledLanguagesSerializer.Serialize(OnlyStandalone(selected));
        Send();
    }

    public void EnableLanguages(IReadOnlyCollection<Language> languages)
    {
        var next = EffectiveEnabledLanguages().ToHashSet();
        foreach (var language in languages)
        {
            next.Add(language);
        }

        SaveSelection(next);
    }

    public bool IsDismissed(Language language) => Dismissed().Contains(language);

    public void Dismiss(IReadOnlyCollection<Language> languages)
    {
        var dismissed = Dismissed();
        foreach (var language in languages)
        {
            dismissed.Add(language);
        }

        settings.DismissedLanguageSuggestions = EnabledLanguagesSerializer.Serialize(dismissed);
    }

    private HashSet<Language> Dismissed() => EnabledLanguagesSerializer.Deserialize(settings.DismissedLanguageSuggestions)?.ToHashSet() ?? [];

    // The only place where languages are checked against the standalone ones, for the defaults, the stored selection and a new selection. Also removes duplicates.
    private HashSet<Language> OnlyStandalone(IEnumerable<Language> languages)
    {
        var standalone = languageProvider.LanguagesInStandaloneMode.ToHashSet();
        return languages.Where(standalone.Contains).ToHashSet();
    }

    private void Send() =>
        threadHandling.RunOnBackgroundThread(() =>
        {
            // The selection is read under the lock so that concurrent saves reach SLCore in the order they were stored.
            lock (sendLock)
            {
                try
                {
                    if (!serviceProvider.TryGetTransientService(out IPluginSLCoreService? pluginService))
                    {
                        logger.WriteLine(SLCoreStrings.ServiceProviderNotInitialized);
                        return;
                    }

                    pluginService.SetStandaloneEnabledLanguages(new SetStandaloneEnabledLanguagesParams(EffectiveEnabledLanguages()));
                }
                catch (Exception e) when (!ErrorHandler.IsCriticalException(e))
                {
                    logger.WriteLine("{0}", e);
                }
            }
        }).Forget();
}
