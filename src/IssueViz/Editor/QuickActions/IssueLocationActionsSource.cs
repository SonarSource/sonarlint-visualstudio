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

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.VisualStudio.Language.Intellisense;
using Microsoft.VisualStudio.Shell.Interop;
using Microsoft.VisualStudio.Text;
using Microsoft.VisualStudio.Text.Editor;
using Microsoft.VisualStudio.Text.Tagging;
using SonarLint.VisualStudio.Core;
using SonarLint.VisualStudio.Infrastructure.VS;
using SonarLint.VisualStudio.IssueVisualization.Editor.LocationTagging;
using SonarLint.VisualStudio.IssueVisualization.Editor.SelectedIssueTagging;
using SonarLint.VisualStudio.IssueVisualization.Models;
using SonarLint.VisualStudio.IssueVisualization.Selection;

namespace SonarLint.VisualStudio.IssueVisualization.Editor.QuickActions
{
    internal sealed class IssueLocationActionsSource : ISuggestedActionsSource
    {
        private readonly ILightBulbBroker lightBulbBroker;
        private readonly IVsUIShell vsUiShell;
        private readonly ITextView textView;
        private readonly IIssueSelectionService selectionService;
        private readonly ITagAggregator<IIssueLocationTag> issueLocationsTagAggregator;
        private readonly ITagAggregator<ISelectedIssueLocationTag> selectedIssueLocationsTagAggregator;
        private readonly IThreadHandling threadHandling;

        public IssueLocationActionsSource(
            ILightBulbBroker lightBulbBroker,
            IVsUIShell vsUiShell,
            IBufferTagAggregatorFactoryService bufferTagAggregatorFactoryService,
            ITextView textView,
            IIssueSelectionService selectionService,
            IThreadHandling threadHandling)
        {
            this.lightBulbBroker = lightBulbBroker;
            this.vsUiShell = vsUiShell;
            this.textView = textView;
            this.selectionService = selectionService;
            this.threadHandling = threadHandling;

            issueLocationsTagAggregator = bufferTagAggregatorFactoryService.CreateTagAggregator<IIssueLocationTag>(textView.TextBuffer);
            issueLocationsTagAggregator.TagsChanged += TagAggregator_TagsChanged;

            selectedIssueLocationsTagAggregator = bufferTagAggregatorFactoryService.CreateTagAggregator<ISelectedIssueLocationTag>(textView.TextBuffer);
            selectedIssueLocationsTagAggregator.TagsChanged += TagAggregator_TagsChanged;

            selectionService.SelectedIssueChanged += SelectionService_SelectedIssueChanged;
        }

        public event EventHandler<EventArgs> SuggestedActionsChanged;

        /// <summary>
        /// Method returns a "show" lightbulb for each issue in the range that has secondary locations
        /// and a single "hide" lightbulb if the range contains any selected locations
        /// </summary>
        public IEnumerable<SuggestedActionSet> GetSuggestedActions(ISuggestedActionCategorySet requestedActionCategories, SnapshotSpan range, CancellationToken cancellationToken)
        {
            var allActions = new List<ISuggestedAction>();

            if (IsOnIssueWithSecondaryLocations(range, out var issueVisualizations))
            {
                var actions = issueVisualizations.Select(x => new SelectIssueVisualizationAction(vsUiShell, selectionService, x, lightBulbBroker, textView));
                allActions.AddRange(actions);
            }

            if (IsOnSelectedVisualizationWithSecondaries(range))
            {
                allActions.Add(new DeselectIssueVisualizationAction(selectionService, lightBulbBroker, textView));
            }

            if (allActions.Any())
            {
                return new[] { new SuggestedActionSet(PredefinedSuggestedActionCategoryNames.Any, allActions) };
            }

            return Enumerable.Empty<SuggestedActionSet>();
        }

        public Task<bool> HasSuggestedActionsAsync(ISuggestedActionCategorySet requestedActionCategories, SnapshotSpan range, CancellationToken cancellationToken)
        {
            return threadHandling.RunOnBackgroundThread(() =>
            {
                cancellationToken.ThrowIfCancellationRequested();
                return Task.FromResult(IsOnIssueWithSecondaryLocations(range, out _) || IsOnSelectedVisualizationWithSecondaries(range));
            });
        }

        private bool IsOnIssueWithSecondaryLocations(SnapshotSpan range, out IEnumerable<IAnalysisIssueVisualization> issuesWithSecondaryLocations)
        {
            var tagSpans = issueLocationsTagAggregator.GetTags(range);

            issuesWithSecondaryLocations = tagSpans
                .Select(x => x.Tag.Location)
                .OfType<IAnalysisIssueVisualization>()
                .Where(x => x.Flows.SelectMany(f => f.Locations).Any());

            return issuesWithSecondaryLocations.Any();
        }

        private bool IsOnSelectedVisualizationWithSecondaries(SnapshotSpan range)
        {
            var primaryLocationsTagSpans = issueLocationsTagAggregator.GetTags(range);
            var isOnSelectedPrimaryLocation = primaryLocationsTagSpans.Select(x => x.Tag.Location)
                .OfType<IAnalysisIssueVisualization>()
                .Any(x => x == selectionService.SelectedIssue && x.GetSecondaryLocations().Any());

            var selectedLocationsTagSpans = selectedIssueLocationsTagAggregator.GetTags(range);
            var isOnSelectedSecondaryLocation = selectedLocationsTagSpans.Any();

            return isOnSelectedPrimaryLocation || isOnSelectedSecondaryLocation;
        }

        public bool TryGetTelemetryId(out Guid telemetryId)
        {
            telemetryId = Guid.Empty;
            return false;
        }

        public void Dispose()
        {
            issueLocationsTagAggregator.TagsChanged -= TagAggregator_TagsChanged;
            issueLocationsTagAggregator.Dispose();

            selectedIssueLocationsTagAggregator.TagsChanged -= TagAggregator_TagsChanged;
            selectedIssueLocationsTagAggregator.Dispose();

            selectionService.SelectedIssueChanged -= SelectionService_SelectedIssueChanged;
        }

        private void TagAggregator_TagsChanged(object sender, TagsChangedEventArgs e)
        {
            SuggestedActionsChanged?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>
        /// Unlike <see cref="TagAggregator_TagsChanged"/>, this fires only when the selected issue actually
        /// changes (e.g. selection is cleared in the background because the issue no longer exists after
        /// re-analysis) - never on ordinary re-analysis of unrelated issues - so it's safe to dismiss the
        /// lightbulb here without reintroducing the disruptive dismiss-on-every-tag-change behaviour.
        /// </summary>
        private void SelectionService_SelectedIssueChanged(object sender, EventArgs e)
        {
            RunOnUIThread.Run(() => lightBulbBroker.DismissSession(textView));

            SuggestedActionsChanged?.Invoke(this, EventArgs.Empty);
        }
    }
}
