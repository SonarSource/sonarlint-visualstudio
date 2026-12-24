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

using System.Collections.Immutable;
using System.Diagnostics;
using System.IO;
using System.IO.Abstractions;
using System.Linq;
using SonarLint.VisualStudio.Core;
using SonarLint.VisualStudio.Core.Binding;
using SonarLint.VisualStudio.Core.Telemetry.Legacy;
using SonarLint.VisualStudio.Core.UserRuleSettings;
using SonarLint.VisualStudio.Core.VsInfo;
using SonarLint.VisualStudio.Infrastructure.VS;
using SonarLint.VisualStudio.Infrastructure.VS.Initialization;
using SonarLint.VisualStudio.Integration;
using SonarLint.VisualStudio.Integration.Service;
using SonarLint.VisualStudio.Integration.SLCore;
using SonarLint.VisualStudio.Integration.Vsix.Helpers;
using SonarLint.VisualStudio.Integration.Vsix.SLCore;
using SonarLint.VisualStudio.IssueVisualization.NewCode;
using SonarLint.VisualStudio.SLCore.Analysis;
using SonarLint.VisualStudio.SLCore.Configuration;
using SonarLint.VisualStudio.SLCore.Core;
using SonarLint.VisualStudio.SLCore.Core.Process;
using SonarLint.VisualStudio.SLCore.IntegrationTests.LocalBinaries;
using SonarLint.VisualStudio.SLCore.Listeners.Implementation.Http;
using SonarLint.VisualStudio.SLCore.NodeJS.Locator;
using SonarLint.VisualStudio.SLCore.Notification;
using SonarLint.VisualStudio.SLCore.Protocol;
using SonarLint.VisualStudio.SLCore.Service.Lifecycle.Models;
using SonarLint.VisualStudio.SLCore.Service.Plugin;
using SonarLint.VisualStudio.SLCore.Service.Plugin.Models;
using SonarLint.VisualStudio.SLCore.Service.Rules.Models;
using SonarLint.VisualStudio.SLCore.State;
using SonarLint.VisualStudio.SLCore.Monitoring;

namespace SonarLint.VisualStudio.SLCore.IntegrationTests;

/// <summary>
/// Starts SLCore the way the extension does, through <see cref="SLCoreHandler.EnableSloop"/>, with the production classes.
/// Only what needs Visual Studio or its UI, or would read or change the data of the user running the tests, is substituted.
/// </summary>
public sealed class SLCoreTestRunner : IDisposable
{
    private static readonly TimeSpan StartTimeout = TimeSpan.FromMinutes(2);
    private static readonly TimeSpan AnalyzerDownloadTimeout = TimeSpan.FromMinutes(5);
    private readonly ILogger infrastructureLogger;

    // Separate from the infrastructure logger, which the tests expect to stay empty
    private readonly ILogger productionLogger = new TestLogger();
    private readonly IThreadHandling threadHandling = new NoOpThreadHandler();
    private readonly List<ISLCoreListener> listenersToSetUp = new();
    private readonly ISLCoreProcessFactory slCoreProcessFactory;
    private readonly IMonitoringService monitoringService = Substitute.For<IMonitoringService>();
    private readonly IUserSettingsProvider userSettingsProvider = Substitute.For<IUserSettingsProvider>();
    private readonly SlCoreRuleSettings slCoreRuleSettings;
    private readonly string testName;
    private string privateFolder;
    private string storageRoot;
    private string workDir;
    private string userHome;
    private SLCoreHandler slCoreHandler;
    private bool restartRequested;
    internal readonly SLCoreServiceProvider SLCoreServiceProvider;
    internal readonly ActiveConfigScopeTracker ActiveConfigScopeTracker;

    public SLCoreTestRunner(ILogger infrastructureLogger, ILogger slCoreStdErrorLogger, string testName)
    {
        this.infrastructureLogger = infrastructureLogger;

        SLCoreServiceProvider = new SLCoreServiceProvider(threadHandling, infrastructureLogger);
        ActiveConfigScopeTracker = new ActiveConfigScopeTracker(SLCoreServiceProvider, new AsyncLockFactory(), threadHandling, productionLogger);
        slCoreRuleSettings = new SlCoreRuleSettings(productionLogger, userSettingsProvider, SLCoreServiceProvider);

        this.testName = testName;

        SetUpLocalFolders();
        SetUserRules([]);

        slCoreProcessFactory = new SLCoreProcessFactory(
            new SLCoreErrorLoggerFactory(slCoreStdErrorLogger, threadHandling),
            monitoringService);

        listenersToSetUp.Add(CreateHttpConfigurationListener());
    }

    public void AddListener(ISLCoreListener listener)
    {
        if (slCoreHandler is not null)
        {
            throw new InvalidOperationException("Listening already started");
        }
        listenersToSetUp.Add(listener);
    }

    /// <summary>
    /// The rules the user configured before SLCore starts.
    /// </summary>
    public void SetUserRules(Dictionary<string, RuleConfig> rules) =>
        userSettingsProvider.UserSettings.Returns(new UserSettings(new AnalysisSettings(rules.ToImmutableDictionary()), AppDomain.CurrentDomain.BaseDirectory));

    /// <summary>
    /// The user changes their rules while SLCore runs.
    /// </summary>
    public void UpdateUserRules(Dictionary<string, RuleConfig> rules)
    {
        SetUserRules(rules);
        slCoreRuleSettings.UpdateStandaloneRulesConfiguration();
    }

    public async Task Start(TestLogger testLogger)
    {
        try
        {
            Environment.SetEnvironmentVariable("SONARLINT_LOG_RPC", "true", EnvironmentVariableTarget.Process);

            var started = new TaskCompletionSource<bool>();
            // Production initializes monitoring once SLCore is initialized
            monitoringService.When(x => x.Init()).Do(_ => started.TrySetResult(true));
            var restartNotification = Substitute.For<ISloopRestartFailedNotificationService>();
            restartNotification.When(x => x.Show(Arg.Any<Action>())).Do(_ =>
            {
                restartRequested = true;
                started.TrySetException(new InvalidOperationException("SLCore stopped, see the logs"));
            });
            slCoreHandler = CreateSLCoreHandler(restartNotification);

            var firstSloopLog = new TaskCompletionSource<bool>();
            EventHandler onLog = (_, _) => firstSloopLog.TrySetResult(true);
            testLogger.LogMessageAdded += onLog;
            try
            {
                slCoreHandler.EnableSloop();
                await ConcurrencyTestHelper.WaitForTaskWithTimeout(started.Task, "SLCore initialization", StartTimeout);
                await started.Task;
                await ConcurrencyTestHelper.WaitForTaskWithTimeout(firstSloopLog.Task, "sloop log", TimeSpan.FromSeconds(30));
            }
            finally
            {
                testLogger.LogMessageAdded -= onLog;
            }

            await WaitForAnalyzerDownloads();
        }
        catch
        {
            // The caller does not get the runner back when it fails to start, so nobody else would stop SLCore
            slCoreHandler?.Dispose();
            throw;
        }
        finally
        {
            Environment.SetEnvironmentVariable("SONARLINT_LOG_RPC", null, EnvironmentVariableTarget.Process);
        }
    }

    private SLCoreHandler CreateSLCoreHandler(ISloopRestartFailedNotificationService restartNotification)
    {
        // The Visual Studio settings store: the user enabled every language that standalone mode offers
        var languageProvider = new SLCoreLanguageProvider(LanguageProvider.Instance);
        var enabledLanguages = EnabledLanguagesSerializer.Serialize(languageProvider.LanguagesInStandaloneMode);
        var settings = Substitute.For<ISonarLintSettings>();
        settings.EnabledLanguages.Returns(enabledLanguages);

        var vsixRootLocator = Substitute.For<IVsixRootLocator>();
        vsixRootLocator.GetVsixRoot().Returns(DependencyLocator.SloopBasePath);
        var slCoreLocator = new LocalBinariesSLCoreLocator(
            new SLCoreLocator(vsixRootLocator, string.Empty, settings, new GlobalJreProvider(productionLogger), productionLogger, new FileSystem()),
            LocalBinariesServer.Shared.Url);

        var vsInfoProvider = Substitute.For<IVsInfoProvider>();
        vsInfoProvider.Name.Returns("SLVS_Integration_Tests");
        vsInfoProvider.Version.Returns((IVsVersion)null);
        var constantsProvider = new NothingReportedConstantsProvider(new SLCoreConstantsProvider(new UserAgentProvider(vsInfoProvider), vsInfoProvider));

        // The production folders are shared with the extension installed on the machine
        var foldersProvider = Substitute.For<ISLCoreFoldersProvider>();
        foldersProvider.GetWorkFolders().Returns(new SLCoreFolders(storageRoot, workDir, userHome));

        // The user has no connection and no telemetry data
        var connectionsRepository = Substitute.For<IServerConnectionsRepository>();
        connectionsRepository.TryGetAll(out Arg.Any<IReadOnlyList<ServerConnection>>()).Returns(x =>
        {
            x[0] = new List<ServerConnection>();
            return true;
        });
        var connectionsProvider = new ServerConnectionsProvider(connectionsRepository);
        var telemetryDataRepository = Substitute.For<ITelemetryDataRepository>();

        // No Visual Studio solution is open
        var solutionBoundTracker = Substitute.For<IActiveSolutionBoundTracker>();
        solutionBoundTracker.CurrentConfiguration.Returns(BindingConfiguration.Standalone);
        var solutionInfoProvider = Substitute.For<ISolutionInfoProvider>();
        solutionInfoProvider.GetSolutionName().Returns((string)null);

        var asyncLockFactory = new AsyncLockFactory();
        var instanceFactory = new SLCoreInstanceFactory(
            new SLCoreRpcFactory(slCoreProcessFactory, slCoreLocator,
                new SLCoreJsonRpcFactory(new RpcMethodNameTransformer()),
                new RpcDebugger(new FileSystem(), Path.Combine(privateFolder, "logrpc.log")),
                SLCoreServiceProvider,
                new SLCoreListenerSetUp(listenersToSetUp)),
            SLCoreServiceProvider,
            constantsProvider,
            languageProvider,
            foldersProvider,
            connectionsProvider,
            CreatePluginProvider(),
            new EnvironmentVariableNodeLocationProvider(productionLogger),
            solutionBoundTracker,
            new ConfigScopeUpdater(ActiveConfigScopeTracker, solutionInfoProvider, new Lazy<ISLCoreHandler>(() => slCoreHandler), threadHandling),
            slCoreRuleSettings,
            new SlCoreTelemetryMigrationProvider(telemetryDataRepository),
            new FocusOnNewCodeService(settings, new InitializationProcessorFactory(asyncLockFactory, threadHandling, productionLogger),
                SLCoreServiceProvider, ActiveConfigScopeTracker, threadHandling, productionLogger),
            new EnabledLanguagesService(settings, languageProvider, SLCoreServiceProvider, ActiveConfigScopeTracker, threadHandling, productionLogger),
            settings,
            threadHandling);

        var instanceHandler = new SLCoreInstanceHandler(
            instanceFactory,
            new AliveConnectionTracker(SLCoreServiceProvider, connectionsProvider, connectionsRepository, asyncLockFactory, threadHandling),
            ActiveConfigScopeTracker,
            monitoringService,
            threadHandling,
            productionLogger);

        // A single start: production restarts SLCore when it stops, which would hide a failure
        return new SLCoreHandler(instanceHandler, restartNotification, 1, threadHandling);
    }

    private HttpConfigurationListener CreateHttpConfigurationListener() =>
        new(infrastructureLogger,
            new CertificateChainValidator(productionLogger),
            new CertificateDtoConverter(),
            new SystemProxyDetector(),
            Substitute.For<IServerCertificateInvalidNotification>());

    /// <summary>
    /// The plugins production hands over to SLCore, from a copy of the VSIX folder that holds them.
    /// </summary>
    private SLCoreEmbeddedPluginProvider CreatePluginProvider()
    {
        var pluginProvider = new SLCoreEmbeddedPluginProvider(new VsixRootLocator(), infrastructureLogger, LanguageProvider.Instance);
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

    /// <summary>
    /// To be called once a test is done with SLCore. Not part of <see cref="Dispose"/>, where it would hide the failure of a test.
    /// </summary>
    public void VerifySloopDidNotStop() => restartRequested.Should().BeFalse("SLCore should not stop during a test, see the logs");

    public void Dispose() => slCoreHandler?.Dispose();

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

    /// <summary>
    /// The production constants, without the capabilities that would report the test runs as usage or errors of the product.
    /// </summary>
    private sealed class NothingReportedConstantsProvider(ISLCoreConstantsProvider production) : ISLCoreConstantsProvider
    {
        public ClientConstantInfoDto ClientConstants => production.ClientConstants;

        public HashSet<BackendCapability> BackendCapabilities =>
            [..production.BackendCapabilities.Except([BackendCapability.TELEMETRY, BackendCapability.MONITORING])];

        public TelemetryClientConstantAttributesDto TelemetryConstants => production.TelemetryConstants;
    }
}
