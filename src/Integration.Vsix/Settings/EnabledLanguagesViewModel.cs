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
using System.Windows.Input;
using SonarLint.VisualStudio.Core;
using SonarLint.VisualStudio.Core.WPF;
using SonarLint.VisualStudio.Integration.SupportedLanguages;
using SonarLint.VisualStudio.Integration.WPF;
using SonarLint.VisualStudio.SLCore;
using SonarLint.VisualStudio.SLCore.Configuration;
using SonarLint.VisualStudio.SLCore.Core;
using SonarLint.VisualStudio.SLCore.Service.Plugin;
using SonarLint.VisualStudio.SLCore.Service.Plugin.Models;
using Language = SonarLint.VisualStudio.SLCore.Common.Models.Language;
using ErrorHandler = Microsoft.VisualStudio.ErrorHandler;

namespace SonarLint.VisualStudio.Integration.Vsix.Settings;

internal sealed class EnabledLanguagesViewModel : ViewModelBase, IDisposable
{
    private readonly IEnabledLanguagesService enabledLanguagesService;
    private readonly ISLCoreLanguageProvider languageProvider;
    private readonly IPluginStatusesStore pluginStatusesStore;
    private readonly ISLCoreServiceProvider serviceProvider;
    private readonly IThreadHandling threadHandling;
    private readonly ILogger logger;
    private EnabledLanguagesModel model;
    private bool subscribed;

    public EnabledLanguagesViewModel(
        IEnabledLanguagesService enabledLanguagesService,
        ISLCoreLanguageProvider languageProvider,
        IPluginStatusesStore pluginStatusesStore,
        ISLCoreServiceProvider serviceProvider,
        IThreadHandling threadHandling,
        ILogger logger)
    {
        this.enabledLanguagesService = enabledLanguagesService;
        this.languageProvider = languageProvider;
        this.pluginStatusesStore = pluginStatusesStore;
        this.serviceProvider = serviceProvider;
        this.threadHandling = threadHandling;
        this.logger = logger;
    }

    public static string Disclaimer => EnabledLanguagesModel.Disclaimer;

    public ObservableCollection<EnabledLanguageRowViewModel> Rows { get; } = new();

    public void Load()
    {
        if (!subscribed)
        {
            pluginStatusesStore.StandalonePluginStatusesChanged += OnStandaloneStatusesChanged;
            subscribed = true;
        }

        model = new EnabledLanguagesModel(languageProvider.LanguagesInStandaloneMode, enabledLanguagesService.EffectiveEnabledLanguages());
        Show(pluginStatusesStore.GetStandaloneStatuses());
    }

    public void Apply()
    {
        if (model == null || !model.IsSelectionChanged())
        {
            return;
        }

        enabledLanguagesService.SaveSelection(model.SelectedLanguages());
        Load();
    }

    public void SetChecked(Language language, bool value)
    {
        if (model == null || !model.SetChecked(language, value))
        {
            return;
        }

        Rows.FirstOrDefault(row => row.Language == language)?.CopyFrom(model.Row(language));
    }

    public void Retry(Language language)
    {
        var row = model?.Row(language);
        if (row == null || !row.CanRetry)
        {
            return;
        }

        threadHandling.Run(async () =>
        {
            try
            {
                await threadHandling.SwitchToBackgroundThread();
                if (!serviceProvider.TryGetTransientService(out IPluginSLCoreService pluginService))
                {
                    logger.WriteLine(SLCoreStrings.ServiceProviderNotInitialized);
                    return 0;
                }

                pluginService.RetryDownload(new RetryDownloadParams(null, language));
            }
            catch (Exception exception) when (!ErrorHandler.IsCriticalException(exception))
            {
                logger.WriteLine("{0}", exception);
            }

            return 0;
        });
    }

    public void Dispose()
    {
        if (!subscribed)
        {
            return;
        }

        pluginStatusesStore.StandalonePluginStatusesChanged -= OnStandaloneStatusesChanged;
        subscribed = false;
    }

    private void OnStandaloneStatusesChanged(object sender, EventArgs e) =>
        threadHandling.RunOnUIThread(() => Show(pluginStatusesStore.GetStandaloneStatuses()));

    private void Show(IReadOnlyList<PluginStatusDto> statuses)
    {
        if (model == null)
        {
            return;
        }

        model.Show(statuses);
        Rows.Clear();
        foreach (var row in model.Rows())
        {
            Rows.Add(new EnabledLanguageRowViewModel(this, row));
        }
    }
}

internal sealed class EnabledLanguageRowViewModel : ViewModelBase
{
    private readonly EnabledLanguagesViewModel owner;
    private bool updating;
    private bool isChecked;
    private bool isEditable;
    private bool isConnectedOnly;
    private string name;
    private string statusLabel;
    private EnabledLanguageTone tone;
    private EnabledLanguagePending pending;
    private string pendingText;
    private bool canRetry;

    public EnabledLanguageRowViewModel(EnabledLanguagesViewModel owner, EnabledLanguageRow row)
    {
        this.owner = owner;
        Language = row.Language;
        RetryCommand = new RelayCommand(() => owner.Retry(Language));
        CopyFrom(row);
    }

    public Language Language { get; }

    public ICommand RetryCommand { get; }

    public string Name
    {
        get => name;
        private set => SetAndRaisePropertyChanged(ref name, value);
    }

    public bool IsChecked
    {
        get => isChecked;
        set
        {
            if (updating || isChecked == value)
            {
                return;
            }

            if (!IsEditable)
            {
                RaisePropertyChanged(nameof(IsChecked));
                return;
            }

            isChecked = value;
            RaisePropertyChanged(nameof(IsChecked));
            owner.SetChecked(Language, value);
        }
    }

    public bool IsEditable
    {
        get => isEditable;
        private set => SetAndRaisePropertyChanged(ref isEditable, value);
    }

    public bool IsConnectedOnly
    {
        get => isConnectedOnly;
        private set => SetAndRaisePropertyChanged(ref isConnectedOnly, value);
    }

    public string StatusLabel
    {
        get => statusLabel;
        private set => SetAndRaisePropertyChanged(ref statusLabel, value);
    }

    public EnabledLanguageTone Tone
    {
        get => tone;
        private set => SetAndRaisePropertyChanged(ref tone, value);
    }

    public EnabledLanguagePending Pending
    {
        get => pending;
        private set => SetAndRaisePropertyChanged(ref pending, value);
    }

    public string PendingText
    {
        get => pendingText;
        private set => SetAndRaisePropertyChanged(ref pendingText, value);
    }

    public bool HasPending => Pending != EnabledLanguagePending.None;

    public bool CanRetry
    {
        get => canRetry;
        private set => SetAndRaisePropertyChanged(ref canRetry, value);
    }

    public void CopyFrom(EnabledLanguageRow row)
    {
        if (row == null)
        {
            return;
        }

        updating = true;
        try
        {
            Name = row.Name;
            IsEditable = row.IsEditable;
            IsConnectedOnly = row.IsConnectedOnly;
            StatusLabel = row.StatusLabel;
            Tone = row.Tone;
            Pending = row.Pending;
            PendingText = row.PendingText;
            CanRetry = row.CanRetry;
            isChecked = row.IsChecked;
            RaisePropertyChanged(nameof(IsChecked));
            RaisePropertyChanged(nameof(HasPending));
        }
        finally
        {
            updating = false;
        }
    }
}
