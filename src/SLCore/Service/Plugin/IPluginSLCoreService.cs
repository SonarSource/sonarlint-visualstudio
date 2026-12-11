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

using SonarLint.VisualStudio.SLCore.Core;
using SonarLint.VisualStudio.SLCore.Protocol;

namespace SonarLint.VisualStudio.SLCore.Service.Plugin;

[JsonRpcClass("plugin")]
public interface IPluginSLCoreService : ISLCoreService
{
    /// <summary>
    /// Gets plugin statuses from SLCORE.
    /// </summary>
    Task<GetPluginStatusesResponse> GetPluginStatusesAsync(GetPluginStatusesParams parameters);

    /// <summary>
    /// Replaces the languages the user wants analyzed. Languages outside the IDE catalog are ignored.
    /// Plugins are reloaded so the new selection applies without restarting the backend.
    /// </summary>
    void SetStandaloneEnabledLanguages(SetStandaloneEnabledLanguagesParams parameters);

    /// <summary>
    /// Downloads again an analyzer whose previous download failed. A null configuration scope retries the standalone download.
    /// </summary>
    void RetryDownload(RetryDownloadParams parameters);
}
