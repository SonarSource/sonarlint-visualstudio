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

using System.IO;
using System.IO.Abstractions;
using SonarLint.VisualStudio.Core;
using SonarLint.VisualStudio.Integration.Vsix.Helpers;
using SonarLint.VisualStudio.Integration.Vsix.Resources;
using SonarLint.VisualStudio.Integration.Vsix.SLCore;
using SonarLint.VisualStudio.SLCore.Configuration;

namespace SonarLint.VisualStudio.Integration.Vsix.UnitTests.SLCore;

[TestClass]
public class SLCoreEmbeddedPluginJarProviderTests
{
    private IDirectory directory;
    private IFileSystem fileSystem;
    private ILanguageProvider languageProvider;
    private ILogger logger;
    private SLCoreEmbeddedPluginProvider testSubject;
    private IVsixRootLocator vsixRootLocator;

    [TestInitialize]
    public void TestInitialize()
    {
        vsixRootLocator = Substitute.For<IVsixRootLocator>();
        fileSystem = Substitute.For<IFileSystem>();
        logger = Substitute.For<ILogger>();
        directory = Substitute.For<IDirectory>();
        MockLanguageProvider();
        testSubject = new SLCoreEmbeddedPluginProvider(vsixRootLocator, fileSystem, logger, languageProvider);

        MockVsixLocator();
        MockFileSystem();
    }

    [TestMethod]
    public void MefCtor_CheckIsExported() =>
        MefTestHelpers.CheckTypeCanBeImported<SLCoreEmbeddedPluginProvider, ISLCoreEmbeddedPluginProvider>(
            MefTestHelpers.CreateExport<IVsixRootLocator>(),
            MefTestHelpers.CreateExport<ILogger>(),
            MefTestHelpers.CreateExport<ILanguageProvider>(languageProvider));

    [TestMethod]
    public void MefCtor_CheckIsSingleton() => MefTestHelpers.CheckIsSingletonMefComponent<SLCoreEmbeddedPluginProvider>();

    [TestMethod]
    public void ListJarFiles_DirectoryNotExists_ReturnsEmpty()
    {
        MockFileSystem(false);

        var result = testSubject.ListJarFiles();

        result.Should().BeEmpty();
    }

    [TestMethod]
    public void ListJarFiles_DirectoryExists_NoFiles_ReturnsEmpty()
    {
        MockFileSystem(true);

        var result = testSubject.ListJarFiles();

        result.Should().BeEmpty();
    }

    [TestMethod]
    public void ListJarFiles_FilesExist_ReturnsFiles()
    {
        MockFileSystem(true, "File1", "File2", "File3", "File4");

        var result = testSubject.ListJarFiles();

        result.Should().HaveCount(4);
        result.Should().HaveElementAt(0, "File1");
        result.Should().HaveElementAt(1, "File2");
        result.Should().HaveElementAt(2, "File3");
        result.Should().HaveElementAt(3, "File4");
    }

    [TestMethod]
    public void ListConnectedModeEmbeddedPluginPathsByKey_RoslynJarExists_ContainsOnlyTheRoslynPlugin()
    {
        MockFileSystem(true,
            BuildJarFullPath("sonarqube-ide-visualstudio-roslyn-plugin-1.2.0.364.jar"),
            BuildJarFullPath("sonar-csharp-enterprise-plugin-10.38.0.16364.jar"),
            BuildJarFullPath("sonar-vbnet-enterprise-plugin-10.38.0.16364.jar"));

        var result = testSubject.ListConnectedModeEmbeddedPluginPathsByKey();

        result.Should().HaveCount(1);
        VerifyContainsPlugin(result, "sqvsroslyn", "sonarqube-ide-visualstudio-roslyn-plugin-1.2.0.364.jar");
    }

    [TestMethod]
    public void ListConnectedModeEmbeddedPluginPathsByKey_MultipleRoslynJarsExist_ReturnsTheFirstOneAndLogs()
    {
        const string version1 = "sonarqube-ide-visualstudio-roslyn-plugin-1.2.0.364.jar";
        const string version2 = "sonarqube-ide-visualstudio-roslyn-plugin-1.3.0.400.jar";
        MockFileSystem(true, BuildJarFullPath(version1), BuildJarFullPath(version2));

        var result = testSubject.ListConnectedModeEmbeddedPluginPathsByKey();

        VerifyContainsPlugin(result, "sqvsroslyn", version1);
        logger.Received(1).LogVerbose(Strings.ConnectedModeEmbeddedPluginJarLocator_MultipleJars, "sqvsroslyn");
    }

    [TestMethod]
    [DataRow("sonar-text-plugin-2.15.0.3845.jar")]
    [DataRow("sonar-javascript-plugin-10.14.0.26080.jar")]
    [DataRow("sonar-html-plugin-3.18.0.5605.jar")]
    [DataRow("sonar-cfamily-plugin-6.58.0.74356.jar")]
    [DataRow("sonar-csharp-enterprise-plugin-10.38.0.16364.jar")]
    [DataRow("sonarqube-ide-visualstudio-roslyn-plugin-enterprise-1.2.0.364.jar")]
    public void ListConnectedModeEmbeddedPluginPathsByKey_OnlyOtherJarsExist_ReturnsEmptyDictionaryAndLogs(string otherJar)
    {
        MockFileSystem(true, BuildJarFullPath(otherJar));

        var result = testSubject.ListConnectedModeEmbeddedPluginPathsByKey();

        result.Should().BeEmpty();
        logger.Received(1).LogVerbose(Strings.ConnectedModeEmbeddedPluginJarLocator_JarsNotFound);
    }

    [TestMethod]
    public void ListConnectedModeEmbeddedPluginPathsByKey_NoJars_ReturnsEmptyDictionaryAndLogs()
    {
        MockFileSystem(true);

        var result = testSubject.ListConnectedModeEmbeddedPluginPathsByKey();

        result.Should().BeEmpty();
        logger.Received(1).LogVerbose(Strings.ConnectedModeEmbeddedPluginJarLocator_JarsNotFound);
    }

    [TestMethod]
    public void StandalonePlugins_ReturnsStandalonePluginsIncludingRoslyn()
    {
        _ = languageProvider.Received(1).LanguagesInStandaloneMode;
        _ = languageProvider.DidNotReceive().RoslynLanguages;

        var expectedPlugins = languageProvider.LanguagesInStandaloneMode.Select(x => x.PluginInfo).ToHashSet();
        testSubject.StandalonePlugins.Should().BeEquivalentTo(expectedPlugins);
    }

    [TestMethod]
    public void ListDisabledPluginKeysForAnalysis_ReturnsCsharpAndVbNetPluginKeys()
    {
        List<string> expectedPluginKeys = ["csharpenterprise", "csharp", "vbnetenterprise", "vbnet"];

        var result = testSubject.ListDisabledPluginKeysForAnalysis();

        result.Should().BeEquivalentTo(expectedPluginKeys);
    }

    private void MockFileSystem(bool directoryExists, params string[] files)
    {
        directory.Exists(default).ReturnsForAnyArgs(false);
        directory.Exists("C:\\VsixRoot\\DownloadedJars").Returns(directoryExists);

        if (directoryExists)
        {
            directory.GetFiles("C:\\VsixRoot\\DownloadedJars", "*.jar").Returns(files);
        }
    }

    private void MockFileSystem() => fileSystem.Directory.Returns(directory);

    private void MockVsixLocator() => vsixRootLocator.GetVsixRoot().Returns("C:\\VsixRoot");

    private static string BuildJarFullPath(string jarFileName) => Path.Combine("C:\\VsixRoot", jarFileName);

    private static void VerifyContainsPlugin(Dictionary<string, string> result, string pluginKey, string pluginFileName)
    {
        result.Keys.Should().Contain(pluginKey);
        result[pluginKey].Should().Contain(pluginFileName);
    }

    private void MockLanguageProvider()
    {
        languageProvider = Substitute.For<ILanguageProvider>();
        // doesn't have to be the complete list for testing purposes
        languageProvider.LanguagesInStandaloneMode.Returns([
            Language.CSharp, Language.VBNET, Language.C, Language.Js, Language.Css, Language.Html, Language.Secrets
        ]);
        languageProvider.RoslynLanguages.Returns([Language.CSharp, Language.VBNET,]);
    }
}
