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

using System;
using System.ComponentModel.Composition;
using System.Diagnostics.CodeAnalysis;
using System.Windows;
using SonarLint.VisualStudio.ConnectedMode.UI;
using SonarLint.VisualStudio.Core.Telemetry;
using SonarLint.VisualStudio.Integration.SupportedLanguages;

namespace SonarLint.VisualStudio.Integration.Vsix.SupportedLanguages;

[Export(typeof(ISupportedLanguagesWindowService))]
[PartCreationPolicy(CreationPolicy.Shared)]
[method: ImportingConstructor]
internal class SupportedLanguagesWindowService(
    ISupportedLanguagesDialogViewModelFactory viewModelFactory,
    ITelemetryManager telemetryManager) : ISupportedLanguagesWindowService
{
    private const double MinDialogHeight = 600;
    private const double MaxDialogHeight = 900;
    private const double MaxOwnerHeightRatio = 0.75;

    [ExcludeFromCodeCoverage]
    public void Show()
    {
        using var viewModel = viewModelFactory.Create();
        var supportedLanguagesWindow = new SupportedLanguagesDialogWindow(viewModel);
        telemetryManager.SupportedLanguagesPanelOpened();
        var owner = Application.Current.MainWindow;
        // Follows the Visual Studio window, which also works when it is not on the primary screen
        supportedLanguagesWindow.Height = Math.Max(MinDialogHeight, Math.Min(MaxDialogHeight, (owner?.ActualHeight ?? 0) * MaxOwnerHeightRatio));
        supportedLanguagesWindow.ShowDialog(owner);
    }
}
