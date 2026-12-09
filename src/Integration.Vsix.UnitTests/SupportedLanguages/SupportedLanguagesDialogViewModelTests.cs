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
using SonarLint.VisualStudio.Integration.Vsix.Resources;
using SonarLint.VisualStudio.Integration.Vsix.SupportedLanguages;
using SonarLint.VisualStudio.SLCore;
using SonarLint.VisualStudio.SLCore.Configuration;
using SonarLint.VisualStudio.SLCore.Service.Plugin.Models;
using Language = SonarLint.VisualStudio.SLCore.Common.Models.Language;

namespace SonarLint.VisualStudio.Integration.UnitTests.SupportedLanguages;

[TestClass]
public class SupportedLanguagesDialogViewModelTests
{
    private static readonly PluginStatusDisplay[] DefaultPluginStatuses =
    [
        new("C#", PluginStateDto.ACTIVE, ArtifactSourceDto.EMBEDDED, "SonarQube for Visual Studio 1.0", Language.CS),
        new("Python", PluginStateDto.SYNCED, ArtifactSourceDto.SONARQUBE_SERVER, "SonarQube Server 10.8.1", Language.PYTHON),
        new("JS", PluginStateDto.DOWNLOADING, ArtifactSourceDto.EMBEDDED, string.Empty, Language.JS),
        new("Go", PluginStateDto.FAILED, null, string.Empty, Language.GO),
        new("Java", PluginStateDto.PREMIUM, null, string.Empty, Language.JAVA),
        new("COBOL", PluginStateDto.PREMIUM, null, string.Empty, Language.COBOL),
        new("Kotlin", PluginStateDto.UNSUPPORTED, null, string.Empty, Language.KOTLIN)
    ];

    private IPluginStatusesStore pluginStatusesStore;
    private IActiveConfigScopeTracker activeConfigScopeTracker;
    private ISLCoreHandler slCoreHandler;
    private IServerConnectionsRepository serverConnectionsRepository;
    private IConnectedModeUIManager connectedModeUiManager;
    private IThreadHandling threadHandling;
    private ITelemetryManager telemetryManager;
    private ISLCoreLanguageProvider languageProvider;
    private IEnabledLanguagesService enabledLanguagesService;
    private SupportedLanguagesDialogViewModel testSubject;

    [TestInitialize]
    public void TestInitialize()
    {
        pluginStatusesStore = Substitute.For<IPluginStatusesStore>();
        activeConfigScopeTracker = Substitute.For<IActiveConfigScopeTracker>();
        slCoreHandler = Substitute.For<ISLCoreHandler>();
        serverConnectionsRepository = Substitute.For<IServerConnectionsRepository>();
        connectedModeUiManager = Substitute.For<IConnectedModeUIManager>();
        threadHandling = Substitute.ForPartsOf<NoOpThreadHandler>();
        telemetryManager = Substitute.For<ITelemetryManager>();
        languageProvider = Substitute.For<ISLCoreLanguageProvider>();
        languageProvider.LanguagesInStandaloneMode.Returns(new[] { Language.CS, Language.JAVA });
        enabledLanguagesService = Substitute.For<IEnabledLanguagesService>();
        enabledLanguagesService.EffectiveEnabledLanguages().Returns(Array.Empty<Language>());

        pluginStatusesStore.GetAll().Returns(DefaultPluginStatuses);
        activeConfigScopeTracker.Current.Returns(new ConfigurationScope("MySolution"));
        serverConnectionsRepository.TryGetAll(out Arg.Any<IReadOnlyList<ServerConnection>>()).Returns(false);
        connectedModeUiManager.ShowManageBindingDialogAsync().Returns(Task.FromResult(true));

        testSubject = CreateViewModel();
    }

    [TestMethod]
    public void Ctor_InitializesCollectionsFromStore()
    {
        testSubject.AllPlugins.Should().BeEquivalentTo(DefaultPluginStatuses);
        testSubject.DisplayedPlugins.Select(p => p.PluginName).Should().BeEquivalentTo("C#", "Python", "JS", "Go");
        testSubject.PremiumPluginsTooltip.Should().Be(string.Format(Strings.PluginStatuses_PremiumPluginsTooltip, "Java, COBOL"));
        testSubject.FailedPluginsTooltip.Should().Be("Go");
    }

    [TestMethod]
    public void Ctor_StoreReturnsEmpty_CollectionsAreEmpty()
    {
        pluginStatusesStore.GetAll().Returns(Array.Empty<PluginStatusDisplay>());

        var emptyTestSubject = CreateViewModel();

        emptyTestSubject.AllPlugins.Should().BeEmpty();
        emptyTestSubject.DisplayedPlugins.Should().BeEmpty();
        emptyTestSubject.PremiumPluginsTooltip.Should().BeEmpty();
        emptyTestSubject.FailedPluginsTooltip.Should().BeEmpty();
    }

    [TestMethod]
    public void Ctor_SubscribesToEvents()
    {
        pluginStatusesStore.Received(1).PluginStatusesChanged += Arg.Any<EventHandler>();
        serverConnectionsRepository.Received(1).ConnectionChanged += Arg.Any<EventHandler>();
        activeConfigScopeTracker.ReceivedWithAnyArgs(1).CurrentConfigurationScopeChanged += Arg.Any<EventHandler<ConfigurationScopeChangedEventArgs>>();
    }

    [TestMethod]
    public void Tooltips_WhenNoSpecialPlugins_AreEmpty()
    {
        SimulatePluginStatusesChanged(new PluginStatusDisplay("C#", PluginStateDto.ACTIVE, ArtifactSourceDto.EMBEDDED, string.Empty, Language.CS));

        testSubject.PremiumPluginsTooltip.Should().BeEmpty();
        testSubject.FailedPluginsTooltip.Should().BeEmpty();
    }

    [TestMethod]
    public void BannerProperties_WhenNoConnection_ShowsPromotionWithSetUpButton()
    {
        SimulatePluginStatusesChanged(new PluginStatusDisplay("C#", PluginStateDto.ACTIVE, ArtifactSourceDto.EMBEDDED, string.Empty, Language.CS));

        testSubject.IsBannerPromotion.Should().BeTrue();
        testSubject.IsBannerError.Should().BeFalse();
        testSubject.PromotionBannerButtonText.Should().Be(Strings.PluginStatuses_BannerSetUpConnectionButton);
    }

    [TestMethod]
    public void BannerProperties_WhenNotBoundAndHasConnection_ShowsPromotionWithBindButton()
    {
        SimulatePluginStatusesChanged(new PluginStatusDisplay("C#", PluginStateDto.ACTIVE, ArtifactSourceDto.EMBEDDED, string.Empty, Language.CS));
        SimulateConnectionChanged(new ServerConnection.SonarQube(new Uri("http://localhost")));

        testSubject.IsBannerPromotion.Should().BeTrue();
        testSubject.IsBannerError.Should().BeFalse();
        testSubject.PromotionBannerButtonText.Should().Be(Strings.PluginStatuses_BannerBindProjectButton);
    }

    [TestMethod]
    public void BannerProperties_WhenBound_NoBanner()
    {
        SimulatePluginStatusesChanged(new PluginStatusDisplay("C#", PluginStateDto.ACTIVE, ArtifactSourceDto.EMBEDDED, string.Empty, Language.CS));
        SimulateConfigurationScopeChanged(new ConfigurationScope("MySolution", SonarProjectId: "project-key"));

        testSubject.IsBannerPromotion.Should().BeFalse();
        testSubject.IsBannerError.Should().BeFalse();
    }

    [TestMethod]
    public void BannerProperties_WhenNoSolutionOpen_NoBanner()
    {
        SimulatePluginStatusesChanged(new PluginStatusDisplay("C#", PluginStateDto.ACTIVE, ArtifactSourceDto.EMBEDDED, string.Empty, Language.CS));
        SimulateConfigurationScopeChanged(null);

        testSubject.IsBannerPromotion.Should().BeFalse();
        testSubject.IsBannerError.Should().BeFalse();
    }

    [TestMethod]
    public void BannerProperties_WhenPluginFailed_ShowsErrorNotPromotion()
    {
        testSubject.IsBannerPromotion.Should().BeFalse();
        testSubject.IsBannerError.Should().BeTrue();
    }

    [TestMethod]
    public void OnPluginStatusesChanged_UpdatesCollections()
    {
        var newPlugins = new[]
        {
            new PluginStatusDisplay("Ruby", PluginStateDto.ACTIVE, ArtifactSourceDto.EMBEDDED, string.Empty, Language.RUBY),
            new PluginStatusDisplay("COBOL", PluginStateDto.PREMIUM, null, string.Empty, Language.COBOL)
        };

        SimulatePluginStatusesChanged(newPlugins);

        testSubject.AllPlugins.Should().BeEquivalentTo(newPlugins);
        testSubject.DisplayedPlugins.Single().PluginName.Should().Be("Ruby");
        testSubject.PremiumPluginsTooltip.Should().Be(string.Format(Strings.PluginStatuses_PremiumPluginsTooltip, "COBOL"));
        testSubject.FailedPluginsTooltip.Should().BeEmpty();
    }

    [TestMethod]
    public void OnPluginStatusesChanged_DelegatesThreadingAndRaisesPropertyChanged()
    {
        threadHandling.ClearReceivedCalls();
        var raisedProperties = new List<string>();
        testSubject.PropertyChanged += (_, args) => raisedProperties.Add(args.PropertyName);

        pluginStatusesStore.PluginStatusesChanged += Raise.EventWith(EventArgs.Empty);

        threadHandling.Received(1).RunOnBackgroundThread(Arg.Any<Func<Task<int>>>());
        threadHandling.Received(1).RunOnUIThreadAsync(Arg.Any<Action>());
        raisedProperties.Should().Contain(nameof(SupportedLanguagesDialogViewModel.PremiumPluginsTooltip));
        raisedProperties.Should().Contain(nameof(SupportedLanguagesDialogViewModel.FailedPluginsTooltip));
        raisedProperties.Should().Contain(nameof(SupportedLanguagesDialogViewModel.IsBannerPromotion));
        raisedProperties.Should().Contain(nameof(SupportedLanguagesDialogViewModel.IsBannerError));
        raisedProperties.Should().Contain(nameof(SupportedLanguagesDialogViewModel.PromotionBannerButtonText));
    }

    [TestMethod]
    public void OnConnectionChanged_DelegatesThreadingAndRaisesPropertyChanged()
    {
        threadHandling.ClearReceivedCalls();
        var raisedProperties = new List<string>();
        testSubject.PropertyChanged += (_, args) => raisedProperties.Add(args.PropertyName);

        serverConnectionsRepository.ConnectionChanged += Raise.EventWith(EventArgs.Empty);

        threadHandling.Received(1).RunOnBackgroundThread(Arg.Any<Func<Task<int>>>());
        threadHandling.Received(1).RunOnUIThreadAsync(Arg.Any<Action>());
        raisedProperties.Should().Contain(nameof(SupportedLanguagesDialogViewModel.IsBannerPromotion));
        raisedProperties.Should().Contain(nameof(SupportedLanguagesDialogViewModel.IsBannerError));
        raisedProperties.Should().Contain(nameof(SupportedLanguagesDialogViewModel.PromotionBannerButtonText));
    }

    [TestMethod]
    public void OnConfigurationScopeChanged_DelegatesThreadingAndRaisesPropertyChanged()
    {
        threadHandling.ClearReceivedCalls();
        var raisedProperties = new List<string>();
        testSubject.PropertyChanged += (_, args) => raisedProperties.Add(args.PropertyName);

        activeConfigScopeTracker.CurrentConfigurationScopeChanged += Raise.EventWith(new ConfigurationScopeChangedEventArgs(true));

        threadHandling.Received(1).RunOnBackgroundThread(Arg.Any<Func<Task<int>>>());
        threadHandling.Received(1).RunOnUIThreadAsync(Arg.Any<Action>());
        raisedProperties.Should().Contain(nameof(SupportedLanguagesDialogViewModel.IsBannerPromotion));
        raisedProperties.Should().Contain(nameof(SupportedLanguagesDialogViewModel.IsBannerError));
        raisedProperties.Should().Contain(nameof(SupportedLanguagesDialogViewModel.PromotionBannerButtonText));
    }

    [TestMethod]
    public void SetUpConnection_OpensManageBindingDialog()
    {
        testSubject.SetUpConnection();

        telemetryManager.Received(1).SupportedLanguagesPanelCtaClicked();
        connectedModeUiManager.Received(1).ShowManageBindingDialogAsync();
    }

    [TestMethod]
    public void RestartBackend_ForcesRestartSloop()
    {
        testSubject.RestartBackend();

        slCoreHandler.Received(1).ForceRestartSloop();
        pluginStatusesStore.Received(1).Clear();
    }

    [TestMethod]
    public void DisabledLanguages_StayVisible_AndAreToggleable()
    {
        var subject = CreateViewModelWith(
            new PluginStatusDisplay("Java", PluginStateDto.DISABLED, null, string.Empty, Language.JAVA),
            new PluginStatusDisplay("C#", PluginStateDto.ACTIVE, ArtifactSourceDto.EMBEDDED, string.Empty, Language.CS),
            new PluginStatusDisplay("COBOL", PluginStateDto.PREMIUM, null, string.Empty, Language.COBOL),
            new PluginStatusDisplay("Kotlin", PluginStateDto.UNSUPPORTED, null, string.Empty, Language.KOTLIN));

        subject.DisplayedPlugins.Select(plugin => plugin.PluginName).Should().BeEquivalentTo("Java", "C#", "COBOL");
        var javaRow = subject.LanguageRows.Single(row => row.PluginName == "Java");
        javaRow.IsToggleable.Should().BeTrue();
        javaRow.IsLanguageEnabled.Should().BeFalse();
    }

    [TestMethod]
    public void LanguageCheckbox_ReflectsTheSavedSelectionRatherThanPluginState()
    {
        var subject = CreateViewModelWith(
            new[] { Language.JAVA },
            new PluginStatusDisplay("Java", PluginStateDto.DISABLED, null, string.Empty, Language.JAVA),
            new PluginStatusDisplay("C#", PluginStateDto.ACTIVE, ArtifactSourceDto.EMBEDDED, string.Empty, Language.CS));

        subject.LanguageRows.Single(row => row.PluginName == "Java").IsLanguageEnabled.Should().BeTrue();
        subject.LanguageRows.Single(row => row.PluginName == "C#").IsLanguageEnabled.Should().BeFalse();
        subject.HasPendingChanges.Should().BeFalse();
    }

    [TestMethod]
    public void ConnectedOnlyLanguages_AreNotToggleable()
    {
        var subject = CreateViewModelWith(new PluginStatusDisplay("T-SQL", PluginStateDto.SYNCED, null, string.Empty, Language.TSQL));

        var row = subject.LanguageRows.Single();
        row.IsToggleable.Should().BeFalse();
        row.IsLanguageEnabled = true;

        row.IsLanguageEnabled.Should().BeFalse();
        subject.HasPendingChanges.Should().BeFalse();
        subject.ApplyCommand.CanExecute().Should().BeFalse();
    }

    [TestMethod]
    public void PremiumAndUnsupportedRows_AreNotToggleable()
    {
        var premium = new SupportedLanguageRowViewModel(
            new PluginStatusDisplay("COBOL", PluginStateDto.PREMIUM, null, string.Empty, Language.COBOL),
            (_, _) => Assert.Fail("Premium rows must not change the selection"));
        var unsupported = new SupportedLanguageRowViewModel(
            new PluginStatusDisplay("Kotlin", PluginStateDto.UNSUPPORTED, null, string.Empty, Language.KOTLIN),
            (_, _) => Assert.Fail("Unsupported rows must not change the selection"));

        premium.IsToggleable.Should().BeFalse();
        unsupported.IsToggleable.Should().BeFalse();
        premium.IsLanguageEnabled = true;
        unsupported.IsLanguageEnabled = true;

        premium.IsLanguageEnabled.Should().BeFalse();
        unsupported.IsLanguageEnabled.Should().BeFalse();
    }

    [TestMethod]
    public void ApplyCommand_WhenNothingChanged_CannotExecute()
    {
        var subject = CreateViewModelWith(new[] { Language.CS }, JavaAndCSharp());

        subject.HasPendingChanges.Should().BeFalse();
        subject.ApplyCommand.CanExecute().Should().BeFalse();
    }

    [TestMethod]
    public void TogglingACheckbox_ChangesOnlyThePendingSelection()
    {
        var subject = CreateViewModelWith(new[] { Language.CS }, JavaAndCSharp());

        subject.LanguageRows.Single(row => row.PluginName == "Java").IsLanguageEnabled = true;

        subject.HasPendingChanges.Should().BeTrue();
        subject.ApplyCommand.CanExecute().Should().BeTrue();
        enabledLanguagesService.DidNotReceiveWithAnyArgs().SaveSelection(default);
    }

    [TestMethod]
    public void TogglingACheckboxBack_RestoresTheSavedSelection_AndApplyIsDisabledAgain()
    {
        var subject = CreateViewModelWith(new[] { Language.CS }, JavaAndCSharp());
        var javaRow = subject.LanguageRows.Single(row => row.PluginName == "Java");

        javaRow.IsLanguageEnabled = true;
        javaRow.IsLanguageEnabled = false;

        subject.HasPendingChanges.Should().BeFalse();
        subject.ApplyCommand.CanExecute().Should().BeFalse();
    }

    [TestMethod]
    public void TogglingACheckbox_RaisesHasPendingChanges()
    {
        var subject = CreateViewModelWith(new[] { Language.CS }, JavaAndCSharp());
        var raised = new List<string>();
        subject.PropertyChanged += (_, args) => raised.Add(args.PropertyName);

        subject.LanguageRows.Single(row => row.PluginName == "Java").IsLanguageEnabled = true;

        raised.Should().Contain(nameof(SupportedLanguagesDialogViewModel.HasPendingChanges));
    }

    [TestMethod]
    public void Apply_SavesThePendingSelectionOnce_AndTheSelectionIsNoLongerPending()
    {
        var subject = CreateViewModelWith(new[] { Language.CS }, JavaAndCSharp());
        subject.LanguageRows.Single(row => row.PluginName == "Java").IsLanguageEnabled = true;
        subject.LanguageRows.Single(row => row.PluginName == "C#").IsLanguageEnabled = false;

        subject.ApplyCommand.Execute();

        enabledLanguagesService.Received(1).SaveSelection(Arg.Is<IReadOnlyCollection<Language>>(selection => selection.SequenceEqual(new[] { Language.JAVA })));
        subject.HasPendingChanges.Should().BeFalse();
        subject.ApplyCommand.CanExecute().Should().BeFalse();
    }

    [TestMethod]
    public void Apply_WhenNothingChanged_DoesNotSave()
    {
        var subject = CreateViewModelWith(new[] { Language.CS }, JavaAndCSharp());

        subject.Apply();

        enabledLanguagesService.DidNotReceiveWithAnyArgs().SaveSelection(default);
    }

    [TestMethod]
    public void Apply_AfterApplying_ANewChangeIsComparedWithTheAppliedSelection()
    {
        var subject = CreateViewModelWith(new[] { Language.CS }, JavaAndCSharp());
        subject.LanguageRows.Single(row => row.PluginName == "Java").IsLanguageEnabled = true;
        subject.Apply();

        subject.LanguageRows.Single(row => row.PluginName == "Java").IsLanguageEnabled = false;

        subject.HasPendingChanges.Should().BeTrue();
    }

    [TestMethod]
    public void PendingSelection_SurvivesAStatusRefresh()
    {
        var subject = CreateViewModelWith(new[] { Language.CS }, JavaAndCSharp());
        subject.LanguageRows.Single(row => row.PluginName == "Java").IsLanguageEnabled = true;

        pluginStatusesStore.PluginStatusesChanged += Raise.EventWith(EventArgs.Empty);

        subject.LanguageRows.Single(row => row.PluginName == "Java").IsLanguageEnabled.Should().BeTrue();
        subject.HasPendingChanges.Should().BeTrue();
    }

    [TestMethod]
    public void Rows_AreSortedLikeIntelliJ_ConnectedOnlyLast_ThenSavedSelectionFirst_ThenByNameIgnoringCase()
    {
        languageProvider.LanguagesInStandaloneMode.Returns(new[] { Language.CS, Language.JAVA, Language.JS, Language.CSS, Language.VBNET });
        var subject = CreateViewModelWith(
            new[] { Language.VBNET, Language.JS },
            new PluginStatusDisplay("T-SQL", PluginStateDto.SYNCED, null, string.Empty, Language.TSQL),
            new PluginStatusDisplay("css", PluginStateDto.ACTIVE, ArtifactSourceDto.EMBEDDED, string.Empty, Language.CSS),
            new PluginStatusDisplay("VB.NET", PluginStateDto.ACTIVE, ArtifactSourceDto.EMBEDDED, string.Empty, Language.VBNET),
            new PluginStatusDisplay("Java", PluginStateDto.DISABLED, null, string.Empty, Language.JAVA),
            new PluginStatusDisplay("JS", PluginStateDto.ACTIVE, ArtifactSourceDto.EMBEDDED, string.Empty, Language.JS),
            new PluginStatusDisplay("C#", PluginStateDto.ACTIVE, ArtifactSourceDto.EMBEDDED, string.Empty, Language.CS),
            new PluginStatusDisplay("Ansible", PluginStateDto.SYNCED, ArtifactSourceDto.SONARQUBE_SERVER, string.Empty, Language.ANSIBLE));

        subject.LanguageRows.Select(row => row.PluginName).Should().Equal("JS", "VB.NET", "C#", "css", "Java", "Ansible", "T-SQL");
    }

    [TestMethod]
    public void Rows_DoNotMoveWhenToggled_ButAreReorderedAfterApply()
    {
        var subject = CreateViewModelWith(new[] { Language.JAVA }, JavaAndCSharp());
        subject.LanguageRows.Select(row => row.PluginName).Should().Equal("Java", "C#");

        subject.LanguageRows.Single(row => row.PluginName == "C#").IsLanguageEnabled = true;
        subject.LanguageRows.Single(row => row.PluginName == "Java").IsLanguageEnabled = false;

        subject.LanguageRows.Select(row => row.PluginName).Should().Equal("Java", "C#");

        subject.Apply();

        subject.LanguageRows.Select(row => row.PluginName).Should().Equal("C#", "Java");
    }

    [TestMethod]
    public void DisabledLanguages_StayVisible()
    {
        SimulatePluginStatusesChanged(
            new PluginStatusDisplay("Java", PluginStateDto.DISABLED, null, string.Empty, Language.JAVA),
            new PluginStatusDisplay("COBOL", PluginStateDto.PREMIUM, null, string.Empty, Language.COBOL));

        testSubject.DisplayedPlugins.Select(plugin => plugin.PluginName).Should().BeEquivalentTo("Java", "COBOL");
    }

    [TestMethod]
    public void PremiumLanguagesOnlyAvailableWhenConnected_AreListedAsConnectedOnly()
    {
        var subject = CreateViewModelWith(
            new PluginStatusDisplay("COBOL", PluginStateDto.PREMIUM, null, string.Empty, Language.COBOL),
            new PluginStatusDisplay("Java", PluginStateDto.ACTIVE, ArtifactSourceDto.EMBEDDED, string.Empty, Language.JAVA));

        var cobol = subject.LanguageRows.Single(row => row.PluginName == "COBOL");
        cobol.State.Should().Be(PluginStateDto.PREMIUM);
        cobol.IsToggleable.Should().BeFalse();
        subject.LanguageRows.Select(row => row.PluginName).Should().Equal("Java", "COBOL");
    }

    [TestMethod]
    public void PremiumStandaloneLanguage_IsNotListed()
    {
        var subject = CreateViewModelWith(new PluginStatusDisplay("Java", PluginStateDto.PREMIUM, null, string.Empty, Language.JAVA));

        subject.LanguageRows.Should().BeEmpty();
    }

    [TestMethod]
    public void Dispose_UnsubscribesFromAllEvents()
    {
        testSubject.Dispose();

        pluginStatusesStore.Received(1).PluginStatusesChanged -= Arg.Any<EventHandler>();
        serverConnectionsRepository.Received(1).ConnectionChanged -= Arg.Any<EventHandler>();
        activeConfigScopeTracker.ReceivedWithAnyArgs(1).CurrentConfigurationScopeChanged -= Arg.Any<EventHandler<ConfigurationScopeChangedEventArgs>>();
    }

    private static PluginStatusDisplay[] JavaAndCSharp() =>
    [
        new("Java", PluginStateDto.DISABLED, null, string.Empty, Language.JAVA),
        new("C#", PluginStateDto.ACTIVE, ArtifactSourceDto.EMBEDDED, string.Empty, Language.CS)
    ];

    private SupportedLanguagesDialogViewModel CreateViewModelWith(params PluginStatusDisplay[] plugins) => CreateViewModelWith(Array.Empty<Language>(), plugins);

    private SupportedLanguagesDialogViewModel CreateViewModelWith(Language[] savedSelection, params PluginStatusDisplay[] plugins)
    {
        enabledLanguagesService.EffectiveEnabledLanguages().Returns(savedSelection);
        pluginStatusesStore.GetAll().Returns(plugins);
        return CreateViewModel();
    }

    private SupportedLanguagesDialogViewModel CreateViewModel() =>
        new(new SupportedLanguagesDialogDependencies(
            pluginStatusesStore,
            activeConfigScopeTracker,
            slCoreHandler,
            serverConnectionsRepository,
            connectedModeUiManager,
            threadHandling,
            telemetryManager), languageProvider, enabledLanguagesService);

    private void SimulatePluginStatusesChanged(params PluginStatusDisplay[] plugins)
    {
        pluginStatusesStore.GetAll().Returns(plugins);
        pluginStatusesStore.PluginStatusesChanged += Raise.EventWith(EventArgs.Empty);
    }

    private void SimulateConnectionChanged(ServerConnection connection)
    {
        serverConnectionsRepository.TryGetAll(out Arg.Any<IReadOnlyList<ServerConnection>>()).Returns(callInfo =>
        {
            callInfo[0] = new List<ServerConnection> { connection };
            return true;
        });
        serverConnectionsRepository.ConnectionChanged += Raise.EventWith(EventArgs.Empty);
    }

    private void SimulateConfigurationScopeChanged(ConfigurationScope configScope)
    {
        activeConfigScopeTracker.Current.Returns(configScope);
        activeConfigScopeTracker.CurrentConfigurationScopeChanged += Raise.EventWith(new ConfigurationScopeChangedEventArgs(true));
    }
}
