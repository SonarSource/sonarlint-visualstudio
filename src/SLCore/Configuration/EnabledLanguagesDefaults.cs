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

namespace SonarLint.VisualStudio.SLCore.Configuration;

public static class EnabledLanguagesDefaults
{
    /// <summary>
    /// Languages enabled when the user has never saved a selection. Only these analyzers are pulled by default.
    /// </summary>
    public static IReadOnlyCollection<Language> Languages { get; } = [Language.CS, Language.VBNET, Language.SECRETS];

    /// <summary>
    /// Returns the selection stored in <paramref name="stored"/>, or the default languages found in <paramref name="standaloneLanguages"/>
    /// when nothing is stored.
    /// </summary>
    public static IReadOnlyCollection<Language> StoredOrDefault(string? stored, IEnumerable<Language> standaloneLanguages) =>
        EnabledLanguagesSerializer.Deserialize(stored) ?? DefaultsIn(standaloneLanguages);

    private static List<Language> DefaultsIn(IEnumerable<Language> standaloneLanguages)
    {
        var standalone = standaloneLanguages.ToHashSet();
        return Languages.Where(standalone.Contains).ToList();
    }
}
