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
using System.ComponentModel.Composition;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.VisualStudio.Threading;
using SonarLint.VisualStudio.ConnectedMode.Hotspots;
using SonarLint.VisualStudio.Core;
using SonarLint.VisualStudio.Core.Binding;
using SonarLint.VisualStudio.Core.ConfigurationScope;

namespace SonarLint.VisualStudio.IssueVisualization.Security.Hotspots
{
    [Export(typeof(IHotspotSolutionClosedHandler))]
    [PartCreationPolicy(CreationPolicy.Shared)]
    public class HotspotSolutionClosedHandler : IHotspotSolutionClosedHandler, IDisposable
    {
        private readonly ILocalHotspotsStoreUpdater localHotspotsStore;
        private readonly IActiveSolutionBoundTracker activeSolutionBoundTracker;
        private readonly IActiveConfigScopeTracker activeConfigScopeTracker;
        private readonly IThreadHandling threadHandling;
        private readonly object availabilityLock = new();
        private bool hotspotsAvailable = true;

        [ImportingConstructor]
        internal HotspotSolutionClosedHandler(ILocalHotspotsStoreUpdater localHotspotsStore,
            IActiveSolutionBoundTracker activeSolutionBoundTracker,
            IActiveConfigScopeTracker activeConfigScopeTracker,
            IThreadHandling threadHandling)
        {
            this.localHotspotsStore = localHotspotsStore;
            this.activeSolutionBoundTracker = activeSolutionBoundTracker;
            this.activeConfigScopeTracker = activeConfigScopeTracker;
            this.threadHandling = threadHandling;
            this.activeSolutionBoundTracker.SolutionBindingChanged += OnBindingChanged;
            this.activeConfigScopeTracker.CurrentConfigurationScopeChanged += OnConfigurationScopeChanged;
        }

        private void OnBindingChanged(object sender, ActiveSolutionBindingEventArgs e)
        {
            if (e.Configuration.Mode == SonarLintMode.Standalone)
            {
                ClearStoreAsync().Forget();
            }
        }

        // Hotspots that were raised before SLCore said they are not possible anymore, for example after binding to a server without them
        private void OnConfigurationScopeChanged(object sender, ConfigurationScopeChangedEventArgs e)
        {
            bool shouldClear;
            lock (availabilityLock)
            {
                var areAvailable = activeConfigScopeTracker.AreHotspotsAvailable;
                shouldClear = hotspotsAvailable && !areAvailable;
                hotspotsAvailable = areAvailable;
            }

            if (shouldClear)
            {
                ClearStoreIfHotspotsUnavailableAsync().Forget();
            }
        }

        private Task ClearStoreAsync()
        {
            return threadHandling.RunOnBackgroundThread(() =>
            {
                localHotspotsStore.Clear();
                return Task.FromResult(true);
            });
        }

        // The clear runs on a background thread, so availability is re-checked here: if it was restored (and new hotspots raised) before this ran, a stale clear must not wipe them
        private Task ClearStoreIfHotspotsUnavailableAsync()
        {
            return threadHandling.RunOnBackgroundThread(() =>
            {
                if (!activeConfigScopeTracker.AreHotspotsAvailable)
                {
                    localHotspotsStore.Clear();
                }
                return Task.FromResult(true);
            });
        }

        public void Dispose()
        {
            activeSolutionBoundTracker.SolutionBindingChanged -= OnBindingChanged;
            activeConfigScopeTracker.CurrentConfigurationScopeChanged -= OnConfigurationScopeChanged;
        }
    }
}
