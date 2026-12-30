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

using SonarLint.VisualStudio.Core;

namespace SonarLint.VisualStudio.Infrastructure.VS.UnitTests;

[TestClass]
public class VsBrowserServiceTests
{
    private const string Url = "some url";
    private ILogger logger;
    private Action<string> openBrowser;
    private VsBrowserService testSubject;

    [TestInitialize]
    public void TestInitialize()
    {
        logger = Substitute.For<ILogger>();
        logger.ForContext(Arg.Any<string[]>()).Returns(logger);
        openBrowser = Substitute.For<Action<string>>();
        testSubject = new VsBrowserService(logger, openBrowser);
    }

    [TestMethod]
    public void MefCtor_CheckIsExported() =>
        MefTestHelpers.CheckTypeCanBeImported<VsBrowserService, IBrowserService>(MefTestHelpers.CreateExport<ILogger>());

    [TestMethod]
    public void MefCtor_CheckIsSingleton() => MefTestHelpers.CheckIsSingletonMefComponent<VsBrowserService>();

    [TestMethod]
    public void Ctor_SetsLoggerContext() => logger.Received(1).ForContext("VsBrowserService");

    [TestMethod]
    public void Navigate_OpensBrowserWithUrl()
    {
        testSubject.Navigate(Url);

        openBrowser.Received(1).Invoke(Url);
        logger.DidNotReceiveWithAnyArgs().WriteLine(default(string), default);
    }

    [TestMethod]
    public void Navigate_NonCriticalException_LogsAndDoesNotThrow()
    {
        openBrowser.When(x => x.Invoke(Url)).Do(_ => throw new InvalidOperationException("no default browser"));

        var act = () => testSubject.Navigate(Url);

        act.Should().NotThrow();
        logger.Received(1).WriteLine(Resources.FailedToOpenBrowser, Url, "no default browser");
    }

    [TestMethod]
    public void Navigate_NonCriticalException_UrlContainsUserInfo_LogsRedactedUrl()
    {
        const string url = "https://user:secret@localhost:9000/account/security";
        const string redactedUrl = "https://localhost:9000/account/security";
        openBrowser.When(x => x.Invoke(url)).Do(_ => throw new InvalidOperationException("no default browser"));

        var act = () => testSubject.Navigate(url);

        act.Should().NotThrow();
        openBrowser.Received(1).Invoke(url);
        logger.Received(1).WriteLine(Resources.FailedToOpenBrowser, redactedUrl, "no default browser");
    }

    [TestMethod]
    public void Navigate_CriticalException_Throws()
    {
        openBrowser.When(x => x.Invoke(Url)).Do(_ => throw new StackOverflowException());

        var act = () => testSubject.Navigate(Url);

        act.Should().ThrowExactly<StackOverflowException>();
    }
}
