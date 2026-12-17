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

using SonarLint.VisualStudio.ConnectedMode.Hotspots;
using SonarLint.VisualStudio.Core.ConfigurationScope;
using SonarLint.VisualStudio.TestInfrastructure;

namespace SonarLint.VisualStudio.ConnectedMode.UnitTests.Hotspots;

[TestClass]
public class HotspotsAvailabilityStoreTests
{
    private const string ScopeId = "scope";

    private IActiveConfigScopeTracker activeConfigScopeTracker;
    private HotspotsAvailabilityStore testSubject;
    private int availabilityChangedCount;

    [TestInitialize]
    public void TestInitialize()
    {
        activeConfigScopeTracker = Substitute.For<IActiveConfigScopeTracker>();
        SetCurrentScope(ScopeId);
        testSubject = new HotspotsAvailabilityStore(activeConfigScopeTracker);
        testSubject.AvailabilityChanged += (_, _) => availabilityChangedCount++;
    }

    [TestMethod]
    public void MefCtor_CheckIsExported() =>
        MefTestHelpers.CheckTypeCanBeImported<HotspotsAvailabilityStore, IHotspotsAvailabilityStore>(
            MefTestHelpers.CreateExport<IActiveConfigScopeTracker>());

    [TestMethod]
    public void MefCtor_CheckIsSingleton() =>
        MefTestHelpers.CheckIsSingletonMefComponent<HotspotsAvailabilityStore>();

    [TestMethod]
    public void Ctor_SubscribesToConfigScopeChanges() =>
        activeConfigScopeTracker.Received(1).CurrentConfigurationScopeChanged += Arg.Any<EventHandler<ConfigurationScopeChangedEventArgs>>();

    [TestMethod]
    public void Dispose_UnsubscribesFromConfigScopeChanges()
    {
        testSubject.Dispose();

        activeConfigScopeTracker.Received(1).CurrentConfigurationScopeChanged -= Arg.Any<EventHandler<ConfigurationScopeChangedEventArgs>>();
    }

    [TestMethod]
    public void AreAvailable_NothingReceived_IsTrue()
    {
        testSubject.AreAvailable.Should().BeTrue();
        testSubject.IsAvailable(ScopeId).Should().BeTrue();
    }

    [TestMethod]
    public void TryUpdate_ActiveScope_StoresTheValue()
    {
        testSubject.TryUpdate(ScopeId, false).Should().BeTrue();

        testSubject.AreAvailable.Should().BeFalse();
        testSubject.IsAvailable(ScopeId).Should().BeFalse();
    }

    [TestMethod]
    public void TryUpdate_ActiveScope_ValueRestored_IsAvailableAgain()
    {
        testSubject.TryUpdate(ScopeId, false);
        testSubject.TryUpdate(ScopeId, true);

        testSubject.AreAvailable.Should().BeTrue();
    }

    [TestMethod]
    [DataRow("another scope")]
    [DataRow(null)]
    public void TryUpdate_NotTheActiveScope_IsIgnored(string scopeId)
    {
        testSubject.TryUpdate(scopeId, false).Should().BeFalse();

        testSubject.AreAvailable.Should().BeTrue();
        availabilityChangedCount.Should().Be(0);
    }

    [TestMethod]
    public void TryUpdate_NoActiveScope_IsIgnored()
    {
        SetCurrentScope(null);

        testSubject.TryUpdate(ScopeId, false).Should().BeFalse();

        testSubject.AreAvailable.Should().BeTrue();
    }

    [TestMethod]
    public void IsAvailable_AnotherScope_IsTrue()
    {
        testSubject.TryUpdate(ScopeId, false);

        testSubject.IsAvailable("another scope").Should().BeTrue();
    }

    [TestMethod]
    public void TryUpdate_ValueChanges_RaisesEventOnce()
    {
        testSubject.TryUpdate(ScopeId, false);
        testSubject.TryUpdate(ScopeId, false);

        availabilityChangedCount.Should().Be(1);
    }

    [TestMethod]
    public void TryUpdate_AvailableWhenAlreadyAvailable_DoesNotRaiseEvent()
    {
        testSubject.TryUpdate(ScopeId, true);

        availabilityChangedCount.Should().Be(0);
    }

    [TestMethod]
    public void TryUpdate_ValueRestored_RaisesEventAgain()
    {
        testSubject.TryUpdate(ScopeId, false);
        testSubject.TryUpdate(ScopeId, true);

        availabilityChangedCount.Should().Be(2);
    }

    [TestMethod]
    public void ConfigScopeChanged_AnotherScopeIsActive_ForgetsTheValueAndRaisesEvent()
    {
        testSubject.TryUpdate(ScopeId, false);
        availabilityChangedCount = 0;

        RaiseDefinitionChanged("another scope");

        testSubject.AreAvailable.Should().BeTrue();
        availabilityChangedCount.Should().Be(1);
    }

    [TestMethod]
    public void ConfigScopeChanged_NoScopeIsActive_ForgetsTheValue()
    {
        testSubject.TryUpdate(ScopeId, false);

        RaiseDefinitionChanged(null);

        testSubject.AreAvailable.Should().BeTrue();
    }

    [TestMethod]
    public void ConfigScopeChanged_ValueForTheNewScopeWasStoredFirst_KeepsIt()
    {
        SetCurrentScope("new scope");
        testSubject.TryUpdate("new scope", false);

        RaiseDefinitionChanged("new scope");

        testSubject.AreAvailable.Should().BeFalse();
    }

    [TestMethod]
    public void ConfigScopeChanged_SameScope_KeepsTheValue()
    {
        testSubject.TryUpdate(ScopeId, false);

        RaiseDefinitionChanged(ScopeId);

        testSubject.AreAvailable.Should().BeFalse();
    }

    [TestMethod]
    public void ConfigScopeChanged_DefinitionNotChanged_DoesNotReadTheScope()
    {
        activeConfigScopeTracker.ClearReceivedCalls();

        activeConfigScopeTracker.CurrentConfigurationScopeChanged += Raise.EventWith(new ConfigurationScopeChangedEventArgs(false));

        _ = activeConfigScopeTracker.DidNotReceive().Current;
    }

    [TestMethod]
    public void ConfigScopeChanged_ScopeRemovedWhileAvailable_DoesNotRaiseEvent()
    {
        RaiseDefinitionChanged(null);

        availabilityChangedCount.Should().Be(0);
    }

    private void SetCurrentScope(string id) =>
        activeConfigScopeTracker.Current.Returns(id is null ? null : new Core.ConfigurationScope.ConfigurationScope(id));

    private void RaiseDefinitionChanged(string newScopeId)
    {
        SetCurrentScope(newScopeId);
        activeConfigScopeTracker.CurrentConfigurationScopeChanged += Raise.EventWith(new ConfigurationScopeChangedEventArgs(true));
    }
}
