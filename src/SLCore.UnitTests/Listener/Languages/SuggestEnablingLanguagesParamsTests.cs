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
using SonarLint.VisualStudio.SLCore.Listener.Languages;

namespace SonarLint.VisualStudio.SLCore.UnitTests.Listener.Languages;

[TestClass]
public class SuggestEnablingLanguagesParamsTests
{
    [TestMethod]
    public void Deserialize_AsExpected()
    {
        const string serializedParams = """
                                        {
                                          "configurationScopeId": "CONFIG_SCOPE_ID",
                                          "languages": [
                                            "JAVA",
                                            "JS"
                                          ],
                                          "trigger": "FILE_OPENED"
                                        }
                                        """;

        var deserializedObject = JsonConvert.DeserializeObject<SuggestEnablingLanguagesParams>(serializedParams);

        deserializedObject.configurationScopeId.Should().Be("CONFIG_SCOPE_ID");
        deserializedObject.languages.Should().BeEquivalentTo([Language.JAVA, Language.JS]);
        deserializedObject.trigger.Should().Be(LanguageEnablementTrigger.FILE_OPENED);
    }
}
