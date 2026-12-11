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

using SonarLint.VisualStudio.ConnectedMode.UI;
using SonarLint.VisualStudio.Core;
using SonarLint.VisualStudio.Core.Binding;
using SonarLint.VisualStudio.Core.ConfigurationScope;
using SonarLint.VisualStudio.Core.Telemetry;
using SonarLint.VisualStudio.Integration.SupportedLanguages;
using SonarLint.VisualStudio.Integration.Vsix.SupportedLanguages;
using SonarLint.VisualStudio.SLCore;
using SonarLint.VisualStudio.SLCore.Configuration;
using SonarLint.VisualStudio.TestInfrastructure;

namespace SonarLint.VisualStudio.Integration.Vsix.UnitTests.SupportedLanguages;

[TestClass]
public class SupportedLanguagesDialogViewModelFactoryTests
{
    [TestMethod]
    public void MefCtor_CheckIsExported() =>
        MefTestHelpers.CheckTypeCanBeImported<SupportedLanguagesDialogViewModelFactory, ISupportedLanguagesDialogViewModelFactory>(
            MefTestHelpers.CreateExport<IPluginStatusesStore>(),
            MefTestHelpers.CreateExport<IActiveConfigScopeTracker>(),
            MefTestHelpers.CreateExport<ISLCoreHandler>(),
            MefTestHelpers.CreateExport<IServerConnectionsRepository>(),
            MefTestHelpers.CreateExport<IConnectedModeUIManager>(),
            MefTestHelpers.CreateExport<IThreadHandling>(),
            MefTestHelpers.CreateExport<ITelemetryManager>(),
            MefTestHelpers.CreateExport<IEnabledLanguagesService>());

    [TestMethod]
    public void MefCtor_CheckIsSingleton() =>
        MefTestHelpers.CheckIsSingletonMefComponent<SupportedLanguagesDialogViewModelFactory>();

    [TestMethod]
    public void Create_ReturnsANewViewModelEachTime()
    {
        var enabledLanguagesService = Substitute.For<IEnabledLanguagesService>();
        enabledLanguagesService.StandaloneLanguages.Returns([]);
        enabledLanguagesService.EffectiveEnabledLanguages().Returns([]);
        var pluginStatusesStore = Substitute.For<IPluginStatusesStore>();
        pluginStatusesStore.GetAll().Returns([]);
        var testSubject = new SupportedLanguagesDialogViewModelFactory(
            pluginStatusesStore,
            Substitute.For<IActiveConfigScopeTracker>(),
            new Lazy<ISLCoreHandler>(() => Substitute.For<ISLCoreHandler>()),
            Substitute.For<IServerConnectionsRepository>(),
            Substitute.For<IConnectedModeUIManager>(),
            new NoOpThreadHandler(),
            Substitute.For<ITelemetryManager>(),
            enabledLanguagesService);

        using var first = testSubject.Create();
        using var second = testSubject.Create();

        first.Should().NotBeNull();
        second.Should().NotBeSameAs(first);
    }
}
