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

public static class EnabledLanguagesSerializer
{
    public static string Serialize(IEnumerable<Language> languages) =>
        string.Join(",", languages.Select(language => language.ToString()).Distinct().OrderBy(name => name, StringComparer.Ordinal));

    /// <summary>
    /// <paramref name="stored"/> null means the user has not chosen. An empty string means the user disabled every language.
    /// Names that are not SLCore language enums are ignored.
    /// </summary>
    public static IReadOnlyCollection<Language>? Deserialize(string? stored)
    {
        if (stored == null)
        {
            return null;
        }

        if (stored.Length == 0)
        {
            return [];
        }

        var languages = new List<Language>();
        foreach (var name in stored.Split(','))
        {
            var trimmed = name.Trim();
            if (trimmed.Length == 0)
            {
                continue;
            }

            // Only defined enum names are accepted. Enum.TryParse also parses numeric text such as "42", "1" or "+1",
            // so the value must be defined and the name must not start with a digit or a sign, which no enum name does.
            if (Enum.TryParse(trimmed, out Language language) && Enum.IsDefined(typeof(Language), language) && !char.IsDigit(trimmed[0]) && trimmed[0] != '+' && trimmed[0] != '-')
            {
                languages.Add(language);
            }
        }

        return languages;
    }
}
