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

using System.Diagnostics.CodeAnalysis;
using System.Windows;

namespace SonarLint.VisualStudio.Integration.Vsix.SupportedLanguages;

[ExcludeFromCodeCoverage]
internal sealed partial class SupportedLanguagesDialogWindow : Window
{
    public SupportedLanguagesDialogViewModel ViewModel { get; }

    public SupportedLanguagesDialogWindow(SupportedLanguagesDialogViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();
    }

    private void SetUpConnection_Click(object sender, RoutedEventArgs e) => ViewModel.SetUpConnection();

    private void RestartBackend_Click(object sender, RoutedEventArgs e) => ViewModel.RestartBackend();

    private void Retry_Click(object sender, RoutedEventArgs e)
    {
        if (((FrameworkContentElement)sender).DataContext is SupportedLanguageRowViewModel row)
        {
            ViewModel.RetryDownload(row.Language);
        }
    }

    private void Apply_Click(object sender, RoutedEventArgs e) => ViewModel.Apply();
}
