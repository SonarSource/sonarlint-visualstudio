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

public interface IEnabledLanguagesService
{
    /// <summary>
    /// The languages that can be enabled in standalone mode.
    /// </summary>
    IReadOnlyCollection<Language> StandaloneLanguages { get; }

    /// <summary>
    /// The standalone languages that are currently enabled: the saved selection when there is one, otherwise the default languages (C#, VB.NET and Secrets).
    /// Connected-only languages are never included.
    /// </summary>
    IReadOnlyCollection<Language> EffectiveEnabledLanguages();

    /// <summary>
    /// Stores the standalone languages in <paramref name="selected"/> and sends them to SLCore. Connected-only languages are dropped.
    /// The selection is stored even when it covers every standalone language.
    /// </summary>
    void SaveSelection(IReadOnlyCollection<Language> selected);

    /// <summary>
    /// Adds the standalone languages in <paramref name="languages"/> to the enabled ones. Nothing is stored or sent when none of them is new.
    /// </summary>
    void EnableLanguages(IReadOnlyCollection<Language> languages);

    /// <summary>
    /// The languages in <paramref name="languages"/> that can be enabled in standalone mode and are not enabled yet.
    /// </summary>
    IReadOnlyCollection<Language> GetDisabledStandaloneLanguages(IEnumerable<Language> languages);

    /// <summary>
    /// Asks the backend to download again the analyzer of <paramref name="language"/> after a failed download.
    /// </summary>
    void RetryDownload(Language language);
}
