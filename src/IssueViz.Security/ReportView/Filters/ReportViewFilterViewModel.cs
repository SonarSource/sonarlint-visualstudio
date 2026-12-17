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
using SonarLint.VisualStudio.ConnectedMode.Hotspots;
using SonarLint.VisualStudio.Core;
using SonarLint.VisualStudio.Core.ConfigurationScope;
using SonarLint.VisualStudio.Core.WPF;

namespace SonarLint.VisualStudio.IssueVisualization.Security.ReportView.Filters;

/// <summary>
/// Used to display status info in the UI in a uniform way for different <see cref="IssueType"/>
/// </summary>
public enum DisplayStatus
{
    Open,
    Resolved,
    Any
}

internal sealed class ReportViewFilterViewModel : ViewModelBase, IDisposable
{
    private readonly IFocusOnNewCodeServiceUpdater focusOnNewCodeService;
    private readonly IHotspotsAvailabilityStore hotspotsAvailabilityStore;
    private readonly IThreadHandling threadHandling;
    private LocationFilterViewModel selectedLocationFilter;
    private DisplaySeverity selectedSeverityFilter = DisplaySeverity.Info;
    private DisplayStatus selectedStatusFilter = DisplayStatus.Open;
    private bool showAdvancedFilters;
    private bool disposed;

    public ObservableCollection<LocationFilterViewModel> LocationFilters { get; } =
    [
        new(LocationFilter.CurrentDocument, Resources.HotspotsControl_CurrentDocumentFilter),
        new(LocationFilter.OpenDocuments, Resources.HotspotsControl_OpenDocumentsFilter)
    ];
    public ObservableCollection<DisplayStatus> StatusFilters { get; } = new(Enum.GetValues(typeof(DisplayStatus)).Cast<DisplayStatus>());
    public ObservableCollection<DisplaySeverity> SeverityFilters { get; } = new(Enum.GetValues(typeof(DisplaySeverity)).Cast<DisplaySeverity>().Reverse());
    public ObservableCollection<IssueTypeFilterViewModel> IssueTypeFilters { get; } =
        new(Enum.GetValues(typeof(IssueType)).Cast<IssueType>().Select(x => new IssueTypeFilterViewModel(x)));

    public LocationFilterViewModel SelectedLocationFilter
    {
        get => selectedLocationFilter;
        set
        {
            selectedLocationFilter = value;
            RaisePropertyChanged();
        }
    }

    public DisplayStatus SelectedStatusFilter
    {
        get => selectedStatusFilter;
        set
        {
            selectedStatusFilter = value;
            RaisePropertyChanged();
        }
    }

    public bool SelectedNewCodeFilter
    {
        get => focusOnNewCodeService.Current.IsEnabled;
        set => focusOnNewCodeService.SetPreference(value);
    }

    public bool SelectedNewCodeFilterSupported
    {
        get => focusOnNewCodeService.Current.IsSupported;
    }

    public string SelectedNewCodeFilterDescription
    {
        get => focusOnNewCodeService.Current.Description;
    }

    public DisplaySeverity SelectedSeverityFilter
    {
        get => selectedSeverityFilter;
        set
        {
            selectedSeverityFilter = value;
            RaisePropertyChanged();
        }
    }

    public bool ShowAdvancedFilters
    {
        get => showAdvancedFilters;
        set
        {
            showAdvancedFilters = value;
            RaisePropertyChanged();
        }
    }

    /// <summary>
    /// Whether Security Hotspots are possible in the active configuration scope. Raised on the UI thread, only when the value changes.
    /// </summary>
    public event EventHandler HotspotsAvailabilityChanged;

    public bool AreHotspotsAvailable => HotspotsFilter.IsAvailable;

    private IssueTypeFilterViewModel HotspotsFilter => IssueTypeFilters.Single(x => x.IssueType == IssueType.SecurityHotspot);

    /// <summary>
    /// Whether issues of the given type can be shown at all. False hides the type's filter and its issues, whatever the filter selection is.
    /// </summary>
    public bool IsIssueTypeAvailable(IssueType issueType) => IssueTypeFilters.FirstOrDefault(x => x.IssueType == issueType)?.IsAvailable ?? true;

    public ReportViewFilterViewModel(IFocusOnNewCodeServiceUpdater focusOnNewCodeService, IHotspotsAvailabilityStore hotspotsAvailabilityStore, IThreadHandling threadHandling)
    {
        SelectedLocationFilter = GetDefaultLocationFilter();
        this.focusOnNewCodeService = focusOnNewCodeService;
        this.hotspotsAvailabilityStore = hotspotsAvailabilityStore;
        this.threadHandling = threadHandling;
        focusOnNewCodeService.Changed += FocusOnNewCodeService_Changed;
        hotspotsAvailabilityStore.AvailabilityChanged += HotspotsAvailabilityStore_AvailabilityChanged;
        HotspotsFilter.IsAvailable = hotspotsAvailabilityStore.AreAvailable;
        InitializeAsync().Forget();
    }

    // What the store says when the callback runs, not when the change happened, so a callback that comes late cannot bring back an older value
    private void HotspotsAvailabilityStore_AvailabilityChanged(object sender, EventArgs e) =>
        threadHandling.RunOnUIThreadAsync(() => SetHotspotsAvailable(hotspotsAvailabilityStore.AreAvailable)).Forget();

    private void SetHotspotsAvailable(bool areAvailable)
    {
        if (disposed || AreHotspotsAvailable == areAvailable)
        {
            return;
        }

        HotspotsFilter.IsAvailable = areAvailable;
        HotspotsAvailabilityChanged?.Invoke(this, EventArgs.Empty);
    }

    private async Task InitializeAsync()
    {
        await focusOnNewCodeService.InitializationProcessor.InitializeAsync();
        SelectedNewCodeFilterChanged();
    }

    private void FocusOnNewCodeService_Changed(object sender, NewCodeStatusChangedEventArgs e) =>
        threadHandling.RunOnUIThreadAsync(SelectedNewCodeFilterChanged).Forget();

    private void SelectedNewCodeFilterChanged()
    {
        RaisePropertyChanged(nameof(SelectedNewCodeFilter));
        RaisePropertyChanged(nameof(SelectedNewCodeFilterSupported));
        RaisePropertyChanged(nameof(SelectedNewCodeFilterDescription));
    }

    private LocationFilterViewModel GetDefaultLocationFilter() => LocationFilters.Single(x => x.LocationFilter == LocationFilter.OpenDocuments);

    public void ClearAllFilters()
    {
        IssueTypeFilters.ToList().ForEach(vm => vm.IsSelected = true);
        SelectedLocationFilter = GetDefaultLocationFilter();
        SelectedSeverityFilter = DisplaySeverity.Info;
        SelectedStatusFilter = DisplayStatus.Open;
    }

    public void Dispose()
    {
        disposed = true;
        focusOnNewCodeService.Changed -= FocusOnNewCodeService_Changed;
        hotspotsAvailabilityStore.AvailabilityChanged -= HotspotsAvailabilityStore_AvailabilityChanged;
    }
}
