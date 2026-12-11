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
using SonarLint.VisualStudio.SLCore.Service.Plugin.Models;
using Language = SonarLint.VisualStudio.SLCore.Common.Models.Language;

namespace SonarLint.VisualStudio.Integration.Vsix.SupportedLanguages;

internal sealed class SupportedLanguageRowViewModel : ViewModelBase
{
    private readonly Language language;
    private readonly Action<Language, bool> setLanguageEnabled;
    private bool isLanguageEnabled;

    public SupportedLanguageRowViewModel(
        PluginStatusDto plugin,
        Action<Language, bool> setLanguageEnabled,
        bool isToggleable,
        bool isLanguageEnabled)
    {
        language = plugin.language;
        PluginName = plugin.pluginName;
        State = plugin.state;
        this.setLanguageEnabled = setLanguageEnabled;
        IsToggleable = isToggleable;
        this.isLanguageEnabled = isToggleable && isLanguageEnabled;
    }

    public string PluginName { get; }

    public PluginStateDto State { get; }

    public bool IsToggleable { get; }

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
            setLanguageEnabled(language, value);
        }
    }
}
