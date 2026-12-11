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
public class EnabledLanguagesSerializerTests
{
    [TestMethod]
    public void Deserialize_Null_ReturnsNull() =>
        EnabledLanguagesSerializer.Deserialize(null).Should().BeNull();

    [TestMethod]
    public void Deserialize_Empty_ReturnsEmptyCollection() =>
        EnabledLanguagesSerializer.Deserialize(string.Empty).Should().BeEmpty();

    [TestMethod]
    public void Deserialize_IgnoresUnknownNames() =>
        EnabledLanguagesSerializer.Deserialize("JAVA, NOT_A_LANGUAGE, JS").Should().BeEquivalentTo([Language.JAVA, Language.JS]);

    [TestMethod]
    public void Deserialize_IgnoresNumericValues() =>
        EnabledLanguagesSerializer.Deserialize("JAVA,0,42,+1,-1").Should().BeEquivalentTo([Language.JAVA]);

    [TestMethod]
    public void Deserialize_AcceptsValidNames() =>
        EnabledLanguagesSerializer.Deserialize("CS,VBNET,SECRETS").Should().BeEquivalentTo([Language.CS, Language.VBNET, Language.SECRETS]);

    [TestMethod]
    public void Deserialize_TrimsSurroundingSpaces() =>
        EnabledLanguagesSerializer.Deserialize(" CS , JS ").Should().BeEquivalentTo([Language.CS, Language.JS]);

    [TestMethod]
    public void Deserialize_IgnoresUnknownNamesNextToValidNames() =>
        EnabledLanguagesSerializer.Deserialize("NOT_A_LANGUAGE,CS").Should().BeEquivalentTo([Language.CS]);

    [TestMethod]
    public void Deserialize_IgnoresAnUndefinedNumber() =>
        EnabledLanguagesSerializer.Deserialize("CS,42").Should().BeEquivalentTo([Language.CS]);

    [TestMethod]
    public void Deserialize_IgnoresANegativeNumber() =>
        EnabledLanguagesSerializer.Deserialize("-1").Should().BeEmpty();

    [TestMethod]
    public void Deserialize_IgnoresTheNumberOfADefinedLanguage()
    {
        var number = ((int)Language.CS).ToString();

        EnabledLanguagesSerializer.Deserialize(number).Should().BeEmpty();
    }

    [TestMethod]
    public void Deserialize_IgnoresSignedNumbersOfDefinedLanguages()
    {
        var number = ((int)Language.CS).ToString();

        EnabledLanguagesSerializer.Deserialize($"+{number},-0,+0").Should().BeEmpty();
    }

    [TestMethod]
    public void Deserialize_IgnoresANameStartingWithADigit() =>
        EnabledLanguagesSerializer.Deserialize("1CS,CS").Should().BeEquivalentTo([Language.CS]);

    [TestMethod]
    public void Deserialize_DoesNotReturnDuplicates() =>
        EnabledLanguagesSerializer.Deserialize("CS,JS,CS").Should().HaveCount(2);

    [TestMethod]
    public void Serialize_OrdersLanguageNames() =>
        EnabledLanguagesSerializer.Serialize([Language.JS, Language.JAVA, Language.JS]).Should().Be("JAVA,JS");
}
