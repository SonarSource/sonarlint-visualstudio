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

using SonarLint.VisualStudio.SLCore.Common.Models;
using SonarLint.VisualStudio.SLCore.Configuration;

namespace SonarLint.VisualStudio.SLCore.UnitTests.Configuration;

[TestClass]
public class EnabledLanguagesDefaultsTests
{
    [TestMethod]
    public void Languages_AreCSharpVbNetAndSecrets() =>
        EnabledLanguagesDefaults.Languages.Should().BeEquivalentTo([Language.CS, Language.VBNET, Language.SECRETS]);

    [TestMethod]
    public void StoredOrDefault_NothingStored_ReturnsTheDefaultLanguages() =>
        EnabledLanguagesDefaults.StoredOrDefault(null, [Language.JS, Language.SECRETS, Language.CS, Language.VBNET, Language.CSS])
            .Should().BeEquivalentTo([Language.CS, Language.VBNET, Language.SECRETS]);

    [TestMethod]
    public void StoredOrDefault_NothingStored_KeepsOnlyDefaultsInTheStandaloneCatalog() =>
        EnabledLanguagesDefaults.StoredOrDefault(null, [Language.JS, Language.CS]).Should().BeEquivalentTo([Language.CS]);

    [TestMethod]
    public void StoredOrDefault_NothingStoredAndNoDefaultInTheCatalog_ReturnsEmpty() =>
        EnabledLanguagesDefaults.StoredOrDefault(null, [Language.JS]).Should().BeEmpty();

    [TestMethod]
    public void StoredOrDefault_StoredSelection_ReturnsIt() =>
        EnabledLanguagesDefaults.StoredOrDefault("JAVA,JS", [Language.CS]).Should().BeEquivalentTo([Language.JAVA, Language.JS]);

    [TestMethod]
    public void StoredOrDefault_EmptySelection_ReturnsEmpty() =>
        EnabledLanguagesDefaults.StoredOrDefault(string.Empty, [Language.CS, Language.VBNET, Language.SECRETS]).Should().BeEmpty();
}
