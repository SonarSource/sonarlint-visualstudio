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

using SonarLint.VisualStudio.Core.Analysis;
using SonarLint.VisualStudio.Core.Helpers;
using SonarLint.VisualStudio.RoslynAnalyzerServer.Http;

namespace SonarLint.VisualStudio.RoslynAnalyzerServer.UnitTests.Http;

[TestClass]
public class HttpServerConfigurationProviderInferredPropertiesTest
{
    private const string PortKey = "sonar.sqvsRoslynPlugin.internal.serverPort";
    private const string TokenKey = "sonar.sqvsRoslynPlugin.internal.serverToken";

    private HttpServerConfigurationProvider testSubject = null!;

    [TestInitialize]
    public void TestInitialize() => testSubject = new HttpServerConfigurationProvider();

    [TestMethod]
    public void GetInferredAnalysisProperties_ReturnsPortAndTokenOfCurrentConfiguration()
    {
        var result = testSubject.GetInferredAnalysisProperties();

        result.Should().HaveCount(2);
        result.Should().ContainKey(PortKey);
        result.Should().ContainKey(TokenKey);
        result[PortKey].Should().Be(testSubject.CurrentConfiguration.Port.ToString());
        result[TokenKey].Should().Be(testSubject.CurrentConfiguration.Token.ToUnsecureString());
    }

    [TestMethod]
    public void GetInferredAnalysisProperties_MatchesMappingOfCurrentConfiguration()
    {
        var result = testSubject.GetInferredAnalysisProperties();

        result.Should().BeEquivalentTo(testSubject.CurrentConfiguration.MapToInferredProperties());
    }

    [TestMethod]
    public void GetInferredAnalysisProperties_AfterSetNewConfiguration_ReflectsNewConfiguration()
    {
        var newConfiguration = testSubject.SetNewConfiguration();

        var result = testSubject.GetInferredAnalysisProperties();

        result[PortKey].Should().Be(newConfiguration.Port.ToString());
        result[TokenKey].Should().Be(newConfiguration.Token.ToUnsecureString());
    }

    [TestMethod]
    public void GetInferredAnalysisProperties_ThroughInterface_ReturnsSameProperties()
    {
        IInferredAnalysisPropertiesProvider provider = testSubject;

        var result = provider.GetInferredAnalysisProperties();

        result.Should().BeEquivalentTo(testSubject.CurrentConfiguration.MapToInferredProperties());
    }
}
