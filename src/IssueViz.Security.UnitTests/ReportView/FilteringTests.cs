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
using Microsoft.VisualStudio.Text;
using SonarLint.VisualStudio.ConnectedMode.Hotspots;
using SonarLint.VisualStudio.Core;
using SonarLint.VisualStudio.Core.ConfigurationScope;
using SonarLint.VisualStudio.Core.Analysis;
using SonarLint.VisualStudio.Core.Binding;
using SonarLint.VisualStudio.Core.Telemetry;
using SonarLint.VisualStudio.Infrastructure.VS;
using SonarLint.VisualStudio.Infrastructure.VS.DocumentEvents;
using SonarLint.VisualStudio.IssueVisualization.Editor;
using SonarLint.VisualStudio.IssueVisualization.IssueVisualizationControl.ViewModels.Commands;
using SonarLint.VisualStudio.IssueVisualization.Security.DependencyRisks;
using SonarLint.VisualStudio.IssueVisualization.Security.ReportView;
using SonarLint.VisualStudio.IssueVisualization.Security.ReportView.Filters;
using SonarLint.VisualStudio.IssueVisualization.Security.ReportView.Hotspots;
using SonarLint.VisualStudio.IssueVisualization.Security.ReportView.Issues;
using SonarLint.VisualStudio.IssueVisualization.Security.ReportView.Taints;
using SonarLint.VisualStudio.IssueVisualization.Selection;
using SonarLint.VisualStudio.TestInfrastructure;

namespace SonarLint.VisualStudio.IssueVisualization.Security.UnitTests.ReportView;

[TestClass]
public class FilteringTests
{
    private const string CsharpFilePath = "C:\\source\\myProj\\myFile.cs";
    private const string TsFilePath = "C:\\source\\myProj\\myTaint.ts";
    private const string CppFilePath = "C:\\source\\myProj\\myFile.cpp";
    private readonly IIssueViewModel csharpHotspotInfo = CreateMockedIssueViewModel(IssueType.SecurityHotspot, CsharpFilePath, DisplaySeverity.Info, DisplayStatus.Open, true);
    private readonly IIssueViewModel csharpTaintLow = CreateMockedIssueViewModel(IssueType.TaintVulnerability, CsharpFilePath, DisplaySeverity.Low, DisplayStatus.Resolved, false);
    private readonly IIssueViewModel tsHotspotMedium = CreateMockedIssueViewModel(IssueType.SecurityHotspot, TsFilePath, DisplaySeverity.Medium, DisplayStatus.Resolved, true);
    private readonly IIssueViewModel tsTaintHigh = CreateMockedIssueViewModel(IssueType.TaintVulnerability, TsFilePath, DisplaySeverity.High, DisplayStatus.Open, false);
    private readonly IIssueViewModel csharpIssueHigh = CreateMockedIssueViewModel(IssueType.Issue, CsharpFilePath, DisplaySeverity.High, DisplayStatus.Resolved, true);
    private readonly IIssueViewModel cppIssueMedium = CreateMockedIssueViewModel(IssueType.Issue, CppFilePath, DisplaySeverity.Medium, DisplayStatus.Open, false);
    private readonly DependencyRiskViewModel dependencyRisk = CreateDependencyRisk(severity: DependencyRiskImpactSeverity.Blocker, status: DependencyRiskStatus.Open);
    private IActiveDocumentLocator activeDocumentLocator;
    private IActiveDocumentTracker activeDocumentTracker;
    private IActiveSolutionBoundTracker activeSolutionBoundTracker;

    private IDependencyRisksReportViewModel dependencyRisksReportViewModel;
    private IDependencyRisksStore dependencyRisksStore;
    private PropertyChangedEventHandler eventHandler;
    private IHotspotsReportViewModel hotspotsReportViewModel;
    private IIssuesReportViewModel issuesReportViewModel;
    private ILocationNavigator locationNavigator;
    private INavigateToRuleDescriptionCommand navigateToRuleDescriptionCommand;
    private IIssueSelectionService selectionService;
    private ITaintsReportViewModel taintsReportViewModel;
    private IFileAwareTaintsReportViewModel fileAwareTaintsReportViewModel;
    private ITelemetryManager telemetryManager;
    private IDocumentTracker documentTracker;
    private IThreadHandling threadHandling;
    private ReportViewModel testSubject;
    private IFocusOnNewCodeServiceUpdater focusOnNewCodeService;
    private IHotspotsAvailabilityStore hotspotsAvailabilityStore;

    private readonly IIssueViewModel solutionTaint1 = CreateMockedIssueViewModel(IssueType.TaintVulnerability, null, DisplaySeverity.Medium, DisplayStatus.Open, false);
    private readonly IIssueViewModel solutionTaint2 = CreateMockedIssueViewModel(IssueType.TaintVulnerability, null, DisplaySeverity.High, DisplayStatus.Resolved, true);

    [TestInitialize]
    public void Initialize()
    {
        activeSolutionBoundTracker = Substitute.For<IActiveSolutionBoundTracker>();
        activeSolutionBoundTracker.CurrentConfiguration.Returns(BindingConfiguration.Standalone);
        dependencyRisksStore = Substitute.For<IDependencyRisksStore>();
        hotspotsReportViewModel = Substitute.For<IHotspotsReportViewModel>();
        taintsReportViewModel = Substitute.For<ITaintsReportViewModel>();
        fileAwareTaintsReportViewModel = Substitute.For<IFileAwareTaintsReportViewModel>();
        issuesReportViewModel = Substitute.For<IIssuesReportViewModel>();
        dependencyRisksReportViewModel = Substitute.For<IDependencyRisksReportViewModel>();
        navigateToRuleDescriptionCommand = Substitute.For<INavigateToRuleDescriptionCommand>();
        locationNavigator = Substitute.For<ILocationNavigator>();
        telemetryManager = Substitute.For<ITelemetryManager>();
        selectionService = Substitute.For<IIssueSelectionService>();
        activeDocumentLocator = Substitute.For<IActiveDocumentLocator>();
        activeDocumentTracker = Substitute.For<IActiveDocumentTracker>();
        eventHandler = Substitute.For<PropertyChangedEventHandler>();
        documentTracker = Substitute.For<IDocumentTracker>();
        threadHandling = Substitute.ForPartsOf<NoOpThreadHandler>();
        hotspotsReportViewModel.GetIssueViewModels().Returns([csharpHotspotInfo, tsHotspotMedium]);
        taintsReportViewModel.GetIssueViewModels().Returns([solutionTaint1, solutionTaint2]); // add solution-level taints
        fileAwareTaintsReportViewModel.GetIssueViewModels().Returns([csharpTaintLow, tsTaintHigh]);
        issuesReportViewModel.GetIssueViewModels().Returns([csharpIssueHigh, cppIssueMedium]);
        dependencyRisksReportViewModel.GetDependencyRiskViewModels().Returns([dependencyRisk]);
        focusOnNewCodeService = Substitute.For<IFocusOnNewCodeServiceUpdater>();
        focusOnNewCodeService.Current.Returns(new FocusOnNewCodeStatus(false));
        hotspotsAvailabilityStore = Substitute.For<IHotspotsAvailabilityStore>();
        hotspotsAvailabilityStore.AreAvailable.Returns(true);
        CreateTestSubject();
        ClearCallsForReportsViewModels();
    }

    [TestMethod]
    public void ApplyFilter_RaisesEvents()
    {
        eventHandler.ClearReceivedCalls();

        testSubject.ApplyFilter();

        VerifyHasGroupsUpdated();
    }

    [TestMethod]
    public void ApplyFilter_LocationFilterIsCurrentDocument_RemovesGroupsThatAreNotForTheCurrentDocument()
    {
        ApplyLocationFilter(LocationFilter.CurrentDocument);

        testSubject.ApplyFilter();

        VerifyOnlyGroupForCurrentDocumentIsShown();
    }

    [TestMethod]
    public void ApplyFilter_LocationFilterIsOpenDocuments_ShowsAllGroups()
    {
        ApplyLocationFilter(LocationFilter.OpenDocuments);

        testSubject.ApplyFilter();

        VerifyAllIssuesAreShown();
    }

    [TestMethod]
    public void ApplyFilter_LocationFilterChanged_ShowsGroupsCorrectly()
    {
        ApplyLocationFilter(LocationFilter.CurrentDocument);
        testSubject.ApplyFilter();
        VerifyOnlyGroupForCurrentDocumentIsShown();

        ApplyLocationFilter(LocationFilter.OpenDocuments);
        testSubject.ApplyFilter();
        VerifyAllIssuesAreShown();
    }

    [TestMethod]
    public void ActiveDocumentChanged_LocationFilterIsCurrentDocument_ReappliesFilter()
    {
        ApplyLocationFilter(LocationFilter.CurrentDocument);

        activeDocumentTracker.ActiveDocumentChanged += Raise.EventWith(new ActiveDocumentChangedEventArgs(MockTextDocument(TsFilePath)));

        testSubject.FilteredGroupViewModels.Should().HaveCount(1);
        VerifyIsExpectedGroup(TsFilePath, tsTaintHigh, tsHotspotMedium);
        VerifyHasGroupsUpdated();
    }

    [TestMethod]
    public void HotspotsNotAvailable_HidesHotspotsEvenWhenTheirFilterIsSelected()
    {
        SetIssueTypeFilter(IssueType.SecurityHotspot, isSelected: true);

        RaiseHotspotsAvailabilityChanged(areAvailable: false);

        testSubject.FilteredGroupViewModels.Should().HaveCount(4);
        VerifyIsExpectedGroup(null, dependencyRisk, solutionTaint1, solutionTaint2);
        VerifyIsExpectedGroup(CsharpFilePath, csharpTaintLow, csharpIssueHigh);
        VerifyIsExpectedGroup(TsFilePath, tsTaintHigh);
        VerifyIsExpectedGroup(CppFilePath, cppIssueMedium);
        testSubject.AllGroupViewModels.SelectMany(x => x.PreFilteredIssues).Should().NotContain(x => x.IssueType == IssueType.SecurityHotspot);
    }

    [TestMethod]
    public void HotspotsAvailableAgain_ShowsHotspots()
    {
        RaiseHotspotsAvailabilityChanged(areAvailable: false);

        RaiseHotspotsAvailabilityChanged(areAvailable: true);

        VerifyAllIssuesAreShown();
    }

    [TestMethod]
    public void ApplyFilter_IssueTypeFilterIsHotspot_FiltersIssuesInGroups()
    {
        ClearFilter();
        SetIssueTypeFilter(IssueType.SecurityHotspot, isSelected: true);

        testSubject.ApplyFilter();

        testSubject.FilteredGroupViewModels.Should().HaveCount(4);
        testSubject.FilteredGroupViewModels.Where(x => x.FilteredIssues.Any()).Should().HaveCount(2);
        VerifyIsExpectedGroup(TsFilePath, tsHotspotMedium);
        VerifyIsExpectedGroup(CsharpFilePath, csharpHotspotInfo);
    }

    [TestMethod]
    public void ApplyFilter_IssueTypeFilterIsHotspotAndTaint_FiltersIssuesInGroups()
    {
        ClearFilter();
        SetIssueTypeFilter(IssueType.SecurityHotspot, isSelected: true);
        SetIssueTypeFilter(IssueType.TaintVulnerability, isSelected: true);

        testSubject.ApplyFilter();

        testSubject.FilteredGroupViewModels.Should().HaveCount(4);
        testSubject.FilteredGroupViewModels.Where(x => x.FilteredIssues.Any()).Should().HaveCount(3);
        VerifyIsExpectedGroup(TsFilePath, tsHotspotMedium, tsTaintHigh);
        VerifyIsExpectedGroup(CsharpFilePath, csharpHotspotInfo, csharpTaintLow);
        VerifyIsExpectedGroup(null, solutionTaint1, solutionTaint2);
    }

    [TestMethod]
    public void ApplyFilter_IssueTypeFilterIsHotspotAndDependencyRisk_FiltersIssuesInGroups()
    {
        ClearFilter();
        SetIssueTypeFilter(IssueType.SecurityHotspot, isSelected: true);
        SetIssueTypeFilter(IssueType.DependencyRisk, isSelected: true);

        testSubject.ApplyFilter();

        testSubject.FilteredGroupViewModels.Should().HaveCount(4);
        VerifyIsExpectedGroup(TsFilePath, tsHotspotMedium);
        VerifyIsExpectedGroup(CsharpFilePath, csharpHotspotInfo);
        VerifyIsExpectedGroup(null, dependencyRisk);
    }

    [TestMethod]
    public void ApplyFilter_IssueTypeFilterIsTaint_FiltersIssuesInGroups()
    {
        ClearFilter();
        SetIssueTypeFilter(IssueType.TaintVulnerability, isSelected: true);

        testSubject.ApplyFilter();

        testSubject.FilteredGroupViewModels.Should().HaveCount(4);
        testSubject.FilteredGroupViewModels.Where(x => x.FilteredIssues.Any()).Should().HaveCount(3);
        VerifyIsExpectedGroup(TsFilePath, tsTaintHigh);
        VerifyIsExpectedGroup(CsharpFilePath, csharpTaintLow);
        VerifyIsExpectedGroup(null, solutionTaint1, solutionTaint2);
    }

    [TestMethod]
    public void ApplyFilter_IssueTypeFilterIsIssue_FiltersIssuesInGroups()
    {
        ClearFilter();
        SetIssueTypeFilter(IssueType.Issue, isSelected: true);

        testSubject.ApplyFilter();

        testSubject.FilteredGroupViewModels.Should().HaveCount(4);
        testSubject.FilteredGroupViewModels.Where(x => x.FilteredIssues.Any()).Should().HaveCount(2);
        VerifyIsExpectedGroup(CppFilePath, cppIssueMedium);
        VerifyIsExpectedGroup(CsharpFilePath, csharpIssueHigh);
    }

    [TestMethod]
    public void ApplyFilter_IssueTypeFilterIsTaintAndDependencyRisk_FiltersIssuesInGroups()
    {
        ClearFilter();
        SetIssueTypeFilter(IssueType.TaintVulnerability, isSelected: true);
        SetIssueTypeFilter(IssueType.DependencyRisk, isSelected: true);

        testSubject.ApplyFilter();

        testSubject.FilteredGroupViewModels.Should().HaveCount(4);
        VerifyIsExpectedGroup(TsFilePath, tsTaintHigh);
        VerifyIsExpectedGroup(CsharpFilePath, csharpTaintLow);
        VerifyIsExpectedGroup(null, dependencyRisk, solutionTaint1, solutionTaint2);
    }

    [TestMethod]
    public void ApplyFilter_IssueTypeFilterIsDependencyRisk_FiltersIssuesInGroups()
    {
        ClearFilter();
        SetIssueTypeFilter(IssueType.DependencyRisk, isSelected: true);

        testSubject.ApplyFilter();

        testSubject.FilteredGroupViewModels.Should().HaveCount(4);
        testSubject.FilteredGroupViewModels.Where(x => x.FilteredIssues.Any()).Should().HaveCount(1);
        VerifyIsExpectedGroup(null, dependencyRisk);
    }

    [TestMethod]
    [DataRow(DisplaySeverity.Info)]
    [DataRow(DisplaySeverity.Low)]
    [DataRow(DisplaySeverity.Medium)]
    [DataRow(DisplaySeverity.High)]
    [DataRow(DisplaySeverity.Blocker)]
    public void ApplyFilter_SeverityFilterSelected_ShowsOnlyRisksWithThatSeverityOrHigher(DisplaySeverity selectedSeverityFilter)
    {
        MockSeverityFilter(selectedSeverityFilter);

        testSubject.ApplyFilter();

        testSubject.FilteredGroupViewModels.Should().Contain(g => g.FilteredIssues.All(vm => vm.DisplaySeverity >= selectedSeverityFilter));
    }

    [TestMethod]
    public void ApplyFilter_SeverityFilterNotSelected_ShowsAllRisks()
    {
        MockSeverityFilter(displaySeverity: DisplaySeverity.Info);

        testSubject.ApplyFilter();

        VerifyAllIssuesAreShown();
    }

    [TestMethod]
    public void ApplyFilter_OpenStatusFilterSelected_ShowsOnlyRisksWithStatusOpen()
    {
        MockStatusFilter(DisplayStatus.Open);

        testSubject.ApplyFilter();

        testSubject.FilteredGroupViewModels.Should().HaveCount(4);
        testSubject.FilteredGroupViewModels.Should().Contain(g => g.FilteredIssues.All(vm => vm.Status == DisplayStatus.Open));
    }

    [TestMethod]
    public void ApplyFilter_ResolvedStatusFilterSelected_ShowsOnlyRisksWithStatusResolved()
    {
        MockStatusFilter(DisplayStatus.Resolved);

        testSubject.ApplyFilter();

        testSubject.FilteredGroupViewModels.Should().HaveCount(4);
        testSubject.FilteredGroupViewModels.Where(x => x.FilteredIssues.Any()).Should().HaveCount(3);
        testSubject.FilteredGroupViewModels.Should().Contain(g => g.FilteredIssues.Any() && g.FilteredIssues.All(vm => vm.Status == DisplayStatus.Resolved));
    }

    [TestMethod]
    public void ApplyFilter_StatusFilterNotSelected_ShowsAllRisks()
    {
        MockStatusFilter(displayStatus: DisplayStatus.Any);

        testSubject.ApplyFilter();

        VerifyAllIssuesAreShown();
    }

    [TestMethod]
    public void ApplyFilter_MixedFiltersOpenBlockerDependencyRisk_FiltersCorrectly()
    {
        ClearFilter();
        MockSeverityFilter(displaySeverity: DisplaySeverity.Blocker);
        MockStatusFilter(DisplayStatus.Open);
        SetIssueTypeFilter(IssueType.DependencyRisk, isSelected: true);

        testSubject.ApplyFilter();

        testSubject.FilteredGroupViewModels.Should().HaveCount(4);
        testSubject.FilteredGroupViewModels.Where(x => x.FilteredIssues.Any()).Should().HaveCount(1);
        testSubject.FilteredGroupViewModels.Should().Contain(g =>
            g.FilteredIssues.SingleOrDefault(vm => vm.DisplaySeverity == DisplaySeverity.Blocker && vm.Status == DisplayStatus.Open && vm.IssueType == IssueType.DependencyRisk) != null);
    }

    [TestMethod]
    public void ApplyFilter_MixedFiltersResolvedNewCode_FiltersCorrectly()
    {
        MockNewCodeFilter(true);
        MockStatusFilter(DisplayStatus.Resolved);

        testSubject.ApplyFilter();

        testSubject.FilteredGroupViewModels.Should().HaveCount(4);
        testSubject.FilteredGroupViewModels.Where(x => x.FilteredIssues.Any()).Should().HaveCount(3);
        testSubject.FilteredGroupViewModels
            .All(g =>
                !g.FilteredIssues.Any()
                || g.FilteredIssues.All(vm => vm.IsOnNewCode && vm.Status == DisplayStatus.Resolved))
            .Should().BeTrue();
    }

    [TestMethod]
    public void ApplyFilter_IsOnNewCode_FiltersIssuesInGroups()
    {
        MockNewCodeFilter(true);

        testSubject.ApplyFilter();

        testSubject.FilteredGroupViewModels.Should().HaveCount(4);
        testSubject.FilteredGroupViewModels.Where(x => x.FilteredIssues.Any()).Should().HaveCount(3);
        VerifyIsExpectedGroup(TsFilePath, tsHotspotMedium);
        VerifyIsExpectedGroup(CsharpFilePath, csharpIssueHigh, csharpHotspotInfo);
        VerifyIsExpectedGroup(null, dependencyRisk, solutionTaint2);
    }

    [TestMethod]
    public void ResetFilters_ResetsToDefaultFilters()
    {
        testSubject.ResetFilters();

        testSubject.FilteredGroupViewModels.Should().HaveCount(4);
        VerifyIsExpectedGroup(TsFilePath, tsTaintHigh);
        VerifyIsExpectedGroup(CsharpFilePath, csharpHotspotInfo);
        VerifyIsExpectedGroup(CppFilePath, cppIssueMedium);
        VerifyIsExpectedGroup(null, dependencyRisk, solutionTaint1);
    }

    [TestMethod]
    public void BindingChange_ResetsToDefaultFilters()
    {
        activeSolutionBoundTracker.SolutionBindingChanged += Raise.EventWith(new ActiveSolutionBindingEventArgs(BindingConfiguration.Standalone));

        testSubject.InitializeViewModels(); // todo https://sonarsource.atlassian.net/browse/SLVS-2620 binding change force clears issue list

        testSubject.FilteredGroupViewModels.Should().HaveCount(4);
        VerifyIsExpectedGroup(TsFilePath, tsTaintHigh);
        VerifyIsExpectedGroup(CsharpFilePath, csharpHotspotInfo);
        VerifyIsExpectedGroup(CppFilePath, cppIssueMedium);
        VerifyIsExpectedGroup(null, dependencyRisk, solutionTaint1);
    }

    [TestMethod]
    public void ActiveDocumentChanged_LocationFilterIsOpenDocumentsDocument_DoesNotReapply()
    {
        ApplyLocationFilter(LocationFilter.OpenDocuments);

        activeDocumentTracker.ActiveDocumentChanged += Raise.EventWith(new ActiveDocumentChangedEventArgs(MockTextDocument(TsFilePath)));

        eventHandler.DidNotReceiveWithAnyArgs().Invoke(default, default);
    }

    private void CreateTestSubject()
    {
        MockActiveDocument();
        var reportViewModel = new ReportViewModel(activeSolutionBoundTracker,
            navigateToRuleDescriptionCommand,
            locationNavigator,
            hotspotsReportViewModel,
            dependencyRisksReportViewModel,
            taintsReportViewModel,
            fileAwareTaintsReportViewModel,
            issuesReportViewModel,
            telemetryManager,
            selectionService,
            activeDocumentLocator,
            activeDocumentTracker,
            documentTracker,
            focusOnNewCodeService,
            hotspotsAvailabilityStore,
            threadHandling,
            MockableInitializationProcessor.CreateFactory<ServerViewModel>(Substitute.ForPartsOf<NoOpThreadHandler>(), Substitute.For<ILogger>()));
        reportViewModel.PropertyChanged += eventHandler;
        testSubject = reportViewModel;
        MockStatusFilter(DisplayStatus.Any); // tests were written with this assumption, changing the tests would take too much time
    }

    private void ApplyLocationFilter(LocationFilter filter) =>
        testSubject.ReportViewFilter.SelectedLocationFilter = testSubject.ReportViewFilter.LocationFilters.Single(f => f.LocationFilter == filter);

    private void RaiseHotspotsAvailabilityChanged(bool areAvailable)
    {
        hotspotsAvailabilityStore.AreAvailable.Returns(areAvailable);
        hotspotsAvailabilityStore.AvailabilityChanged += Raise.EventWith(EventArgs.Empty);
    }

    private void SetIssueTypeFilter(IssueType issueType, bool isSelected)
    {
        var issueTypeFilter = testSubject.ReportViewFilter.IssueTypeFilters.Single(f => f.IssueType == issueType);
        issueTypeFilter.IsSelected = isSelected;
    }

    private void VerifyHasGroupsUpdated() => eventHandler.Received().Invoke(Arg.Any<object>(), Arg.Is<PropertyChangedEventArgs>(p => p.PropertyName == nameof(testSubject.HasFilteredGroups)));

    private void MockActiveDocument(string filePath = CsharpFilePath)
    {
        var textDocument = MockTextDocument(filePath);
        activeDocumentLocator.FindActiveDocument().Returns(textDocument);
    }

    private static ITextDocument MockTextDocument(string filePath)
    {
        var textDocument = Substitute.For<ITextDocument>();
        textDocument.FilePath.Returns(filePath);
        return textDocument;
    }

    private static IIssueViewModel CreateMockedIssueViewModel(
        IssueType issueType,
        string filePath,
        DisplaySeverity severity,
        DisplayStatus status,
        bool isOnNewCode)
    {
        var analysisIssueViewModel = Substitute.For<IIssueViewModel>();
        analysisIssueViewModel.IssueType.Returns(issueType);
        analysisIssueViewModel.FilePath.Returns(filePath);
        analysisIssueViewModel.DisplaySeverity.Returns(severity);
        analysisIssueViewModel.Status.Returns(status);
        analysisIssueViewModel.IsOnNewCode.Returns(isOnNewCode);
        return analysisIssueViewModel;
    }

    private void ClearCallsForReportsViewModels()
    {
        dependencyRisksStore.ClearReceivedCalls();
        taintsReportViewModel.ClearReceivedCalls();
        hotspotsReportViewModel.ClearReceivedCalls();
    }

    private void VerifyAllIssuesAreShown()
    {
        testSubject.FilteredGroupViewModels.Should().HaveCount(4);
        VerifyIsExpectedGroup(null, dependencyRisk, solutionTaint1, solutionTaint2);
        VerifyIsExpectedGroup(CsharpFilePath, csharpTaintLow, csharpHotspotInfo, csharpIssueHigh);
        VerifyIsExpectedGroup(TsFilePath, tsTaintHigh, tsHotspotMedium);
        VerifyIsExpectedGroup(CppFilePath, cppIssueMedium);
    }

    private void VerifyOnlyGroupForCurrentDocumentIsShown()
    {
        testSubject.FilteredGroupViewModels.Should().HaveCount(1);
        VerifyIsExpectedGroup(CsharpFilePath, csharpTaintLow, csharpHotspotInfo, csharpIssueHigh);
    }

    private void VerifyIsExpectedGroup(string filePath, params IIssueViewModel[] expectedIssueViewModels) =>
        testSubject.FilteredGroupViewModels.Should().Contain(g =>
            g.FilePath == filePath && g.FilteredIssues.Count == expectedIssueViewModels.Length && expectedIssueViewModels.All(issue => g.FilteredIssues.Contains(issue)));

    private static DependencyRiskViewModel CreateDependencyRisk(
        Guid? id = null,
        DependencyRiskImpactSeverity severity = default,
        DependencyRiskStatus status = default)
    {
        var risk = Substitute.For<IDependencyRisk>();
        risk.Id.Returns(id ?? Guid.NewGuid());
        risk.Transitions.Returns([]);
        risk.Status.Returns(status);
        risk.Severity.Returns(severity);
        return new DependencyRiskViewModel(risk);
    }

    private void MockSeverityFilter(DisplaySeverity displaySeverity) => testSubject.ReportViewFilter.SelectedSeverityFilter = displaySeverity;

    private void MockNewCodeFilter(bool isOnNewCode) => focusOnNewCodeService.Current.Returns(new FocusOnNewCodeStatus(isOnNewCode));

    private void MockStatusFilter(DisplayStatus displayStatus) => testSubject.ReportViewFilter.SelectedStatusFilter = displayStatus;

    private void ClearFilter() => testSubject.ReportViewFilter.IssueTypeFilters.ToList().ForEach(f => f.IsSelected = false);
}
