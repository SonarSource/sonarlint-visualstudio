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
using SonarLint.VisualStudio.Integration;
using SonarLint.VisualStudio.Integration.SupportedLanguages;
using SonarLint.VisualStudio.SLCore;
using SonarLint.VisualStudio.SLCore.Configuration;
using SonarLint.VisualStudio.SLCore.Core;
using SonarLint.VisualStudio.SLCore.Service.Plugin;
using SonarLint.VisualStudio.TestInfrastructure;
using Language = SonarLint.VisualStudio.SLCore.Common.Models.Language;

namespace SonarLint.VisualStudio.Integration.UnitTests.SupportedLanguages;

[TestClass]
public class EnabledLanguagesServiceTests
{
    private ISonarLintSettings settings;
    private ISLCoreLanguageProvider languageProvider;
    private ISLCoreServiceProvider serviceProvider;
    private IPluginSLCoreService pluginService;
    private TestLogger logger;
    private EnabledLanguagesService testSubject;

    [TestInitialize]
    public void TestInitialize()
    {
        settings = Substitute.For<ISonarLintSettings>();
        languageProvider = Substitute.For<ISLCoreLanguageProvider>();
        serviceProvider = Substitute.For<ISLCoreServiceProvider>();
        pluginService = Substitute.For<IPluginSLCoreService>();
        logger = new TestLogger();
        languageProvider.LanguagesInStandaloneMode.Returns(new[] { Language.CS, Language.VBNET, Language.SECRETS, Language.JS, Language.CSS });
        languageProvider.ExtraLanguagesInConnectedMode.Returns(new[] { Language.TSQL });
        serviceProvider.TryGetTransientService(out Arg.Any<IPluginSLCoreService>()).Returns(info =>
        {
            info[0] = pluginService;
            return true;
        });

        testSubject = new EnabledLanguagesService(settings, languageProvider, serviceProvider, new NoOpThreadHandler(), logger);
    }

    [TestMethod]
    public void MefCtor_CheckIsExported() =>
        MefTestHelpers.CheckTypeCanBeImported<EnabledLanguagesService, IEnabledLanguagesService>(
            MefTestHelpers.CreateExport<ISonarLintSettings>(),
            MefTestHelpers.CreateExport<ISLCoreLanguageProvider>(),
            MefTestHelpers.CreateExport<ISLCoreServiceProvider>(),
            MefTestHelpers.CreateExport<IThreadHandling>(),
            MefTestHelpers.CreateExport<ILogger>());

    [TestMethod]
    public void MefCtor_CheckIsSingleton() => MefTestHelpers.CheckIsSingletonMefComponent<EnabledLanguagesService>();

    [TestMethod]
    public void EffectiveEnabledLanguages_WhenNothingIsSaved_ReturnsTheDefaultLanguages()
    {
        settings.EnabledLanguages.Returns((string)null);

        testSubject.EffectiveEnabledLanguages().Should().BeEquivalentTo(new[] { Language.CS, Language.VBNET, Language.SECRETS });
    }

    [TestMethod]
    public void EffectiveEnabledLanguages_WhenNothingIsSaved_ReturnsOnlyDefaultsOfTheStandaloneCatalog()
    {
        languageProvider.LanguagesInStandaloneMode.Returns(new[] { Language.CS, Language.JS });
        settings.EnabledLanguages.Returns((string)null);

        testSubject.EffectiveEnabledLanguages().Should().BeEquivalentTo(new[] { Language.CS });
    }

    [TestMethod]
    public void EffectiveEnabledLanguages_ReturnsTheSavedStandaloneLanguages()
    {
        settings.EnabledLanguages.Returns("CSS,JS,TSQL");

        testSubject.EffectiveEnabledLanguages().Should().BeEquivalentTo(new[] { Language.CSS, Language.JS });
    }

    [TestMethod]
    public void SetLanguageEnabled_WhenNothingIsSaved_StoresTheDefaultLanguagesWithoutTheDisabledLanguage()
    {
        settings.EnabledLanguages.Returns((string)null);

        testSubject.SetLanguageEnabled(Language.VBNET, false);

        settings.Received(1).EnabledLanguages = "CS,SECRETS";
        pluginService.Received(1).SetStandaloneEnabledLanguages(Arg.Is<SetStandaloneEnabledLanguagesParams>(parameters =>
            parameters.standaloneEnabledLanguages.SequenceEqual(new[] { Language.CS, Language.SECRETS })));
    }

    [TestMethod]
    public void SetLanguageEnabled_WhenNothingIsSaved_StoresTheDefaultLanguagesWithTheEnabledLanguage()
    {
        settings.EnabledLanguages.Returns((string)null);

        testSubject.SetLanguageEnabled(Language.JS, true);

        settings.Received(1).EnabledLanguages = "CS,JS,SECRETS,VBNET";
        pluginService.Received(1).SetStandaloneEnabledLanguages(Arg.Is<SetStandaloneEnabledLanguagesParams>(parameters =>
            parameters.standaloneEnabledLanguages.SequenceEqual(new[] { Language.CS, Language.JS, Language.SECRETS, Language.VBNET })));
    }

    [TestMethod]
    public void SetLanguageEnabled_ConnectedOnlyLanguageIsNotStored()
    {
        settings.EnabledLanguages.Returns("CS");

        testSubject.SetLanguageEnabled(Language.TSQL, true);

        settings.Received(1).EnabledLanguages = "CS";
        pluginService.Received(1).SetStandaloneEnabledLanguages(Arg.Is<SetStandaloneEnabledLanguagesParams>(parameters =>
            parameters.standaloneEnabledLanguages.SequenceEqual(new[] { Language.CS })));
    }

    [TestMethod]
    public void SaveSelection_WhenEveryStandaloneLanguageIsChecked_StoresEveryStandaloneLanguage()
    {
        testSubject.SaveSelection(new[] { Language.CSS, Language.CS, Language.JS, Language.SECRETS, Language.VBNET, Language.TSQL });

        settings.Received(1).EnabledLanguages = "CS,CSS,JS,SECRETS,VBNET";
        pluginService.Received(1).SetStandaloneEnabledLanguages(Arg.Is<SetStandaloneEnabledLanguagesParams>(parameters =>
            parameters.standaloneEnabledLanguages.SequenceEqual(new[] { Language.CS, Language.CSS, Language.JS, Language.SECRETS, Language.VBNET })));
    }

    [TestMethod]
    public void SetLanguageEnabled_EmptySelection_SendsEmptySet()
    {
        settings.EnabledLanguages.Returns("CS");

        testSubject.SetLanguageEnabled(Language.CS, false);

        settings.Received(1).EnabledLanguages = string.Empty;
        pluginService.Received(1).SetStandaloneEnabledLanguages(Arg.Is<SetStandaloneEnabledLanguagesParams>(parameters => parameters.standaloneEnabledLanguages.Count == 0));
    }

    [TestMethod]
    public void SetLanguageEnabled_SendsTheSelectionWithoutBlockingTheCaller()
    {
        var threads = Substitute.For<IThreadHandling>();
        threads.RunOnBackgroundThread(Arg.Any<Func<Task<int>>>()).Returns(call => call.Arg<Func<Task<int>>>()());
        var subject = new EnabledLanguagesService(settings, languageProvider, serviceProvider, threads, logger);
        settings.EnabledLanguages.Returns("CS");

        subject.SetLanguageEnabled(Language.JS, true);

        threads.DidNotReceive().Run(Arg.Any<Func<Task<int>>>());
        threads.Received(1).RunOnBackgroundThread(Arg.Any<Func<Task<int>>>());
        pluginService.Received(1).SetStandaloneEnabledLanguages(Arg.Any<SetStandaloneEnabledLanguagesParams>());
    }

    [TestMethod]
    public void SetLanguageEnabled_WhenTheBackendIsNotReady_LogsAndDoesNotSend()
    {
        serviceProvider.TryGetTransientService(out Arg.Any<IPluginSLCoreService>()).Returns(false);
        settings.EnabledLanguages.Returns("CS");

        testSubject.SetLanguageEnabled(Language.CS, false);

        logger.AssertPartialOutputStringExists(SLCoreStrings.ServiceProviderNotInitialized);
        pluginService.DidNotReceive().SetStandaloneEnabledLanguages(Arg.Any<SetStandaloneEnabledLanguagesParams>());
    }

    [TestMethod]
    public void SetLanguageEnabled_WhenTheBackendCallFails_LogsTheError()
    {
        pluginService
            .When(service => service.SetStandaloneEnabledLanguages(Arg.Any<SetStandaloneEnabledLanguagesParams>()))
            .Do(_ => throw new InvalidOperationException("backend failed"));
        settings.EnabledLanguages.Returns("CS");

        testSubject.SetLanguageEnabled(Language.CS, false);

        logger.AssertPartialOutputStringExists("backend failed");
    }
}
