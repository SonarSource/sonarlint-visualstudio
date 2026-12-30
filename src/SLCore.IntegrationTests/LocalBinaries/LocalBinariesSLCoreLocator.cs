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

using SonarLint.VisualStudio.SLCore.Configuration;

namespace SonarLint.VisualStudio.SLCore.IntegrationTests.LocalBinaries;

/// <summary>
/// Launches SLCore like production does, except that it downloads the analyzers from the given server.
/// The URL is a launch argument rather than a JAVA_TOOL_OPTIONS environment variable, which the JVM reports on stderr.
/// </summary>
internal sealed class LocalBinariesSLCoreLocator(ISLCoreLocator slCoreLocator, string binariesUrl) : ISLCoreLocator
{
    public bool IsCustomJreSet() => slCoreLocator.IsCustomJreSet();

    public bool IsGlobalJreAvailable() => slCoreLocator.IsGlobalJreAvailable();

    public void SetCustomJreToGlobal() => slCoreLocator.SetCustomJreToGlobal();

    public SLCoreLaunchParameters LocateExecutable()
    {
        var launchParameters = slCoreLocator.LocateExecutable();
        return new SLCoreLaunchParameters(launchParameters.PathToExecutable, $"-Dsonarlint.ondemand.url={binariesUrl} {launchParameters.LaunchArguments}");
    }
}
