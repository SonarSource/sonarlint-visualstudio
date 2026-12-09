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
using SonarLint.VisualStudio.Integration.WPF;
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

    public ObservableCollection<PluginStatusDisplay> AllPlugins { get; } = new ();

    public ObservableCollection<PluginStatusDisplay> DisplayedPlugins { get; } = new ();

    public ObservableCollection<SupportedLanguageRowViewModel> LanguageRows { get; } = new ();

    public RelayCommand ApplyCommand { get; }

    public bool HasPendingChanges => !pendingSelection.SetEquals(savedSelection);

    public string PremiumPluginsTooltip
    {
        get
        {
            var names = string.Join(", ", AllPlugins
                .Where(p => p.State == PluginStateDto.PREMIUM)
                .Select(p => p.PluginName)
                .Distinct());
            return names.Length == 0 ? string.Empty : string.Format(Strings.PluginStatuses_PremiumPluginsTooltip, names);
        }
    }
    public string FailedPluginsTooltip =>
        string.Join(", ", AllPlugins
            .Where(p => p.State == PluginStateDto.FAILED)
            .Select(p => p.PluginName));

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
        SupportedLanguagesDialogDependencies dependencies,
        ISLCoreLanguageProvider languageProvider,
        IEnabledLanguagesService enabledLanguagesService)
    {
        pluginStatusesStore = dependencies.PluginStatusesStore;
        activeConfigScopeTracker = dependencies.ActiveConfigScopeTracker;
        slCoreHandler = dependencies.SlCoreHandler;
        serverConnectionsRepository = dependencies.ServerConnectionsRepository;
        connectedModeUiManager = dependencies.ConnectedModeUiManager;
        threadHandling = dependencies.ThreadHandling;
        telemetryManager = dependencies.TelemetryManager;
        this.enabledLanguagesService = enabledLanguagesService;
        standaloneLanguages = languageProvider.LanguagesInStandaloneMode.ToHashSet();
        savedSelection = enabledLanguagesService.EffectiveEnabledLanguages().ToHashSet();
        pendingSelection = savedSelection.ToHashSet();
        ApplyCommand = new RelayCommand(Apply, () => HasPendingChanges);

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
        OnPendingSelectionChanged();
    }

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
        AllPlugins.Clear();
        foreach (var plugin in pluginStatusesStore.GetAll())
        {
            AllPlugins.Add(plugin);
        }

        DisplayedPlugins.Clear();
        foreach (var plugin in AllPlugins.Where(IsDisplayed))
        {
            DisplayedPlugins.Add(plugin);
        }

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
        var rows = DisplayedPlugins
            .Select(plugin => new SupportedLanguageRowViewModel(
                plugin,
                SetPendingLanguageEnabled,
                IsStandalone(plugin),
                plugin.Language is { } language && pendingSelection.Contains(language)))
            .OrderBy(row => !IsStandalone(row.Plugin))
            .ThenBy(row => !(row.Plugin.Language is { } language && savedSelection.Contains(language)))
            .ThenBy(row => row.PluginName, StringComparer.OrdinalIgnoreCase)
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
    private bool IsDisplayed(PluginStatusDisplay plugin) =>
        DisplayedStates.Contains(plugin.State)
        || (plugin.State == PluginStateDto.PREMIUM && plugin.Language is not null && !IsStandalone(plugin));

    private bool IsStandalone(PluginStatusDisplay plugin) => plugin.Language is { } language && standaloneLanguages.Contains(language);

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

        OnPendingSelectionChanged();
    }

    private void OnPendingSelectionChanged()
    {
        RaisePropertyChanged(nameof(HasPendingChanges));
        ApplyCommand.RequeryCanExecute();
    }

    private ConnectionBannerState GetConnectionBannerState(ConfigurationScope configScope)
    {
        if (AllPlugins.Any(p => p.State == PluginStateDto.FAILED))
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

internal sealed record SupportedLanguagesDialogDependencies(
    IPluginStatusesStore PluginStatusesStore,
    IActiveConfigScopeTracker ActiveConfigScopeTracker,
    ISLCoreHandler SlCoreHandler,
    IServerConnectionsRepository ServerConnectionsRepository,
    IConnectedModeUIManager ConnectedModeUiManager,
    IThreadHandling ThreadHandling,
    ITelemetryManager TelemetryManager);
