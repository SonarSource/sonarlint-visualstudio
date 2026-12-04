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

using System.Runtime.InteropServices;
using Microsoft.VisualStudio.Settings;
using NSubstitute.ExceptionExtensions;
using SonarLint.VisualStudio.Integration.Vsix.Settings;

namespace SonarLint.VisualStudio.Integration.UnitTests.Settings;

[TestClass]
public class SonarLintSettingsTests
{
    private IWritableSettingsStoreFactory factory;
    private SonarLintSettings testSubject;
    private WritableSettingsStore store;

    [TestInitialize]
    public void TestInitialize()
    {
        factory = Substitute.For<IWritableSettingsStoreFactory>();
        store = Substitute.For<WritableSettingsStore>();
        MockStoreFactory(store);
        testSubject = new SonarLintSettings(factory);
    }

    [TestMethod]
    public void MefCtor_CheckIsExported() =>
        MefTestHelpers.CheckTypeCanBeImported<SonarLintSettings, ISonarLintSettings>(
            MefTestHelpers.CreateExport<IWritableSettingsStoreFactory>());

    [TestMethod]
    public void MefCtor_CheckIsSingleton() => MefTestHelpers.CheckIsSingletonMefComponent<SonarLintSettings>();

    [TestMethod]
    public void Ctor_DoesNotCallAnyServices() =>
        // The MEF constructor should be free-threaded, which it will be if
        // it doesn't make any external calls.
        factory.ReceivedCalls().Should().BeEmpty();

    [TestMethod]
    public void LazyInitialization_FactoryIsOnlyCalledOnce()
    {
        factory.ReceivedCalls().Should().BeEmpty(); // Sanity check
        store.ClearReceivedCalls();

        // 1. Make any call to the test subject
        _ = testSubject.GetValueOrDefault("any", "any");

        factory.ReceivedCalls().Should().HaveCount(1);
        store.ReceivedCalls().Should().HaveCount(1);

        // 2. Call the settings again
        _ = testSubject.GetValueOrDefault("any", true);
        testSubject.SetValue("any", "any");

        factory.ReceivedCalls().Should().HaveCount(1);
        store.ReceivedCalls().Should().HaveCount(3);
    }

    [TestMethod]
    public void JreLocation_DefaultValue_ShouldBeEmpty()
    {
        testSubject.JreLocation.Should().BeEmpty();
        store.Received().GetString(SonarLintSettings.SettingsRoot, nameof(testSubject.JreLocation), string.Empty);
    }

    #region Boolean method tests

    [TestMethod]
    [DataRow(true, false)]
    [DataRow(false, true)]
    [DataRow(true, true)]
    [DataRow(false, false)]
    public void GetValueOrDefault_Bool(bool valueToReturn, bool defaultValueSuppliedByCaller)
    {
        store.GetBoolean(SonarLintSettings.SettingsRoot, "aProp", defaultValueSuppliedByCaller).Returns(valueToReturn);

        var actual = testSubject.GetValueOrDefault("aProp", defaultValueSuppliedByCaller);
        actual.Should().Be(valueToReturn);
    }

    [TestMethod]
    public void GetValueOrDefault_StoreThrows_ReturnsDefault_Bool()
    {
        var suppliedDefault = true;
        store.GetBoolean(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<Boolean>())
            .Throws(new ArgumentException("thrown in a test"));

        var actual = testSubject.GetValueOrDefault("key1", suppliedDefault);
        actual.Should().Be(suppliedDefault);
    }

    [TestMethod]
    public void GetValueOrDefault_NoStore_Bool()
    {
        var expected = true;
        MockStoreFactory(storeToReturn: null);

        var actual = testSubject.GetValueOrDefault("key1", expected);
        actual.Should().Be(expected);
    }

    [TestMethod]
    [DataRow("a key", true)]
    [DataRow("another key", false)]
    public void SetValue_Bool(string propertyName, bool valueToSet)
    {
        testSubject.SetValue(propertyName, valueToSet);

        CheckPropertySet(propertyName, (bool)valueToSet);
    }

    [TestMethod]
    public void SetValue_NoStore_Bool()
    {
        MockStoreFactory(storeToReturn: null);

        // Act + Assert (no store -> no exception)
        Action act = () => testSubject.SetValue("key1", false);

        act.Should().NotThrow();
    }

    #endregion

    #region String method tests

    [TestMethod]
    [DataRow("val1", "unused default")]
    [DataRow("xxx", "xxx")]
    public void GetValueOrDefault_String(string valueToReturn, string defaultValueSuppliedByCaller)
    {
        store.GetString(SonarLintSettings.SettingsRoot, "aProp", defaultValueSuppliedByCaller).Returns(valueToReturn);

        var actual = testSubject.GetValueOrDefault("aProp", defaultValueSuppliedByCaller);
        actual.Should().Be(valueToReturn);
    }

    [TestMethod]
    public void GetValueOrDefault_StoreThrows_ReturnsDefault_String()
    {
        var suppliedDefault = "the default";
        store.GetString(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>())
            .Throws(new ArgumentException("thrown in a test"));

        var actual = testSubject.GetValueOrDefault("key1", suppliedDefault);
        actual.Should().Be(suppliedDefault);
    }

    [TestMethod]
    public void GetValueOrDefault_NoStore_String()
    {
        var expected = "the value";
        MockStoreFactory(storeToReturn: null);

        var actual = testSubject.GetValueOrDefault("key1", expected);
        actual.Should().Be(expected);
    }

    [TestMethod]
    [DataRow("a key", "a value")]
    [DataRow("another key", "another value")]
    public void SetValue_String(string propertyName, string valueToSet)
    {
        testSubject.SetValue(propertyName, valueToSet);

        CheckPropertySet(propertyName, valueToSet);
    }

    [TestMethod]
    public void SetValue_NoStore_String()
    {
        MockStoreFactory(storeToReturn: null);

        // Act + Assert (no store -> no exception)
        Action act = () => testSubject.SetValue("key1", "a value");

        act.Should().NotThrow();
    }

    [TestMethod]
    public void SetValue_Null_SetsEmptyString()
    {
        testSubject.SetValue("key1", null);

        store.Received(1).SetString(SonarLintSettings.SettingsRoot, "key1", string.Empty);
    }

    #endregion

    #region Int method tests

    [TestMethod]
    [DataRow(111, 222)]
    [DataRow(333, 222)]
    public void GetValueOrDefault_Int(int valueToReturn, int defaultValueSuppliedByCaller)
    {
        store.GetInt32(SonarLintSettings.SettingsRoot, "aProp", defaultValueSuppliedByCaller).Returns(valueToReturn);

        var actual = testSubject.GetValueOrDefault("aProp", defaultValueSuppliedByCaller);
        actual.Should().Be(valueToReturn);
    }

    [TestMethod]
    public void GetValueOrDefault_StoreThrows_ReturnsDefault_Int()
    {
        var suppliedDefault = -123;

        store.GetInt32(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<int>())
            .Throws(new ArgumentException("thrown in a test"));

        var actual = testSubject.GetValueOrDefault("key1", suppliedDefault);
        actual.Should().Be(suppliedDefault);
    }

    [TestMethod]
    public void GetValueOrDefault_NoStore_Int()
    {
        var expected = 888;
        MockStoreFactory(storeToReturn: null);

        var actual = testSubject.GetValueOrDefault("key1", expected);
        actual.Should().Be(expected);
    }

    [TestMethod]
    [DataRow("a key", 123)]
    [DataRow("another key", 456)]
    public void SetValue_Int(string propertyName, int valueToSet)
    {
        testSubject.SetValue(propertyName, valueToSet);

        CheckPropertySet(propertyName, valueToSet);
    }

    [TestMethod]
    public void SetValue_NoStore_Int()
    {
        MockStoreFactory(storeToReturn: null);

        // Act + Assert (no store -> no exception)
        Action act = () => testSubject.SetValue("key1", 123);

        act.Should().NotThrow();
    }

    #endregion

    [TestMethod]
    public void IsActivateMoreEnabled_WhenDisposed_ReturnsDefault()
    {
        testSubject.IsActivateMoreEnabled = true;
        var activateMoreEnabled = testSubject.IsActivateMoreEnabled;

        activateMoreEnabled.Should().BeFalse();
    }

    [TestMethod]
    public void DaemonLogLevel_WhenDisposed_ReturnsDefault()
    {
        MockComDetachedTestSubject();

        testSubject.DaemonLogLevel = DaemonLogLevel.Verbose;
        var daemonLogLevel = testSubject.DaemonLogLevel;

        daemonLogLevel.Should().Be(DaemonLogLevel.Minimal);
    }

    [TestMethod]
    public void JreLocation_WhenDisposed_ReturnsDefault()
    {
        MockComDetachedTestSubject();
        testSubject.JreLocation = "/path/to/jre";
        var jreLocation = testSubject.JreLocation;

        jreLocation.Should().BeEmpty();
    }

    [TestMethod]
    public void IsFocusOnNewCodeEnabled_DefaultValue_ShouldBeFalse()
    {
        MockComDetachedTestSubject();
        testSubject.IsFocusOnNewCodeEnabled.Should().BeFalse();
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void IsFocusOnNewCodeEnabled_Should(bool value)
    {
        store.GetBoolean(SonarLintSettings.SettingsRoot, nameof(testSubject.IsFocusOnNewCodeEnabled), false).Returns(value);

        testSubject.IsFocusOnNewCodeEnabled.Should().Be(value);

        store.Received().GetBoolean(SonarLintSettings.SettingsRoot, nameof(testSubject.IsFocusOnNewCodeEnabled), false);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void IsFocusOnNewCodeEnabled_SetValue_SetsCorrectly(bool value)
    {
        testSubject.IsFocusOnNewCodeEnabled = value;

        store.Received().SetBoolean(SonarLintSettings.SettingsRoot, nameof(testSubject.IsFocusOnNewCodeEnabled), value);
    }

    [TestMethod]
    public void IsFocusOnNewCodeEnabled_WhenDisposed_ReturnsDefault()
    {
        MockComDetachedTestSubject();
        var value = testSubject.IsFocusOnNewCodeEnabled;
        value.Should().BeFalse();
    }

    [TestMethod]
    public void IsShowBuildErrorNotificationEnabled_DefaultValue_ShouldBeTrue()
    {
        MockComDetachedTestSubject();
        testSubject.IsShowBuildErrorNotificationEnabled.Should().BeTrue();
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void IsShowBuildErrorNotificationEnabled_Should(bool value)
    {
        store.GetBoolean(SonarLintSettings.SettingsRoot, nameof(testSubject.IsShowBuildErrorNotificationEnabled), true).Returns(value);

        testSubject.IsShowBuildErrorNotificationEnabled.Should().Be(value);

        store.Received().GetBoolean(SonarLintSettings.SettingsRoot, nameof(testSubject.IsShowBuildErrorNotificationEnabled), true);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void IsShowBuildErrorNotificationEnabled_SetValue_SetsCorrectly(bool value)
    {
        testSubject.IsShowBuildErrorNotificationEnabled = value;

        store.Received().SetBoolean(SonarLintSettings.SettingsRoot, nameof(testSubject.IsShowBuildErrorNotificationEnabled), value);
    }

    [TestMethod]
    public void IsShowBuildErrorNotificationEnabled_WhenDisposed_ReturnsDefault()
    {
        MockComDetachedTestSubject();
        var value = testSubject.IsShowBuildErrorNotificationEnabled;
        value.Should().BeTrue();
    }

    [TestMethod]
    public void CredentialStoreType_DefaultValue_ShouldBeDefault()
    {
        testSubject.CredentialStoreType.Should().Be(CredentialStoreType.Default);
        store.Received().GetInt32(SonarLintSettings.SettingsRoot, nameof(testSubject.CredentialStoreType), (int)CredentialStoreType.Default);
    }

    [TestMethod]
    [DataRow(CredentialStoreType.Default)]
    [DataRow(CredentialStoreType.DPAPI)]
    public void CredentialStoreType_Should(CredentialStoreType value)
    {
        store.GetInt32(SonarLintSettings.SettingsRoot, nameof(testSubject.CredentialStoreType), (int)CredentialStoreType.Default).Returns((int)value);

        testSubject.CredentialStoreType.Should().Be(value);

        store.Received().GetInt32(SonarLintSettings.SettingsRoot, nameof(testSubject.CredentialStoreType), (int)CredentialStoreType.Default);
    }

    [TestMethod]
    [DataRow(CredentialStoreType.Default)]
    [DataRow(CredentialStoreType.DPAPI)]
    public void CredentialStoreType_SetValue_SetsCorrectly(CredentialStoreType value)
    {
        testSubject.CredentialStoreType = value;

        store.Received().SetInt32(SonarLintSettings.SettingsRoot, nameof(testSubject.CredentialStoreType), (int)value);
    }

    [TestMethod]
    public void CredentialStoreType_WhenDisposed_ReturnsDefault()
    {
        MockComDetachedTestSubject();
        testSubject.CredentialStoreType = CredentialStoreType.DPAPI;
        var value = testSubject.CredentialStoreType;
        value.Should().Be(CredentialStoreType.Default);
    }

    [TestMethod]
    public void PragmaRuleSeverity_DefaultValue_ShouldBeWarn()
    {
        store.GetInt32(SonarLintSettings.SettingsRoot, nameof(testSubject.PragmaRuleSeverity), (int)PragmaRuleSeverity.Warn).Returns((int)PragmaRuleSeverity.Warn);

        testSubject.PragmaRuleSeverity.Should().Be(PragmaRuleSeverity.Warn);
        store.Received().GetInt32(SonarLintSettings.SettingsRoot, nameof(testSubject.PragmaRuleSeverity), (int)PragmaRuleSeverity.Warn);
    }

    [TestMethod]
    [DataRow(PragmaRuleSeverity.None)]
    [DataRow(PragmaRuleSeverity.Info)]
    [DataRow(PragmaRuleSeverity.Warn)]
    public void PragmaRuleSeverity_Should(PragmaRuleSeverity value)
    {
        store.GetInt32(SonarLintSettings.SettingsRoot, nameof(testSubject.PragmaRuleSeverity), (int)PragmaRuleSeverity.Warn).Returns((int)value);

        testSubject.PragmaRuleSeverity.Should().Be(value);

        store.Received().GetInt32(SonarLintSettings.SettingsRoot, nameof(testSubject.PragmaRuleSeverity), (int)PragmaRuleSeverity.Warn);
    }

    [TestMethod]
    [DataRow(PragmaRuleSeverity.None)]
    [DataRow(PragmaRuleSeverity.Info)]
    [DataRow(PragmaRuleSeverity.Warn)]
    public void PragmaRuleSeverity_SetValue_SetsCorrectly(PragmaRuleSeverity value)
    {
        testSubject.PragmaRuleSeverity = value;

        store.Received().SetInt32(SonarLintSettings.SettingsRoot, nameof(testSubject.PragmaRuleSeverity), (int)value);
    }

    [TestMethod]
    public void PragmaRuleSeverity_WhenDisposed_ReturnsDefault()
    {
        MockComDetachedTestSubject();
        testSubject.PragmaRuleSeverity = PragmaRuleSeverity.Info;
        var value = testSubject.PragmaRuleSeverity;
        value.Should().Be(PragmaRuleSeverity.Warn);
    }

    [TestMethod]
    public void UseAbsoluteFilePaths_DefaultValue_ShouldBeFalse()
    {
        MockComDetachedTestSubject();
        testSubject.UseAbsoluteFilePaths.Should().BeFalse();
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void UseAbsoluteFilePaths_Should(bool value)
    {
        store.GetBoolean(SonarLintSettings.SettingsRoot, nameof(testSubject.UseAbsoluteFilePaths), false).Returns(value);

        testSubject.UseAbsoluteFilePaths.Should().Be(value);

        store.Received().GetBoolean(SonarLintSettings.SettingsRoot, nameof(testSubject.UseAbsoluteFilePaths), false);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void UseAbsoluteFilePaths_SetValue_SetsCorrectly(bool value)
    {
        testSubject.UseAbsoluteFilePaths = value;

        store.Received().SetBoolean(SonarLintSettings.SettingsRoot, nameof(testSubject.UseAbsoluteFilePaths), value);
    }

    [TestMethod]
    public void UseAbsoluteFilePaths_WhenDisposed_ReturnsDefault()
    {
        MockComDetachedTestSubject();
        var value = testSubject.UseAbsoluteFilePaths;
        value.Should().BeFalse();
    }

    [TestMethod]
    public void EnabledLanguages_WhenUnset_ReturnsNull()
    {
        store.PropertyExists(SonarLintSettings.SettingsRoot, nameof(testSubject.EnabledLanguages)).Returns(false);

        testSubject.EnabledLanguages.Should().BeNull();
    }

    [TestMethod]
    public void EnabledLanguages_WhenEmpty_ReturnsEmptyString()
    {
        store.PropertyExists(SonarLintSettings.SettingsRoot, nameof(testSubject.EnabledLanguages)).Returns(true);
        store.GetString(SonarLintSettings.SettingsRoot, nameof(testSubject.EnabledLanguages)).Returns(string.Empty);

        testSubject.EnabledLanguages.Should().BeEmpty();
    }

    [TestMethod]
    public void EnabledLanguages_Set_PersistsLanguageNames()
    {
        testSubject.EnabledLanguages = "JAVA,JS";

        store.Received(1).SetString(SonarLintSettings.SettingsRoot, nameof(testSubject.EnabledLanguages), "JAVA,JS");
    }

    [TestMethod]
    public void EnabledLanguages_SetNull_DeletesStoredProperty()
    {
        store.PropertyExists(SonarLintSettings.SettingsRoot, nameof(testSubject.EnabledLanguages)).Returns(true);

        testSubject.EnabledLanguages = null;

        store.Received(1).DeleteProperty(SonarLintSettings.SettingsRoot, nameof(testSubject.EnabledLanguages));
    }

    [TestMethod]
    public void DismissedLanguageSuggestions_DefaultValue_ShouldBeEmpty()
    {
        testSubject.DismissedLanguageSuggestions.Should().BeEmpty();
        store.Received().GetString(SonarLintSettings.SettingsRoot, nameof(testSubject.DismissedLanguageSuggestions), string.Empty);
    }

    private void MockComDetachedTestSubject()
    {
        var comException = new InvalidComObjectException("COM object that has been separated from its underlying RCW cannot be used.");
        store.When(x => x.GetBoolean(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<bool>()))
            .Do(x => throw comException);
        store.When(x => x.SetBoolean(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<bool>()))
            .Do(x => throw comException);
        store.When(x => x.GetString(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>()))
            .Do(x => throw comException);
        store.When(x => x.SetString(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>()))
            .Do(x => throw comException);
        store.When(x => x.GetInt32(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<int>()))
            .Do(x => throw comException);
        store.When(x => x.SetInt32(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<int>()))
            .Do(x => throw comException);
        testSubject.Dispose();
    }

    private void MockStoreFactory(
        WritableSettingsStore storeToReturn = null) =>
        factory.Create(Arg.Any<string>()).Returns(storeToReturn);

    private void CheckPropertySet(string propertyKey, bool value) => store.Received(1).SetBoolean(SonarLintSettings.SettingsRoot, propertyKey, value);

    private void CheckPropertySet(string propertyKey, int value) => store.Received(1).SetInt32(SonarLintSettings.SettingsRoot, propertyKey, value);

    private void CheckPropertySet(string propertyKey, string value) => store.Received(1).SetString(SonarLintSettings.SettingsRoot, propertyKey, value);
}
