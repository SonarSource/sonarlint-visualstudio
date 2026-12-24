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

using System.Collections.ObjectModel;
using Microsoft.VisualStudio.Threading;
using SonarLint.VisualStudio.ConnectedMode.UI;
using SonarLint.VisualStudio.Core;
using SonarLint.VisualStudio.Core.Binding;
using SonarLint.VisualStudio.Core.ConfigurationScope;
using SonarLint.VisualStudio.Core.Telemetry;
using SonarLint.VisualStudio.Core.WPF;
using SonarLint.VisualStudio.Integration.SupportedLanguages;
using SonarLint.VisualStudio.Integration.Vsix.Resources;
using SonarLint.VisualStudio.SLCore;
using SonarLint.VisualStudio.SLCore.Configuration;
using SonarLint.VisualStudio.SLCore.Service.Plugin.Models;
using Language = SonarLint.VisualStudio.SLCore.Common.Models.Language;

namespace SonarLint.VisualStudio.Integration.Vsix.SupportedLanguages;

internal enum ConnectionBannerState
{
    NoConnection,
    NotBound,
    Hidden,
    PluginFailed
}

internal sealed class SupportedLanguagesDialogViewModel : ViewModelBase, IDisposable
{
    private static readonly HashSet<PluginStateDto> DisplayedStates =
    [
        PluginStateDto.ACTIVE,
        PluginStateDto.SYNCED,
        PluginStateDto.DOWNLOADING,
        PluginStateDto.FAILED,
        PluginStateDto.DISABLED
    ];

    private readonly IPluginStatusesStore pluginStatusesStore;
    private readonly IActiveConfigScopeTracker activeConfigScopeTracker;
    private readonly ISLCoreHandler slCoreHandler;
    private readonly IServerConnectionsRepository serverConnectionsRepository;
    private readonly IConnectedModeUIManager connectedModeUiManager;
    private readonly IThreadHandling threadHandling;
    private readonly ITelemetryManager telemetryManager;
    private readonly IEnabledLanguagesService enabledLanguagesService;
    private readonly HashSet<Language> standaloneLanguages;
    private readonly HashSet<Language> pendingSelection;
    private HashSet<Language> savedSelection;

    private IReadOnlyCollection<PluginStatusDto> allPlugins = [];

    public ObservableCollection<SupportedLanguageRowViewModel> LanguageRows { get; } = new ();

    public bool HasPendingChanges => !pendingSelection.SetEquals(savedSelection);

    public string PremiumPluginsTooltip
    {
        get
        {
            var names = string.Join(", ", allPlugins
                .Where(p => p.state == PluginStateDto.PREMIUM)
                .Select(p => p.pluginName)
                .Distinct());
            return names.Length == 0 ? string.Empty : string.Format(Strings.PluginStatuses_PremiumPluginsTooltip, names);
        }
    }
    public string FailedPluginsTooltip =>
        string.Join(", ", allPlugins
            .Where(p => p.state == PluginStateDto.FAILED)
            .Select(p => p.pluginName));

    public ConnectionBannerState BannerState { get; private set; }
    public bool IsBannerError => BannerState == ConnectionBannerState.PluginFailed;
    public bool IsBannerPromotion => BannerState == ConnectionBannerState.NotBound || BannerState == ConnectionBannerState.NoConnection;
    public string PromotionBannerButtonText => BannerState switch
        {
            ConnectionBannerState.NotBound => Strings.PluginStatuses_BannerBindProjectButton,
            ConnectionBannerState.NoConnection => Strings.PluginStatuses_BannerSetUpConnectionButton,
            _ => string.Empty
        };

    public SupportedLanguagesDialogViewModel(
        IPluginStatusesStore pluginStatusesStore,
        IActiveConfigScopeTracker activeConfigScopeTracker,
        ISLCoreHandler slCoreHandler,
        IServerConnectionsRepository serverConnectionsRepository,
        IConnectedModeUIManager connectedModeUiManager,
        IThreadHandling threadHandling,
        ITelemetryManager telemetryManager,
        IEnabledLanguagesService enabledLanguagesService)
    {
        this.pluginStatusesStore = pluginStatusesStore;
        this.activeConfigScopeTracker = activeConfigScopeTracker;
        this.slCoreHandler = slCoreHandler;
        this.serverConnectionsRepository = serverConnectionsRepository;
        this.connectedModeUiManager = connectedModeUiManager;
        this.threadHandling = threadHandling;
        this.telemetryManager = telemetryManager;
        this.enabledLanguagesService = enabledLanguagesService;
        standaloneLanguages = enabledLanguagesService.StandaloneLanguages.ToHashSet();
        savedSelection = enabledLanguagesService.EffectiveEnabledLanguages().ToHashSet();
        pendingSelection = savedSelection.ToHashSet();

        // The dialog is sized to its content, so the rows must be there before it is shown
        UpdatePlugins();

        pluginStatusesStore.PluginStatusesChanged += PluginStatusesStore_PluginStatusesChanged;
        serverConnectionsRepository.ConnectionChanged += ServerConnectionsRepository_ConnectionChanged;
        activeConfigScopeTracker.CurrentConfigurationScopeChanged += ActiveConfigScopeTracker_CurrentConfigurationScopeChanged;

        UpdateFullStateAsync().Forget();
    }

    public void SetUpConnection()
    {
        telemetryManager.SupportedLanguagesPanelCtaClicked();
        connectedModeUiManager.ShowManageBindingDialogAsync().Forget();
    }

    public void Apply()
    {
        if (!HasPendingChanges)
        {
            return;
        }

        enabledLanguagesService.SaveSelection(pendingSelection.ToList());
        savedSelection = pendingSelection.ToHashSet();
        RebuildLanguageRows();
        RaisePropertyChanged(nameof(HasPendingChanges));
    }

    public void RetryDownload(Language language) => enabledLanguagesService.RetryDownload(language);

    public void RestartBackend()
    {
        slCoreHandler.ForceRestartSloop();
        pluginStatusesStore.Clear();
    }

    public void Dispose()
    {
        pluginStatusesStore.PluginStatusesChanged -= PluginStatusesStore_PluginStatusesChanged;
        serverConnectionsRepository.ConnectionChanged -= ServerConnectionsRepository_ConnectionChanged;
        activeConfigScopeTracker.CurrentConfigurationScopeChanged -= ActiveConfigScopeTracker_CurrentConfigurationScopeChanged;
    }

    private void PluginStatusesStore_PluginStatusesChanged(object sender, EventArgs e) => UpdateFullStateAsync().Forget();

    private void ServerConnectionsRepository_ConnectionChanged(object sender, EventArgs e) => UpdateFullStateAsync().Forget();

    private void ActiveConfigScopeTracker_CurrentConfigurationScopeChanged(object sender, EventArgs e) => UpdateFullStateAsync().Forget();

    private async Task UpdateFullStateAsync()
    {
        ConfigurationScope configScope = null;

        await threadHandling.RunOnBackgroundThread(() =>
        {
            configScope = activeConfigScopeTracker.Current;
        });

        await threadHandling.RunOnUIThreadAsync(() =>
        {
            UpdatePlugins();
            UpdateBannerState(configScope);
        });
    }

    private void UpdateBannerState(ConfigurationScope configScope)
    {
        BannerState = GetConnectionBannerState(configScope);

        RaisePropertyChanged(nameof(BannerState));
        RaisePropertyChanged(nameof(IsBannerError));
        RaisePropertyChanged(nameof(IsBannerPromotion));
        RaisePropertyChanged(nameof(PromotionBannerButtonText));
    }

    private void UpdatePlugins()
    {
        allPlugins = pluginStatusesStore.GetAll();
        RebuildLanguageRows();
        RaisePropertyChanged(nameof(PremiumPluginsTooltip));
        RaisePropertyChanged(nameof(FailedPluginsTooltip));
    }

    /// <summary>
    /// Same order as the IntelliJ plugin: languages only available when connected last, then the languages that were enabled
    /// when the selection was last loaded or applied, then by name. Toggling a checkbox does not move a row.
    /// </summary>
    private void RebuildLanguageRows()
    {
        var rows = allPlugins
            .Where(IsDisplayed)
            .OrderBy(plugin => !IsStandalone(plugin))
            .ThenBy(plugin => !savedSelection.Contains(plugin.language))
            .ThenBy(plugin => plugin.pluginName, StringComparer.OrdinalIgnoreCase)
            .Select(plugin => new SupportedLanguageRowViewModel(
                plugin,
                SetPendingLanguageEnabled,
                IsStandalone(plugin),
                pendingSelection.Contains(plugin.language)))
            .ToList();

        LanguageRows.Clear();
        foreach (var row in rows)
        {
            LanguageRows.Add(row);
        }
    }

    /// <summary>
    /// Without a connection the backend reports the languages only available when connected as PREMIUM:
    /// they are still listed, flagged as such. A PREMIUM standalone language has nothing to show.
    /// </summary>
    private bool IsDisplayed(PluginStatusDto plugin) =>
        DisplayedStates.Contains(plugin.state)
        || (plugin.state == PluginStateDto.PREMIUM && !IsStandalone(plugin));

    private bool IsStandalone(PluginStatusDto plugin) => standaloneLanguages.Contains(plugin.language);

    private void SetPendingLanguageEnabled(Language language, bool enabled)
    {
        if (enabled)
        {
            pendingSelection.Add(language);
        }
        else
        {
            pendingSelection.Remove(language);
        }

        RaisePropertyChanged(nameof(HasPendingChanges));
    }

    private ConnectionBannerState GetConnectionBannerState(ConfigurationScope configScope)
    {
        if (allPlugins.Any(p => p.state == PluginStateDto.FAILED))
        {
            return ConnectionBannerState.PluginFailed;
        }
        // If no solution is open OR a project is bound
        if (configScope is null or { SonarProjectId: not null })
        {
            return ConnectionBannerState.Hidden;
        }
        if (serverConnectionsRepository.TryGetAll(out var connections) && connections.Count > 0)
        {
            return ConnectionBannerState.NotBound;
        }
        return ConnectionBannerState.NoConnection;
    }
}
