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

using Newtonsoft.Json;
using SonarLint.VisualStudio.SLCore.Common.Models;
using SonarLint.VisualStudio.SLCore.Service.Plugin;

namespace SonarLint.VisualStudio.SLCore.UnitTests.Service.Plugin;

[TestClass]
public class RetryDownloadParamsTests
{
    [TestMethod]
    public void Serialized_WithConfigurationScopeId_AsExpected()
    {
        var param = new RetryDownloadParams(configurationScopeId: "my-scope", language: Language.CPP);

        var actual = JsonConvert.SerializeObject(param);

        actual.Should().Be("""{"configurationScopeId":"my-scope","language":"CPP"}""");
    }

    [TestMethod]
    public void Serialized_WithNullConfigurationScopeId_AsExpected()
    {
        var param = new RetryDownloadParams(configurationScopeId: null, language: Language.CS);

        var actual = JsonConvert.SerializeObject(param);

        actual.Should().Be("""{"configurationScopeId":null,"language":"CS"}""");
    }
}
