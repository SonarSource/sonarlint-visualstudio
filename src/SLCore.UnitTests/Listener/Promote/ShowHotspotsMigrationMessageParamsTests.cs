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
using SonarLint.VisualStudio.SLCore.Listener.Promote;

namespace SonarLint.VisualStudio.SLCore.UnitTests.Listener.Promote;

[TestClass]
public class ShowHotspotsMigrationMessageParamsTests
{
    [TestMethod]
    public void Deserialize_AsExpected()
    {
        var expectedObject = new ShowHotspotsMigrationMessageParams("DO_NOT_SHOW_AGAIN_ID", "CONFIG_SCOPE_ID", "Hotspots need migrating", "https://docs.example.com/migration");

        const string serializedParams = """
                                        {
                                          "doNotShowAgainId": "DO_NOT_SHOW_AGAIN_ID",
                                          "configurationScopeId": "CONFIG_SCOPE_ID",
                                          "text": "Hotspots need migrating",
                                          "docsUrl": "https://docs.example.com/migration"
                                        }
                                        """;

        var deserializedObject = JsonConvert.DeserializeObject<ShowHotspotsMigrationMessageParams>(serializedParams);

        deserializedObject.Should().BeEquivalentTo(expectedObject, options => options.ComparingByMembers<ShowHotspotsMigrationMessageParams>());
    }
}
