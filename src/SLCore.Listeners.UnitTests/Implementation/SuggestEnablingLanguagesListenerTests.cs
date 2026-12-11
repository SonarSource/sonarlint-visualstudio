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
using SonarLint.VisualStudio.SLCore.Common.Models;
using SonarLint.VisualStudio.SLCore.Core;
using SonarLint.VisualStudio.SLCore.Listener.Languages;

namespace SonarLint.VisualStudio.SLCore.Listeners.UnitTests.Implementation;

[TestClass]
public class SuggestEnablingLanguagesListenerTests
{
    private ISuggestEnablingLanguagesNotification suggestEnablingLanguagesNotification;
    private SuggestEnablingLanguagesListener testSubject;

    [TestInitialize]
    public void TestInitialize()
    {
        suggestEnablingLanguagesNotification = Substitute.For<ISuggestEnablingLanguagesNotification>();
        testSubject = new SuggestEnablingLanguagesListener(suggestEnablingLanguagesNotification);
    }

    [TestMethod]
    public void MefCtor_CheckExports() =>
        MefTestHelpers.CheckTypeCanBeImported<SuggestEnablingLanguagesListener, ISLCoreListener>(
            MefTestHelpers.CreateExport<ISuggestEnablingLanguagesNotification>());

    [TestMethod]
    public void MefCtor_CheckIsSingleton() => MefTestHelpers.CheckIsSingletonMefComponent<SuggestEnablingLanguagesListener>();

    [TestMethod]
    public void SuggestEnablingLanguages_ForwardsParameters()
    {
        var parameters = new SuggestEnablingLanguagesParams("CONFIGURATION_SCOPE_ID", [Language.JAVA, Language.JS], LanguageEnablementTrigger.PROJECT_FILES);

        testSubject.SuggestEnablingLanguages(parameters);

        suggestEnablingLanguagesNotification.Received(1).Suggest(
            "CONFIGURATION_SCOPE_ID",
            Arg.Is<IReadOnlyCollection<Language>>(languages => languages.SequenceEqual(parameters.languages)));
    }
}
