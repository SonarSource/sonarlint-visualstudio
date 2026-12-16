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

using System.ComponentModel;
using NSubstitute.ClearExtensions;
using SonarLint.VisualStudio.Core;
using SonarLint.VisualStudio.Core.ConfigurationScope;
using SonarLint.VisualStudio.IssueVisualization.Security.ReportView;
using SonarLint.VisualStudio.IssueVisualization.Security.ReportView.Filters;
using SonarLint.VisualStudio.TestInfrastructure;

namespace SonarLint.VisualStudio.IssueVisualization.Security.UnitTests.ReportView.Filters;

[TestClass]
public class ReportViewFilterViewModelTest
{
    private IFocusOnNewCodeServiceUpdater focusOnNewCodeService;
    private IActiveConfigScopeTracker activeConfigScopeTracker;
    private NoOpThreadHandler threadHandling;
    private ReportViewFilterViewModel testSubject;

    [TestInitialize]
    public void TestInitialize()
    {
        focusOnNewCodeService = Substitute.For<IFocusOnNewCodeServiceUpdater>();
        activeConfigScopeTracker = Substitute.For<IActiveConfigScopeTracker>();
        activeConfigScopeTracker.AreHotspotsAvailable.Returns(true);
        CreateTestSubject();
    }

    private void CreateTestSubject()
    {
        threadHandling = Substitute.ForPartsOf<NoOpThreadHandler>();
        testSubject = new ReportViewFilterViewModel(focusOnNewCodeService, activeConfigScopeTracker, threadHandling);
    }

    [TestMethod]
    public void Ctor_HotspotsAvailable_AllFiltersAreAvailable()
    {
        testSubject.AreHotspotsAvailable.Should().BeTrue();
        testSubject.IssueTypeFilters.Should().OnlyContain(x => x.IsAvailable);
    }

    [TestMethod]
    public void Ctor_HotspotsNotAvailable_MakesHotspotsFilterUnavailableImmediately()
    {
        activeConfigScopeTracker.AreHotspotsAvailable.Returns(false);

        CreateTestSubject();

        testSubject.AreHotspotsAvailable.Should().BeFalse();
        testSubject.IssueTypeFilters.Single(x => x.IssueType == IssueType.SecurityHotspot).IsAvailable.Should().BeFalse();
        testSubject.IssueTypeFilters.Where(x => x.IssueType != IssueType.SecurityHotspot).Should().OnlyContain(x => x.IsAvailable);
    }

    [TestMethod]
    public void ConfigurationScopeChanged_HotspotsBecomeUnavailable_UpdatesFilterAndRaisesEvent()
    {
        var eventHandler = Substitute.For<EventHandler>();
        testSubject.HotspotsAvailabilityChanged += eventHandler;

        RaiseScopeChanged(areHotspotsAvailable: false);

        testSubject.AreHotspotsAvailable.Should().BeFalse();
        eventHandler.Received(1).Invoke(testSubject, EventArgs.Empty);
    }

    [TestMethod]
    public void ConfigurationScopeChanged_AvailabilityDoesNotChange_DoesNotRaiseEvent()
    {
        var eventHandler = Substitute.For<EventHandler>();
        testSubject.HotspotsAvailabilityChanged += eventHandler;

        RaiseScopeChanged(areHotspotsAvailable: true);

        eventHandler.DidNotReceiveWithAnyArgs().Invoke(default, default);
    }

    [TestMethod]
    public void ConfigurationScopeChanged_HotspotsAvailableAgain_MakesHotspotsFilterAvailable()
    {
        RaiseScopeChanged(areHotspotsAvailable: false);

        RaiseScopeChanged(areHotspotsAvailable: true);

        testSubject.AreHotspotsAvailable.Should().BeTrue();
    }

    [TestMethod]
    public void ConfigurationScopeChanged_UsesTheAvailabilityWhenTheCallbackRuns()
    {
        var uiCallbacks = new List<Action>();
        var deferredThreadHandling = Substitute.For<IThreadHandling>();
        deferredThreadHandling.RunOnUIThreadAsync(Arg.Do<Action>(uiCallbacks.Add)).Returns(Task.CompletedTask);
        testSubject = new ReportViewFilterViewModel(focusOnNewCodeService, activeConfigScopeTracker, deferredThreadHandling);
        activeConfigScopeTracker.AreHotspotsAvailable.Returns(true);
        activeConfigScopeTracker.CurrentConfigurationScopeChanged += Raise.EventWith(new ConfigurationScopeChangedEventArgs(false));
        activeConfigScopeTracker.AreHotspotsAvailable.Returns(false);
        activeConfigScopeTracker.CurrentConfigurationScopeChanged += Raise.EventWith(new ConfigurationScopeChangedEventArgs(false));

        uiCallbacks.ForEach(callback => callback());

        testSubject.AreHotspotsAvailable.Should().BeFalse();
    }

    [TestMethod]
    public void Dispose_UnsubscribesFromConfigurationScopeChanges()
    {
        var eventHandler = Substitute.For<EventHandler>();
        testSubject.HotspotsAvailabilityChanged += eventHandler;

        testSubject.Dispose();
        RaiseScopeChanged(areHotspotsAvailable: false);

        activeConfigScopeTracker.Received(1).CurrentConfigurationScopeChanged -= Arg.Any<EventHandler<ConfigurationScopeChangedEventArgs>>();
        eventHandler.DidNotReceiveWithAnyArgs().Invoke(default, default);
    }

    private void RaiseScopeChanged(bool areHotspotsAvailable)
    {
        activeConfigScopeTracker.AreHotspotsAvailable.Returns(areHotspotsAvailable);
        activeConfigScopeTracker.CurrentConfigurationScopeChanged += Raise.EventWith(new ConfigurationScopeChangedEventArgs(false));
    }

    [TestMethod]
    public void Ctor_InitializesLocationFilters()
    {
        testSubject.LocationFilters.Should().HaveCount(2);
        testSubject.LocationFilters[0].LocationFilter.Should().Be(LocationFilter.CurrentDocument);
        testSubject.LocationFilters[0].DisplayName.Should().Be(Resources.HotspotsControl_CurrentDocumentFilter);
        testSubject.LocationFilters[1].LocationFilter.Should().Be(LocationFilter.OpenDocuments);
        testSubject.LocationFilters[1].DisplayName.Should().Be(Resources.HotspotsControl_OpenDocumentsFilter);

        testSubject.SelectedLocationFilter.Should().NotBeNull();
        testSubject.SelectedLocationFilter.LocationFilter.Should().Be(LocationFilter.OpenDocuments);

        testSubject.ShowAdvancedFilters.Should().BeFalse();
    }

    [TestMethod]
    public void Ctor_InitializesIssueTypeFilters()
    {
        testSubject.IssueTypeFilters.Should().HaveCount(4);
        testSubject.IssueTypeFilters[0].IssueType.Should().Be(IssueType.Issue);
        testSubject.IssueTypeFilters[1].IssueType.Should().Be(IssueType.SecurityHotspot);
        testSubject.IssueTypeFilters[2].IssueType.Should().Be(IssueType.TaintVulnerability);
        testSubject.IssueTypeFilters[3].IssueType.Should().Be(IssueType.DependencyRisk);

        testSubject.IssueTypeFilters.All(x => x.IsSelected).Should().BeTrue();
    }

    [TestMethod]
    public void Ctor_InitializesStatusFilters()
    {
        testSubject.StatusFilters.Should().BeEquivalentTo(
        [
            DisplayStatus.Open,
            DisplayStatus.Resolved,
            DisplayStatus.Any
        ], options => options.WithStrictOrdering());

        testSubject.SelectedStatusFilter.Should().Be(DisplayStatus.Open);
    }

    [TestMethod]
    public void Ctor_InitializesSeverityFilters()
    {
        testSubject.SeverityFilters.Should().BeEquivalentTo(
        [
            DisplaySeverity.Blocker,
            DisplaySeverity.High,
            DisplaySeverity.Medium,
            DisplaySeverity.Low,
            DisplaySeverity.Info,
        ], options => options.WithStrictOrdering());

        testSubject.SelectedSeverityFilter.Should().Be(DisplaySeverity.Info);
    }

    [TestMethod]
    public void Ctor_SubscribesForNewCodeUpdatesAndWaitsForServiceInitialization()
    {
        focusOnNewCodeService.ClearSubstitute();
        var eventHandler = Substitute.For<PropertyChangedEventHandler>();
        var tcs = new TaskCompletionSource<byte>();
        focusOnNewCodeService.InitializationProcessor.InitializeAsync().Returns(tcs.Task);

        CreateTestSubject();
        testSubject.PropertyChanged += eventHandler;
        tcs.SetResult(0);

        focusOnNewCodeService.Received(1).Changed += Arg.Any<EventHandler<NewCodeStatusChangedEventArgs>>();
        focusOnNewCodeService.Received().InitializationProcessor.InitializeAsync();
        eventHandler.Received(1).Invoke(Arg.Any<object>(), Arg.Is<PropertyChangedEventArgs>(p => p.PropertyName == nameof(testSubject.SelectedNewCodeFilter)));
    }

    [TestMethod]
    public void SelectedLocationFilter_RaisesEvents()
    {
        var eventHandler = Substitute.For<PropertyChangedEventHandler>();
        testSubject.PropertyChanged += eventHandler;

        testSubject.SelectedLocationFilter = testSubject.LocationFilters[1];

        eventHandler.Received(1).Invoke(Arg.Any<object>(), Arg.Is<PropertyChangedEventArgs>(p => p.PropertyName == nameof(testSubject.SelectedLocationFilter)));
    }

    [TestMethod]
    public void ShowAdvancedFilters_RaisesEvents()
    {
        var eventHandler = Substitute.For<PropertyChangedEventHandler>();
        testSubject.PropertyChanged += eventHandler;

        testSubject.ShowAdvancedFilters = true;

        eventHandler.Received(1).Invoke(Arg.Any<object>(), Arg.Is<PropertyChangedEventArgs>(p => p.PropertyName == nameof(testSubject.ShowAdvancedFilters)));
    }

    [TestMethod]
    public void SelectedStatusFilter_RaisesEvents()
    {
        var eventHandler = Substitute.For<PropertyChangedEventHandler>();
        testSubject.PropertyChanged += eventHandler;

        testSubject.SelectedStatusFilter = DisplayStatus.Open;

        eventHandler.Received(1).Invoke(Arg.Any<object>(), Arg.Is<PropertyChangedEventArgs>(p => p.PropertyName == nameof(testSubject.SelectedStatusFilter)));
    }

    [TestMethod]
    public void SelectedSeverityFilter_RaisesEvents()
    {
        var eventHandler = Substitute.For<PropertyChangedEventHandler>();
        testSubject.PropertyChanged += eventHandler;

        testSubject.SelectedSeverityFilter = DisplaySeverity.Info;

        eventHandler.Received(1).Invoke(Arg.Any<object>(), Arg.Is<PropertyChangedEventArgs>(p => p.PropertyName == nameof(testSubject.SelectedSeverityFilter)));
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void SelectedNewCodeFilter_DoesNotRaiseEventsDirectly(bool focusOnNewCodeState)
    {
        var eventHandler = Substitute.For<PropertyChangedEventHandler>();
        testSubject.PropertyChanged += eventHandler;

        testSubject.SelectedNewCodeFilter = focusOnNewCodeState;

        focusOnNewCodeService.Received().SetPreference(focusOnNewCodeState);
    }

    [TestMethod]
    public void SelectedNewCodeFilter_FocusOnNewCodeUpdated_RaisesEvent()
    {
        var eventHandler = Substitute.For<PropertyChangedEventHandler>();
        testSubject.PropertyChanged += eventHandler;
        threadHandling.ClearReceivedCalls();

        focusOnNewCodeService.Changed += Raise.EventWith(new NewCodeStatusChangedEventArgs(new FocusOnNewCodeStatus(true)));

        threadHandling.Received(1).RunOnUIThreadAsync(Arg.Any<Action>());
        eventHandler.Received(1).Invoke(Arg.Any<object>(), Arg.Is<PropertyChangedEventArgs>(p => p.PropertyName == nameof(testSubject.SelectedNewCodeFilter)));
        eventHandler.Received(1).Invoke(Arg.Any<object>(), Arg.Is<PropertyChangedEventArgs>(p => p.PropertyName == nameof(testSubject.SelectedNewCodeFilterSupported)));
        eventHandler.Received(1).Invoke(Arg.Any<object>(), Arg.Is<PropertyChangedEventArgs>(p => p.PropertyName == nameof(testSubject.SelectedNewCodeFilterDescription)));
    }

    [TestMethod]
    [DataRow(true, true, "yes yes")]
    [DataRow(true, false, "yes no")]
    [DataRow(false, true, "no yes")]
    [DataRow(false, false, "no no")]
    public void SelectedNewCode_PropertiesReturnValueFromService(bool focusOnNewCodeState, bool isNewCodeSupportedState, string newCodeDescription)
    {
        focusOnNewCodeService.Current.Returns(new FocusOnNewCodeStatus(focusOnNewCodeState, isNewCodeSupportedState, newCodeDescription));

        testSubject.SelectedNewCodeFilter.Should().Be(focusOnNewCodeState);
        testSubject.SelectedNewCodeFilterSupported.Should().Be(isNewCodeSupportedState);
        testSubject.SelectedNewCodeFilterDescription.Should().Be(newCodeDescription);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void ClearAll_SetsAllFiltersToDefaultValued(bool focusOnNewCodeState)
    {
        focusOnNewCodeService.Current.Returns(new FocusOnNewCodeStatus(focusOnNewCodeState));
        testSubject.IssueTypeFilters.ToList().ForEach(vm => vm.IsSelected = false);
        testSubject.SelectedLocationFilter = testSubject.LocationFilters.Single(f => f.LocationFilter == LocationFilter.CurrentDocument);
        testSubject.SelectedSeverityFilter = DisplaySeverity.Info;
        testSubject.SelectedStatusFilter = DisplayStatus.Resolved;
        testSubject.SelectedNewCodeFilter = true;

        testSubject.ClearAllFilters();

        testSubject.IssueTypeFilters.All(vm => vm.IsSelected).Should().BeTrue();
        testSubject.SelectedLocationFilter.LocationFilter.Should().Be(LocationFilter.OpenDocuments);
        testSubject.SelectedSeverityFilter.Should().Be(DisplaySeverity.Info);
        testSubject.SelectedStatusFilter.Should().Be(DisplayStatus.Open);
        testSubject.SelectedNewCodeFilter.Should().Be(focusOnNewCodeState);
    }

    [TestMethod]
    public void Dispose_Unsubscribes()
    {
        testSubject.Dispose();

        focusOnNewCodeService.Received().Changed -= Arg.Any<EventHandler<NewCodeStatusChangedEventArgs>>();
    }
}
