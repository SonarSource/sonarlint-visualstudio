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

using SonarLint.VisualStudio.Integration.SupportedLanguages;
using SonarLint.VisualStudio.SLCore.Service.Plugin.Models;
using SonarLint.VisualStudio.TestInfrastructure;
using Language = SonarLint.VisualStudio.SLCore.Common.Models.Language;

namespace SonarLint.VisualStudio.Integration.UnitTests.SupportedLanguages;

[TestClass]
public class PluginStatusDtoToPluginStatusDisplayConverterTests
{
    private PluginStatusDtoToPluginStatusDisplayConverter testSubject;

    [TestInitialize]
    public void TestInitialize()
    {
        testSubject = new PluginStatusDtoToPluginStatusDisplayConverter();
    }

    [TestMethod]
    public void MefCtor_CheckIsExported()
    {
        MefTestHelpers.CheckTypeCanBeImported<PluginStatusDtoToPluginStatusDisplayConverter, IPluginStatusDtoToPluginStatusDisplayConverter>();
    }

    [TestMethod]
    public void MefCtor_CheckIsSingleton()
    {
        MefTestHelpers.CheckIsSingletonMefComponent<PluginStatusDtoToPluginStatusDisplayConverter>();
    }

    [TestMethod]
    public void Convert_CopiesNameLanguageAndState()
    {
        var dto = new PluginStatusDto(Language.CS, "C#", PluginStateDto.ACTIVE, ArtifactSourceDto.EMBEDDED, "1.0", null, null);

        var display = testSubject.Convert(dto);

        display.PluginName.Should().Be("C#");
        display.Language.Should().Be(Language.CS);
        display.State.Should().Be(PluginStateDto.ACTIVE);
    }

    [TestMethod]
    public void Convert_DoesNotRequireASource()
    {
        var dto = new PluginStatusDto(Language.GO, "Go", PluginStateDto.FAILED, null, null, null, null);

        var display = testSubject.Convert(dto);

        display.PluginName.Should().Be("Go");
        display.State.Should().Be(PluginStateDto.FAILED);
        display.Language.Should().Be(Language.GO);
    }
}
