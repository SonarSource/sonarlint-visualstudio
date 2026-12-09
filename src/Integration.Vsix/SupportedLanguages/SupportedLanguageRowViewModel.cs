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

using SonarLint.VisualStudio.Core.WPF;
using SonarLint.VisualStudio.Integration.SupportedLanguages;
using SonarLint.VisualStudio.SLCore.Service.Plugin.Models;
using Language = SonarLint.VisualStudio.SLCore.Common.Models.Language;

namespace SonarLint.VisualStudio.Integration.Vsix.SupportedLanguages;

internal sealed class SupportedLanguageRowViewModel : ViewModelBase
{
    private readonly Action<Language, bool> setLanguageEnabled;
    private readonly bool isStandaloneLanguage;
    private bool isLanguageEnabled;

    public SupportedLanguageRowViewModel(
        PluginStatusDisplay plugin,
        Action<Language, bool> setLanguageEnabled,
        bool isStandaloneLanguage = true,
        bool isLanguageEnabled = false)
    {
        Plugin = plugin;
        this.setLanguageEnabled = setLanguageEnabled;
        this.isStandaloneLanguage = isStandaloneLanguage;
        this.isLanguageEnabled = isLanguageEnabled;
    }

    public PluginStatusDisplay Plugin { get; }

    public string PluginName => Plugin.PluginName;

    public PluginStateDto State => Plugin.State;

    public ArtifactSourceDto? Source => Plugin.Source;

    public string SourceText => Plugin.SourceText;

    public bool IsToggleable =>
        isStandaloneLanguage
        && Plugin.Language is not null
        && Plugin.State is not PluginStateDto.PREMIUM and not PluginStateDto.UNSUPPORTED;

    public bool IsLanguageEnabled
    {
        get => isLanguageEnabled;
        set
        {
            if (!IsToggleable || isLanguageEnabled == value)
            {
                return;
            }

            isLanguageEnabled = value;
            RaisePropertyChanged(nameof(IsLanguageEnabled));
            setLanguageEnabled(Plugin.Language.Value, value);
        }
    }
}
