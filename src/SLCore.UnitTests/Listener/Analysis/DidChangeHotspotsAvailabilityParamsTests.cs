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
using SonarLint.VisualStudio.SLCore.Listener.Analysis;

namespace SonarLint.VisualStudio.SLCore.UnitTests.Listener.Analysis;

[TestClass]
public class DidChangeHotspotsAvailabilityParamsTests
{
    [TestMethod]
    public void Deserialize_AsExpected()
    {
        var expected = new DidChangeHotspotsAvailabilityParams("CONFIG_SCOPE_ID", true);
        const string serialized = """
                                  {
                                    "configurationScopeId": "CONFIG_SCOPE_ID",
                                    "available": true
                                  }
                                  """;

        var actual = JsonConvert.DeserializeObject<DidChangeHotspotsAvailabilityParams>(serialized);

        actual.Should().BeEquivalentTo(expected, options => options.ComparingByMembers<DidChangeHotspotsAvailabilityParams>());
    }
}
