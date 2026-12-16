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

using SonarLint.VisualStudio.Core;
using SonarLint.VisualStudio.Core.ConfigurationScope;
using SonarLint.VisualStudio.IssueVisualization.OpenInIde;
using SonarLint.VisualStudio.IssueVisualization.Security.OpenInIdeHotspots;
using SonarLint.VisualStudio.SLCore.Common.Helpers;
using SonarLint.VisualStudio.SLCore.Listener.Visualization.Models;
using SonarLint.VisualStudio.TestInfrastructure;

namespace SonarLint.VisualStudio.IssueVisualization.Security.UnitTests.OpenInIdeHotspots;

[TestClass]
public class OpenIssueInIdeHandlerTests
{
    private const string ConfigScope = "configscope";
    private readonly HotspotDetailsDto hotspot = new(default, default, default, default, default,
        default, default, default, default);
    private IOpenInIdeHandlerImplementation openInIdeHandlerImplementation;
    private IHotspotDetailsDtoToHotspotConverter converter;
    private IActiveConfigScopeTracker activeConfigScopeTracker;
    private IThreadHandling threadHandling;
    private TestLogger logger;
    private OpenHotspotInIdeHandler testSubject;

    [TestInitialize]
    public void TestInitialize()
    {
        openInIdeHandlerImplementation = Substitute.For<IOpenInIdeHandlerImplementation>();
        converter = Substitute.For<IHotspotDetailsDtoToHotspotConverter>();
        activeConfigScopeTracker = Substitute.For<IActiveConfigScopeTracker>();
        threadHandling = Substitute.ForPartsOf<NoOpThreadHandler>();
        logger = new TestLogger();
        testSubject = new OpenHotspotInIdeHandler(openInIdeHandlerImplementation, converter, activeConfigScopeTracker, threadHandling, logger);
    }

    [TestMethod]
    public void MefCtor_CheckIsExported()
    {
        MefTestHelpers.CheckTypeCanBeImported<OpenHotspotInIdeHandler, IOpenHotspotInIdeHandler>(
            MefTestHelpers.CreateExport<IOpenInIdeHandlerImplementation>(),
            MefTestHelpers.CreateExport<IHotspotDetailsDtoToHotspotConverter>(),
            MefTestHelpers.CreateExport<IActiveConfigScopeTracker>(),
            MefTestHelpers.CreateExport<IThreadHandling>(),
            MefTestHelpers.CreateExport<ILogger>());
    }

    [TestMethod]
    public void MefCtor_CheckIsSingleton()
    {
        MefTestHelpers.CheckIsSingletonMefComponent<OpenHotspotInIdeHandler>();
    }

    [TestMethod]
    public void Show_ReadsTheCurrentConfigScopeOnABackgroundThread()
    {
        testSubject.Show(hotspot, ConfigScope);

        threadHandling.Received(1).RunOnBackgroundThread(Arg.Any<Func<Task<int>>>());
    }

    [TestMethod]
    public void Show_NoCurrentConfigScope_CallsBaseHandler()
    {
        testSubject.Show(hotspot, ConfigScope);

        openInIdeHandlerImplementation.Received().ShowIssue(hotspot, ConfigScope, converter, IssueListIds.ReportToolWindowId);
    }

    [TestMethod]
    public void Show_HotspotsAvailable_CallsBaseHandler()
    {
        activeConfigScopeTracker.Current.Returns(new ConfigurationScope(ConfigScope, AreHotspotsAvailable: true));

        testSubject.Show(hotspot, ConfigScope);

        openInIdeHandlerImplementation.Received().ShowIssue(hotspot, ConfigScope, converter, IssueListIds.ReportToolWindowId);
    }

    [TestMethod]
    public void Show_HotspotsNotAvailableForAnotherConfigScope_CallsBaseHandler()
    {
        activeConfigScopeTracker.Current.Returns(new ConfigurationScope("another config scope", AreHotspotsAvailable: false));

        testSubject.Show(hotspot, ConfigScope);

        openInIdeHandlerImplementation.Received().ShowIssue(hotspot, ConfigScope, converter, IssueListIds.ReportToolWindowId);
    }

    [TestMethod]
    public void Show_HotspotsNotAvailable_IgnoresRequestAndLogs()
    {
        activeConfigScopeTracker.Current.Returns(new ConfigurationScope(ConfigScope, AreHotspotsAvailable: false));

        testSubject.Show(hotspot, ConfigScope);

        openInIdeHandlerImplementation.DidNotReceiveWithAnyArgs().ShowIssue<HotspotDetailsDto>(default, default, default, default);
        logger.AssertPartialOutputStringExists(string.Format(Resources.OpenHotspotInIde_HotspotsNotAvailable, ConfigScope));
    }
}
