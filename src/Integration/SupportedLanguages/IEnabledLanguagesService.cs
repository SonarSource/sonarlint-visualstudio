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

namespace SonarLint.VisualStudio.Integration.SupportedLanguages;

public interface IEnabledLanguagesService
{
    /// <summary>
    /// Languages checked when the user has not changed the page. A missing preference is every standalone language.
    /// Connected-only languages are never included.
    /// </summary>
    IReadOnlyCollection<Language> EffectiveEnabledLanguages();

    void SetLanguageEnabled(Language language, bool enabled);

    void EnableLanguages(IReadOnlyCollection<Language> languages);

    /// <summary>
    /// Stores the standalone languages in <paramref name="selected"/>. Connected-only languages are dropped.
    /// When the selection covers every standalone language the preference is removed.
    /// </summary>
    void SaveSelection(IReadOnlyCollection<Language> selected);

    bool IsDismissed(Language language);

    void Dismiss(IReadOnlyCollection<Language> languages);
}
