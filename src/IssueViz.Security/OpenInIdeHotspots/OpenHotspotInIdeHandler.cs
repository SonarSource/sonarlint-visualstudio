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
using System.Threading.Tasks;
using Microsoft.VisualStudio.Threading;
using SonarLint.VisualStudio.Core;
using SonarLint.VisualStudio.Core.ConfigurationScope;
using SonarLint.VisualStudio.IssueVisualization.OpenInIde;
using SonarLint.VisualStudio.SLCore.Common.Helpers;
using SonarLint.VisualStudio.SLCore.Listener.Visualization.Models;

namespace SonarLint.VisualStudio.IssueVisualization.Security.OpenInIdeHotspots;

[Export(typeof(IOpenHotspotInIdeHandler))]
[PartCreationPolicy(CreationPolicy.Shared)]
internal class OpenHotspotInIdeHandler : IOpenHotspotInIdeHandler
{
    private readonly IHotspotDetailsDtoToHotspotConverter converter;
    private readonly IOpenInIdeHandlerImplementation openInIdeHandlerImplementation;
    private readonly IActiveConfigScopeTracker activeConfigScopeTracker;
    private readonly IThreadHandling threadHandling;
    private readonly ILogger logger;

    [ImportingConstructor]
    public OpenHotspotInIdeHandler(
        IOpenInIdeHandlerImplementation openInIdeHandlerImplementation,
        IHotspotDetailsDtoToHotspotConverter converter,
        IActiveConfigScopeTracker activeConfigScopeTracker,
        IThreadHandling threadHandling,
        ILogger logger)
    {
        this.openInIdeHandlerImplementation = openInIdeHandlerImplementation;
        this.converter = converter;
        this.activeConfigScopeTracker = activeConfigScopeTracker;
        this.threadHandling = threadHandling;
        this.logger = logger;
    }

    public void Show(HotspotDetailsDto hotspotDetailsDto, string configurationScope) =>
        // the tracker can only be read off the UI thread, and the request can come from any thread
        threadHandling.RunOnBackgroundThread(() =>
        {
            if (activeConfigScopeTracker.Current is { AreHotspotsAvailable: false } currentConfigScope && currentConfigScope.Id == configurationScope)
            {
                logger.WriteLine(Resources.OpenHotspotInIde_HotspotsNotAvailable, configurationScope);
                return Task.FromResult(0);
            }

            openInIdeHandlerImplementation.ShowIssue(hotspotDetailsDto, configurationScope, converter, IssueListIds.ReportToolWindowId);
            return Task.FromResult(0);
        }).Forget();
}
