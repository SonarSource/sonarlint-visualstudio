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

using System.Diagnostics;
using System.IO;
using System.IO.Abstractions;
using System.Linq;
using SonarLint.VisualStudio.Core;
using SonarLint.VisualStudio.Core.Binding;
using SonarLint.VisualStudio.Core.ConfigurationScope;
using SonarLint.VisualStudio.Integration;
using SonarLint.VisualStudio.Integration.Service;
using SonarLint.VisualStudio.Integration.Vsix.Helpers;
using SonarLint.VisualStudio.Integration.Vsix.SLCore;
using SonarLint.VisualStudio.SLCore.Analysis;
using SonarLint.VisualStudio.SLCore.Configuration;
using SonarLint.VisualStudio.SLCore.Core;
using SonarLint.VisualStudio.SLCore.Core.Process;
using SonarLint.VisualStudio.SLCore.IntegrationTests.LocalBinaries;
using SonarLint.VisualStudio.SLCore.Listeners.Implementation.Http;
using SonarLint.VisualStudio.SLCore.NodeJS;
using SonarLint.VisualStudio.SLCore.Protocol;
using SonarLint.VisualStudio.SLCore.Service.Connection.Models;
using SonarLint.VisualStudio.SLCore.Service.Lifecycle.Models;
using SonarLint.VisualStudio.SLCore.Service.Plugin;
using SonarLint.VisualStudio.SLCore.Service.Plugin.Models;
using SonarLint.VisualStudio.SLCore.Service.Rules.Models;
using SonarLint.VisualStudio.SLCore.State;
using SonarLint.VisualStudio.SLCore.Monitoring;

namespace SonarLint.VisualStudio.SLCore.IntegrationTests;

public sealed class SLCoreTestRunner : IDisposable
{
    private static readonly TimeSpan AnalyzerDownloadTimeout = TimeSpan.FromMinutes(5);
    private readonly ILogger infrastructureLogger;
    private readonly List<ISLCoreListener> listenersToSetUp = new();
    private readonly ISLCoreProcessFactory slCoreTestProcessFactory;
    private readonly string testName;
    private string privateFolder;
    private string storageRoot;
    private string workDir;
    private string userHome;
    private SLCoreInstanceHandle slCoreInstanceHandle;
    private readonly ISLCoreRuleSettingsProvider slCoreRulesSettingsProvider = Substitute.For<ISLCoreRuleSettingsProvider>();
    internal readonly SLCoreServiceProvider SLCoreServiceProvider;

    public SLCoreTestRunner(ILogger infrastructureLogger, ILogger slCoreStdErrorLogger, string testName)
    {
        this.infrastructureLogger = infrastructureLogger;

        SLCoreServiceProvider = new SLCoreServiceProvider(new NoOpThreadHandler(), infrastructureLogger);

        this.testName = testName;

        SetUpLocalFolders();

        slCoreTestProcessFactory = new SLCoreProcessFactory(
            new SLCoreErrorLoggerFactory(slCoreStdErrorLogger, new NoOpThreadHandler()),
            Substitute.For<IMonitoringService>());

        listenersToSetUp.Add(CreateHttpConfigurationListener());
    }

    public void AddListener(ISLCoreListener listener)
    {
        if (slCoreInstanceHandle is not null)
        {
            throw new InvalidOperationException("Listening already started");
        }
        listenersToSetUp.Add(listener);
    }

    public void MockInitialSlCoreRulesSettings(Dictionary<string, StandaloneRuleConfigDto> rulesSettings)
    {
        slCoreRulesSettingsProvider.GetSLCoreRuleSettings().Returns(rulesSettings ?? []);
    }

    public async Task Start(TestLogger testLogger)
    {
        try
        {
            Environment.SetEnvironmentVariable("SONARLINT_LOG_RPC", "true", EnvironmentVariableTarget.Process);

            var rootLocator = Substitute.For<IVsixRootLocator>();
            rootLocator.GetVsixRoot().Returns(DependencyLocator.SloopBasePath);
            var slCoreLocator = new LocalBinariesSLCoreLocator(
                new SLCoreLocator(rootLocator, string.Empty, Substitute.For<ISonarLintSettings>(), Substitute.For<IGlobalJreProvider>(), infrastructureLogger, Substitute.For<IFileSystem>()),
                LocalBinariesServer.Shared.Url);

            var sLCoreLanguageProvider = Substitute.For<ISLCoreLanguageProvider>();
            var constantsProvider = Substitute.For<ISLCoreConstantsProvider>();
            constantsProvider.ClientConstants.Returns(new ClientConstantInfoDto("SLVS_Integration_Tests", $"SLVS_Integration_Tests/{VersionHelper.SonarLintVersion}"));
            constantsProvider.BackendCapabilities.Returns([
                BackendCapability.PROJECT_SYNCHRONIZATION,
                BackendCapability.SECURITY_HOTSPOTS,
                BackendCapability.FULL_SYNCHRONIZATION
            ]);
            constantsProvider.TelemetryConstants.Returns(new TelemetryClientConstantAttributesDto("slvs_integration_tests", "SLVS Integration Tests",
                VersionHelper.SonarLintVersion, "17.0", new()));
            SetLanguagesConfigurationToDefaults(sLCoreLanguageProvider);

            var foldersProvider = Substitute.For<ISLCoreFoldersProvider>();
            foldersProvider.GetWorkFolders().Returns(new SLCoreFolders(storageRoot, workDir, userHome));

            var connectionProvider = Substitute.For<IServerConnectionsProvider>();
            connectionProvider.GetServerConnections().Returns(new Dictionary<string, ServerConnectionConfigurationDtoBase>());

            var pluginProvider = CreateProductionPluginProvider();

            var compatibleNodeLocator = Substitute.For<INodeLocationProvider>();
            compatibleNodeLocator.Get().Returns((string)null);

            var noOpActiveSolutionBoundTracker = Substitute.For<IActiveSolutionBoundTracker>();
            noOpActiveSolutionBoundTracker.CurrentConfiguration.Returns(BindingConfiguration.Standalone);
            var noOpConfigScopeUpdater = Substitute.For<IConfigScopeUpdater>();

            var focusOnNewCodeService = Substitute.For<IFocusOnNewCodeService>();
            focusOnNewCodeService.Current.Returns(new FocusOnNewCodeStatus(false));

            slCoreInstanceHandle = new SLCoreInstanceHandle(new SLCoreRpcFactory(slCoreTestProcessFactory, slCoreLocator,
                    new SLCoreJsonRpcFactory(new RpcMethodNameTransformer()),
                    new RpcDebugger(new FileSystem(), Path.Combine(privateFolder, "logrpc.log")),
                    SLCoreServiceProvider,
                    new SLCoreListenerSetUp(listenersToSetUp)),
                SLCoreServiceProvider,
                constantsProvider,
                sLCoreLanguageProvider,
                foldersProvider,
                connectionProvider,
                pluginProvider,
                compatibleNodeLocator,
                noOpActiveSolutionBoundTracker,
                noOpConfigScopeUpdater,
                slCoreRulesSettingsProvider,
                Substitute.For<ISlCoreTelemetryMigrationProvider>(),
                focusOnNewCodeService,
                CreateEnabledLanguagesServiceWithAllLanguagesEnabled(sLCoreLanguageProvider),
                Substitute.For<ISonarLintSettings>(),
                new NoOpThreadHandler());

            await InitializeAndWaitForSloopLog(testLogger);
            await WaitForAnalyzerDownloads();
        }
        finally
        {
            Environment.SetEnvironmentVariable("SONARLINT_LOG_RPC", null, EnvironmentVariableTarget.Process);
        }
    }

    private async Task InitializeAndWaitForSloopLog(TestLogger slCoreLogger)
    {
        var tcs = new TaskCompletionSource<bool>();
        EventHandler eventHandler = (_, _) => tcs.TrySetResult(true);
        slCoreLogger.LogMessageAdded += eventHandler;

        await slCoreInstanceHandle.InitializeAsync();

        try
        {
            await ConcurrencyTestHelper.WaitForTaskWithTimeout(tcs.Task, "sloop log", TimeSpan.FromSeconds(30));
        }
        finally
        {
            slCoreLogger.LogMessageAdded -= eventHandler;
        }
    }

    /// <summary>
    /// SLCore asks for the proxy to use before each analyzer download, and the download fails if nobody answers.
    /// </summary>
    private HttpConfigurationListener CreateHttpConfigurationListener()
    {
        var noSystemProxy = Substitute.For<ISystemProxyDetector>();
        noSystemProxy.GetProxyUri(Arg.Any<Uri>()).Returns(x => x.Arg<Uri>());
        return new HttpConfigurationListener(infrastructureLogger,
            Substitute.For<ICertificateChainValidator>(),
            Substitute.For<ICertificateDtoConverter>(),
            noSystemProxy,
            Substitute.For<IServerCertificateInvalidNotification>());
    }

    /// <summary>
    /// The plugins production hands over to SLCore, from a copy of the VSIX folder that holds them.
    /// </summary>
    private SLCoreEmbeddedPluginProvider CreateProductionPluginProvider()
    {
        var vsixRootLocator = Substitute.For<IVsixRootLocator>();
        vsixRootLocator.GetVsixRoot().Returns(AppDomain.CurrentDomain.BaseDirectory);
        var pluginProvider = new SLCoreEmbeddedPluginProvider(vsixRootLocator, infrastructureLogger, LanguageProvider.Instance);
        pluginProvider.ListJarFiles().Should().NotBeEmpty("the bundled plugins are copied next to the tests when they are built");
        return pluginProvider;
    }

    /// <summary>
    /// SLCore reports that analysis is ready while it still downloads analyzers, so tests would run without them.
    /// </summary>
    private async Task WaitForAnalyzerDownloads()
    {
        SLCoreServiceProvider.TryGetTransientService(out IPluginSLCoreService pluginService).Should().BeTrue();
        var stopwatch = Stopwatch.StartNew();
        while (true)
        {
            var statuses = (await pluginService.GetPluginStatusesAsync(new GetPluginStatusesParams(null))).pluginStatuses;
            var failed = statuses.Where(x => x.state == PluginStateDto.FAILED && x.source == ArtifactSourceDto.ON_DEMAND).Select(x => x.pluginName).ToList();
            failed.Should().BeEmpty("the local binaries server should serve every analyzer, see its output");
            var downloading = statuses.Where(x => x.state == PluginStateDto.DOWNLOADING).Select(x => x.pluginName).ToList();
            if (downloading.Count == 0)
            {
                return;
            }

            if (stopwatch.Elapsed > AnalyzerDownloadTimeout)
            {
                throw new TimeoutException($"Analyzers still downloading: {string.Join(", ", downloading)}");
            }

            await Task.Delay(TimeSpan.FromMilliseconds(200));
        }
    }

    private static IEnabledLanguagesService CreateEnabledLanguagesServiceWithAllLanguagesEnabled(ISLCoreLanguageProvider languageProvider)
    {
        // Without a saved choice only the default languages are enabled, so the tests enable every standalone language.
        // The value is computed before configuring the substitute: reading another substitute inside Returns breaks NSubstitute.
        var allStandaloneLanguages = languageProvider.LanguagesInStandaloneMode.ToList();
        var enabledLanguagesService = Substitute.For<IEnabledLanguagesService>();
        enabledLanguagesService.EffectiveEnabledLanguages().Returns(allStandaloneLanguages);
        return enabledLanguagesService;
    }

    private static void SetLanguagesConfigurationToDefaults(ISLCoreLanguageProvider languageProvider)
    {
        var defaultLanguageProvider = new SLCoreLanguageProvider(LanguageProvider.Instance);
        languageProvider.LanguagesInStandaloneMode.Returns(defaultLanguageProvider.LanguagesInStandaloneMode);
    }

    public void Dispose()
    {
        slCoreInstanceHandle?.Dispose();
    }

    private void SetUpLocalFolders()
    {
        privateFolder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "slcore", testName);
        storageRoot = Path.Combine(privateFolder, "storageRoot");
        workDir = Path.Combine(privateFolder, "workDir");
        userHome = Path.Combine(privateFolder, "userHome");

        if (Directory.Exists(privateFolder))
        {
            DeleteDirectoryForLongPaths(privateFolder);
        }

        Directory.CreateDirectory(privateFolder);
        Directory.CreateDirectory(storageRoot);
        Directory.CreateDirectory(workDir);
        Directory.CreateDirectory(userHome);
    }

    private static void DeleteDirectoryForLongPaths(string dirToDelete)
    {
        Directory.Delete(@"\\?\" + dirToDelete, true);
    }
}
