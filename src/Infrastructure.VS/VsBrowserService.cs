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

using System.ComponentModel.Composition;
using Microsoft.VisualStudio.Shell;
using SonarLint.VisualStudio.Core;

namespace SonarLint.VisualStudio.Infrastructure.VS;

[Export(typeof(IBrowserService))]
[PartCreationPolicy(CreationPolicy.Shared)]
internal class VsBrowserService : IBrowserService
{
    private readonly ILogger logger;
    private readonly Action<string> openBrowser;

    [ImportingConstructor]
    public VsBrowserService(ILogger logger) : this(logger, VsShellUtilities.OpenSystemBrowser)
    {
    }

    internal VsBrowserService(ILogger logger, Action<string> openBrowser)
    {
        this.logger = logger.ForContext(nameof(VsBrowserService));
        this.openBrowser = openBrowser;
    }

    public void Navigate(string url)
    {
        try
        {
            openBrowser(url);
        }
        catch (Exception ex) when (!ErrorHandler.IsCriticalException(ex))
        {
            logger.WriteLine(Resources.FailedToOpenBrowser, RedactUserInfo(url), ex.Message);
        }
    }

    private static string RedactUserInfo(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) && !string.IsNullOrEmpty(uri.UserInfo)
            ? new UriBuilder(uri) { UserName = string.Empty, Password = string.Empty }.Uri.ToString()
            : url;
}
