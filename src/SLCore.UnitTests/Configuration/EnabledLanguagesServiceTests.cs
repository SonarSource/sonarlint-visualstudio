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
using SonarLint.VisualStudio.Integration;
using SonarLint.VisualStudio.SLCore.Configuration;
using SonarLint.VisualStudio.SLCore.Core;
using SonarLint.VisualStudio.SLCore.Service.Plugin;
using SonarLint.VisualStudio.TestInfrastructure;
using Language = SonarLint.VisualStudio.SLCore.Common.Models.Language;

namespace SonarLint.VisualStudio.SLCore.UnitTests.Configuration;

[TestClass]
public class EnabledLanguagesServiceTests
{
    private ISonarLintSettings settings;
    private ISLCoreLanguageProvider languageProvider;
    private ISLCoreServiceProvider serviceProvider;
    private IPluginSLCoreService pluginService;
    private IActiveConfigScopeTracker activeConfigScopeTracker;
    private TestLogger logger;
    private EnabledLanguagesService testSubject;
    private string storedLanguages;

    [TestInitialize]
    public void TestInitialize()
    {
        settings = Substitute.For<ISonarLintSettings>();
        storedLanguages = null;
        settings.EnabledLanguages.Returns(_ => storedLanguages);
        settings.EnabledLanguages = Arg.Do<string>(value => storedLanguages = value);
        languageProvider = Substitute.For<ISLCoreLanguageProvider>();
        serviceProvider = Substitute.For<ISLCoreServiceProvider>();
        pluginService = Substitute.For<IPluginSLCoreService>();
        activeConfigScopeTracker = Substitute.For<IActiveConfigScopeTracker>();
        logger = new TestLogger();
        languageProvider.LanguagesInStandaloneMode.Returns(new[] { Language.CS, Language.VBNET, Language.SECRETS, Language.JS, Language.CSS });
        languageProvider.ExtraLanguagesInConnectedMode.Returns(new[] { Language.TSQL });
        serviceProvider.TryGetTransientService(out Arg.Any<IPluginSLCoreService>()).Returns(info =>
        {
            info[0] = pluginService;
            return true;
        });

        testSubject = new EnabledLanguagesService(settings, languageProvider, serviceProvider, activeConfigScopeTracker, new NoOpThreadHandler(), logger);
    }

    [TestMethod]
    public void MefCtor_CheckIsExported() =>
        MefTestHelpers.CheckTypeCanBeImported<EnabledLanguagesService, IEnabledLanguagesService>(
            MefTestHelpers.CreateExport<ISonarLintSettings>(),
            MefTestHelpers.CreateExport<ISLCoreLanguageProvider>(),
            MefTestHelpers.CreateExport<ISLCoreServiceProvider>(),
            MefTestHelpers.CreateExport<IActiveConfigScopeTracker>(),
            MefTestHelpers.CreateExport<IThreadHandling>(),
            MefTestHelpers.CreateExport<ILogger>());

    [TestMethod]
    public void MefCtor_CheckIsSingleton() => MefTestHelpers.CheckIsSingletonMefComponent<EnabledLanguagesService>();

    [TestMethod]
    public void StandaloneLanguages_ReturnsTheLanguagesOfTheStandaloneCatalog() =>
        testSubject.StandaloneLanguages.Should().BeEquivalentTo(new[] { Language.CS, Language.VBNET, Language.SECRETS, Language.JS, Language.CSS });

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
    public void EffectiveEnabledLanguages_DoesNotReturnDuplicates()
    {
        settings.EnabledLanguages.Returns("CS,CS,JS");

        testSubject.EffectiveEnabledLanguages().Should().HaveCount(2);
    }

    [TestMethod]
    public void SaveSelection_StoresTheSelectedLanguages()
    {
        testSubject.SaveSelection(new[] { Language.SECRETS, Language.CS });

        settings.Received(1).EnabledLanguages = "CS,SECRETS";
        pluginService.Received(1).SetStandaloneEnabledLanguages(Arg.Is<SetStandaloneEnabledLanguagesParams>(parameters => HasExactly(parameters, new[] { Language.CS, Language.SECRETS })));
    }

    [TestMethod]
    public void SaveSelection_ConnectedOnlyLanguageIsNotStored()
    {
        testSubject.SaveSelection(new[] { Language.CS, Language.TSQL });

        settings.Received(1).EnabledLanguages = "CS";
        pluginService.Received(1).SetStandaloneEnabledLanguages(Arg.Is<SetStandaloneEnabledLanguagesParams>(parameters => HasExactly(parameters, new[] { Language.CS })));
    }

    [TestMethod]
    public void SaveSelection_WhenEveryStandaloneLanguageIsChecked_StoresEveryStandaloneLanguage()
    {
        testSubject.SaveSelection(new[] { Language.CSS, Language.CS, Language.JS, Language.SECRETS, Language.VBNET, Language.TSQL });

        settings.Received(1).EnabledLanguages = "CS,CSS,JS,SECRETS,VBNET";
        pluginService.Received(1).SetStandaloneEnabledLanguages(Arg.Is<SetStandaloneEnabledLanguagesParams>(parameters => HasExactly(parameters, new[] { Language.CS, Language.CSS, Language.JS, Language.SECRETS, Language.VBNET })));
    }

    [TestMethod]
    public void SaveSelection_EmptySelection_SendsEmptySet()
    {
        testSubject.SaveSelection(Array.Empty<Language>());

        settings.Received(1).EnabledLanguages = string.Empty;
        pluginService.Received(1).SetStandaloneEnabledLanguages(Arg.Is<SetStandaloneEnabledLanguagesParams>(parameters => parameters.standaloneEnabledLanguages.Count == 0));
    }

    [TestMethod]
    public void SaveSelection_SendsTheSelectionWithoutBlockingTheCaller()
    {
        var threads = Substitute.For<IThreadHandling>();
        threads.RunOnBackgroundThread(Arg.Any<Func<Task<int>>>()).Returns(call => call.Arg<Func<Task<int>>>()());
        var subject = new EnabledLanguagesService(settings, languageProvider, serviceProvider, activeConfigScopeTracker, threads, logger);
        subject.SaveSelection(new[] { Language.CS, Language.JS });

        threads.DidNotReceive().Run(Arg.Any<Func<Task<int>>>());
        threads.Received(1).RunOnBackgroundThread(Arg.Any<Func<Task<int>>>());
        pluginService.Received(1).SetStandaloneEnabledLanguages(Arg.Any<SetStandaloneEnabledLanguagesParams>());
    }

    [TestMethod]
    public void SaveSelection_WhenTheBackendIsNotReady_LogsAndDoesNotSend()
    {
        serviceProvider.TryGetTransientService(out Arg.Any<IPluginSLCoreService>()).Returns(false);
        testSubject.SaveSelection(new[] { Language.CS });

        logger.AssertPartialOutputStringExists(SLCoreStrings.ServiceProviderNotInitialized);
        pluginService.DidNotReceive().SetStandaloneEnabledLanguages(Arg.Any<SetStandaloneEnabledLanguagesParams>());
    }

    [TestMethod]
    public void SaveSelection_WhenTheBackendCallFails_LogsTheError()
    {
        pluginService
            .When(service => service.SetStandaloneEnabledLanguages(Arg.Any<SetStandaloneEnabledLanguagesParams>()))
            .Do(_ => throw new InvalidOperationException("backend failed"));
        testSubject.SaveSelection(new[] { Language.CS });

        logger.AssertPartialOutputStringExists("backend failed");
    }

    [TestMethod]
    public void EnableLanguages_UnionsStandaloneLanguages()
    {
        settings.EnabledLanguages.Returns("CS");
        testSubject.EnableLanguages(new[] { Language.JAVA, Language.JS });

        settings.Received(1).EnabledLanguages = "CS,JS";
        pluginService.Received(1).SetStandaloneEnabledLanguages(Arg.Is<SetStandaloneEnabledLanguagesParams>(parameters => HasExactly(parameters, new[] { Language.CS, Language.JS })));
    }

    [TestMethod]
    public void EnableLanguages_WhenNothingIsSaved_AddsTheLanguagesToTheDefaultLanguages()
    {
        settings.EnabledLanguages.Returns((string)null);

        testSubject.EnableLanguages(new[] { Language.JS, Language.TSQL });

        settings.Received(1).EnabledLanguages = "CS,JS,SECRETS,VBNET";
        pluginService.Received(1).SetStandaloneEnabledLanguages(Arg.Is<SetStandaloneEnabledLanguagesParams>(parameters =>
            HasExactly(parameters, new[] { Language.CS, Language.JS, Language.SECRETS, Language.VBNET })));
    }

    [TestMethod]
    public void EnableLanguages_WhenNoLanguageIsNew_DoesNotStoreNorSend()
    {
        settings.EnabledLanguages.Returns((string)null);

        testSubject.EnableLanguages(new[] { Language.CS, Language.TSQL, Language.JAVA });

        settings.DidNotReceiveWithAnyArgs().EnabledLanguages = default;
        pluginService.DidNotReceiveWithAnyArgs().SetStandaloneEnabledLanguages(default);
    }

    [TestMethod]
    public void GetDisabledStandaloneLanguages_ReturnsOnlyStandaloneLanguagesThatAreNotEnabled()
    {
        settings.EnabledLanguages.Returns("CS,JS");

        testSubject.GetDisabledStandaloneLanguages(new[] { Language.CS, Language.JS, Language.CSS, Language.CSS, Language.JAVA, Language.TSQL })
            .Should().BeEquivalentTo(new[] { Language.CSS }, options => options.WithStrictOrdering());
    }

    [TestMethod]
    public void RetryDownload_AsksTheBackendToDownloadTheAnalyzerOfTheLanguageAgain()
    {
        activeConfigScopeTracker.Current.Returns(new ConfigurationScope("scope-id"));

        testSubject.RetryDownload(Language.CPP);

        pluginService.Received(1).RetryDownload(Arg.Is<RetryDownloadParams>(parameters => parameters.configurationScopeId == "scope-id" && parameters.language == Language.CPP));
    }

    [TestMethod]
    public void RetryDownload_NoActiveConfigurationScope_RetriesWithoutScope()
    {
        activeConfigScopeTracker.Current.Returns((ConfigurationScope)null);

        testSubject.RetryDownload(Language.CPP);

        pluginService.Received(1).RetryDownload(Arg.Is<RetryDownloadParams>(parameters => parameters.configurationScopeId == null && parameters.language == Language.CPP));
    }

    [TestMethod]
    public void RetryDownload_WhenTheBackendIsNotReady_LogsAndDoesNotSend()
    {
        serviceProvider.TryGetTransientService(out Arg.Any<IPluginSLCoreService>()).Returns(false);

        testSubject.RetryDownload(Language.CPP);

        logger.AssertPartialOutputStringExists(SLCoreStrings.ServiceProviderNotInitialized);
        pluginService.DidNotReceive().RetryDownload(Arg.Any<RetryDownloadParams>());
    }

    [TestMethod]
    public void RetryDownload_WhenTheBackendCallFails_LogsTheError()
    {
        pluginService
            .When(service => service.RetryDownload(Arg.Any<RetryDownloadParams>()))
            .Do(_ => throw new InvalidOperationException("backend failed"));

        testSubject.RetryDownload(Language.CPP);

        logger.AssertPartialOutputStringExists("backend failed");
    }

    private static bool HasExactly(SetStandaloneEnabledLanguagesParams parameters, Language[] expected) =>
        parameters.standaloneEnabledLanguages.Count == expected.Length && parameters.standaloneEnabledLanguages.ToHashSet().SetEquals(expected);
}
