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
using SonarLint.VisualStudio.Integration.Resources;
using SonarLint.VisualStudio.Integration.Service;
using SonarLint.VisualStudio.SLCore.Service.Plugin.Models;

namespace SonarLint.VisualStudio.Integration.SupportedLanguages;

[Export(typeof(IPluginStatusDtoToPluginStatusDisplayConverter))]
[PartCreationPolicy(CreationPolicy.Shared)]
internal class PluginStatusDtoToPluginStatusDisplayConverter : IPluginStatusDtoToPluginStatusDisplayConverter
{
    public PluginStatusDisplay Convert(PluginStatusDto dto) =>
        new(dto.pluginName, dto.state, dto.source, GetSourceText(dto), dto.language);

    private static string GetSourceText(PluginStatusDto dto) =>
        dto.source switch
        {
            ArtifactSourceDto.EMBEDDED or ArtifactSourceDto.ON_DEMAND =>
                string.Format(Strings.PluginStatuses_SourceIde, VersionHelper.SonarLintVersion),
            ArtifactSourceDto.SONARQUBE_SERVER =>
                string.Format(Strings.PluginStatuses_SourceServer, dto.serverVersion),
            ArtifactSourceDto.SONARQUBE_CLOUD =>
                Strings.PluginStatuses_SourceCloud,
            _ => string.Empty
        };
}
