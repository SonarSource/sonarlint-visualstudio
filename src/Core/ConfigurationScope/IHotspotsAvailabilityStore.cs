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

namespace SonarLint.VisualStudio.Core.ConfigurationScope;

/// <summary>
/// Whether Security Hotspots are possible in the active configuration scope, as SLCore last told. True until it says otherwise.
/// </summary>
public interface IHotspotsAvailabilityStore
{
    /// <summary>
    /// Lock-free, so it can be read on any thread, including the UI thread.
    /// </summary>
    bool AreAvailable { get; }

    /// <summary>
    /// True when SLCore did not say that the hotspots are unavailable in the given scope.
    /// </summary>
    bool IsAvailable(string configurationScopeId);

    /// <returns>False when the scope is not the active one.</returns>
    bool TryUpdate(string configurationScopeId, bool areAvailable);

    /// <summary>
    /// Raised only when <see cref="AreAvailable"/> changes.
    /// </summary>
    event EventHandler AvailabilityChanged;
}
