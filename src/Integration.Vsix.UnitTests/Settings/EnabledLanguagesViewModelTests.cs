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

using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using SonarLint.VisualStudio.Core;
using SonarLint.VisualStudio.Integration.SupportedLanguages;
using SonarLint.VisualStudio.Integration.Vsix.Settings;
using SonarLint.VisualStudio.SLCore.Configuration;
using SonarLint.VisualStudio.SLCore.Core;
using SonarLint.VisualStudio.SLCore.Service.Plugin;
using SonarLint.VisualStudio.SLCore.Service.Plugin.Models;
using SonarLint.VisualStudio.TestInfrastructure;
using Language = SonarLint.VisualStudio.SLCore.Common.Models.Language;

namespace SonarLint.VisualStudio.Integration.Vsix.UnitTests.Settings;

[TestClass]
public class EnabledLanguagesViewModelTests
{
    private const string JavaScriptName = "JavaScript";
    private IEnabledLanguagesService enabledLanguagesService;
    private IPluginStatusesStore pluginStatusesStore;
    private IPluginSLCoreService pluginService;
    private EnabledLanguagesViewModel testSubject;

    [TestInitialize]
    public void TestInitialize()
    {
        enabledLanguagesService = Substitute.For<IEnabledLanguagesService>();
        var languageProvider = Substitute.For<ISLCoreLanguageProvider>();
        pluginStatusesStore = Substitute.For<IPluginStatusesStore>();
        var serviceProvider = Substitute.For<ISLCoreServiceProvider>();
        pluginService = Substitute.For<IPluginSLCoreService>();
        languageProvider.LanguagesInStandaloneMode.Returns(new[] { Language.CS, Language.JS });
        enabledLanguagesService.EffectiveEnabledLanguages().Returns(new[] { Language.CS });
        pluginStatusesStore.GetStandaloneStatuses().Returns(new[]
        {
            new PluginStatusDto(Language.JS, JavaScriptName, PluginStateDto.DISABLED, ArtifactSourceDto.EMBEDDED, null, null, null),
            new PluginStatusDto(Language.CS, "C#", PluginStateDto.ACTIVE, ArtifactSourceDto.EMBEDDED, null, null, null)
        });
        serviceProvider.TryGetTransientService(out Arg.Any<IPluginSLCoreService>()).Returns(info =>
        {
            info[0] = pluginService;
            return true;
        });

        testSubject = new EnabledLanguagesViewModel(
            enabledLanguagesService,
            languageProvider,
            pluginStatusesStore,
            serviceProvider,
            new NoOpThreadHandler(),
            Substitute.For<ILogger>());
    }

    [TestMethod]
    public void Load_ShowsSavedLanguagesFirst_AndAToggleStaysPendingUntilApply()
    {
        testSubject.Load();

        testSubject.Rows.Select(row => row.Name).Should().Equal("C#", JavaScriptName);
        testSubject.Rows.Single(row => row.Language == Language.JS).IsChecked = true;

        testSubject.Rows.Select(row => row.Name).Should().Equal("C#", JavaScriptName);
        testSubject.Rows.Single(row => row.Language == Language.JS).Pending.Should().Be(EnabledLanguagePending.WillEnable);
        enabledLanguagesService.DidNotReceive().SaveSelection(Arg.Any<IReadOnlyCollection<Language>>());

        testSubject.Apply();

        enabledLanguagesService.Received(1).SaveSelection(Arg.Is<IReadOnlyCollection<Language>>(languages =>
            languages.OrderBy(language => language.ToString()).SequenceEqual(new[] { Language.CS, Language.JS })));
    }

    [TestMethod]
    public void Apply_WhenTheSelectionIsUnchanged_DoesNotReloadPlugins()
    {
        testSubject.Load();

        testSubject.Apply();

        enabledLanguagesService.DidNotReceive().SaveSelection(Arg.Any<IReadOnlyCollection<Language>>());
    }

    [TestMethod]
    public void StandaloneStatusChange_UpdatesTheOpenPageWithoutSaving()
    {
        testSubject.Load();
        pluginStatusesStore.GetStandaloneStatuses().Returns(new[]
        {
            new PluginStatusDto(Language.JS, JavaScriptName, PluginStateDto.DISABLED, ArtifactSourceDto.EMBEDDED, null, null, null),
            new PluginStatusDto(Language.CS, "C#", PluginStateDto.DOWNLOADING, ArtifactSourceDto.ON_DEMAND, null, null, null)
        });

        pluginStatusesStore.StandalonePluginStatusesChanged += Raise.EventWith(EventArgs.Empty);

        testSubject.Rows.Select(row => row.Name).Should().Equal("C#", JavaScriptName);
        testSubject.Rows.Single(row => row.Language == Language.CS).StatusLabel.Should().Be("Installing...");
        enabledLanguagesService.DidNotReceive().SaveSelection(Arg.Any<IReadOnlyCollection<Language>>());
    }

    [TestMethod]
    public void Retry_AsksTheBackendToDownloadTheFailedAnalyzerAgain()
    {
        pluginStatusesStore.GetStandaloneStatuses().Returns(new[]
        {
            new PluginStatusDto(Language.CS, "C#", PluginStateDto.FAILED, ArtifactSourceDto.ON_DEMAND, null, null, null)
        });
        testSubject.Load();

        testSubject.Rows.Single().RetryCommand.Execute(null);

        pluginService.Received(1).RetryDownload(Arg.Is<RetryDownloadParams>(parameters =>
            parameters.configurationScopeId == null && parameters.language == Language.CS));
    }

    [TestMethod]
    public void Retry_IsIgnoredWhenTheAnalyzerDidNotFail()
    {
        testSubject.Load();

        testSubject.Rows.Single(row => row.Language == Language.CS).RetryCommand.Execute(null);

        pluginService.DidNotReceive().RetryDownload(Arg.Any<RetryDownloadParams>());
    }
}
