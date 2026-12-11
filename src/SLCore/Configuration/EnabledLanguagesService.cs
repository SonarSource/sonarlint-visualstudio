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
using SonarLint.VisualStudio.Core.ConfigurationScope;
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
    private readonly IActiveConfigScopeTracker activeConfigScopeTracker;
    private readonly IThreadHandling threadHandling;
    private readonly ILogger logger;
    private readonly object sendLock = new();

    [ImportingConstructor]
    public EnabledLanguagesService(
        ISonarLintSettings settings,
        ISLCoreLanguageProvider languageProvider,
        ISLCoreServiceProvider serviceProvider,
        IActiveConfigScopeTracker activeConfigScopeTracker,
        IThreadHandling threadHandling,
        ILogger logger)
    {
        this.settings = settings;
        this.languageProvider = languageProvider;
        this.serviceProvider = serviceProvider;
        this.activeConfigScopeTracker = activeConfigScopeTracker;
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
        var enabled = EffectiveEnabledLanguages().ToHashSet();
        var newLanguages = OnlyStandalone(languages);
        if (newLanguages.IsSubsetOf(enabled))
        {
            return;
        }

        enabled.UnionWith(newLanguages);
        SaveSelection(enabled);
    }

    public IReadOnlyCollection<Language> GetDisabledStandaloneLanguages(IEnumerable<Language> languages)
    {
        var enabled = EffectiveEnabledLanguages();
        return OnlyStandalone(languages).Where(language => !enabled.Contains(language)).ToList();
    }

    // The only place where languages are checked against the standalone ones, for the defaults, the stored selection and a new selection. Also removes duplicates.
    private HashSet<Language> OnlyStandalone(IEnumerable<Language> languages)
    {
        var standalone = languageProvider.LanguagesInStandaloneMode.ToHashSet();
        return languages.Where(standalone.Contains).ToHashSet();
    }

    public void RetryDownload(Language language) =>
        CallPluginService(pluginService => pluginService.RetryDownload(new RetryDownloadParams(activeConfigScopeTracker.Current?.Id, language)));

    // The selection is read under the lock so that concurrent saves reach SLCore in the order they were stored.
    private void Send() =>
        CallPluginService(pluginService => pluginService.SetStandaloneEnabledLanguages(new SetStandaloneEnabledLanguagesParams(EffectiveEnabledLanguages())));

    private void CallPluginService(Action<IPluginSLCoreService> call) =>
        threadHandling.RunOnBackgroundThread(() =>
        {
            lock (sendLock)
            {
                try
                {
                    if (!serviceProvider.TryGetTransientService(out IPluginSLCoreService? pluginService))
                    {
                        logger.WriteLine(SLCoreStrings.ServiceProviderNotInitialized);
                        return;
                    }

                    call(pluginService);
                }
                catch (Exception e) when (!ErrorHandler.IsCriticalException(e))
                {
                    logger.WriteLine("{0}", e);
                }
            }
        }).Forget();
}
