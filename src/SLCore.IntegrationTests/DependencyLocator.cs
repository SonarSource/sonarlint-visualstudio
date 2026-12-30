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

using System.IO;
using System.Linq;
using System.Xml;

namespace SonarLint.VisualStudio.SLCore.IntegrationTests;

public class DependencyLocator // this might be reused in the product code in the future
{
    public static string SloopBasePath { get; private set; }

    static DependencyLocator()
    {
        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);

        var dependencyProps = new XmlDocument();
        dependencyProps.Load("EmbeddedSonarAnalyzer.props");

        EnsureSloopIsAvailable(localAppData, dependencyProps);
    }

    private static void EnsureSloopIsAvailable(string localAppData, XmlDocument dependencyProps)
    {
        var sloopVersion = GetDependencyVersion("EmbeddedSloopVersion", dependencyProps);
        var sloopPath = Path.Combine(localAppData,
            "SLVS_Build_Sloop",
            $"sonarlint-backend-cli-{sloopVersion}-windows_x64");
        if (!Directory.Exists(sloopPath))
        {
            throw new InvalidOperationException($"Can't locate SLOOP {sloopVersion}");
        }

        SloopBasePath = sloopPath;
    }

    private static string GetDependencyVersion(string tagName, XmlDocument dependencyProps)
    {
        var elementsByTagName = dependencyProps.GetElementsByTagName(tagName);
        if (elementsByTagName.Count != 1)
        {
            throw new InvalidOperationException($"No version found for {tagName}");
        }

        return elementsByTagName[0].InnerText;
    }
}
