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

using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.Windows;
using Microsoft.VisualStudio.Shell;
using SonarLint.VisualStudio.Core;
using SonarLint.VisualStudio.Integration.SupportedLanguages;
using SonarLint.VisualStudio.SLCore.Configuration;
using SonarLint.VisualStudio.SLCore.Core;

namespace SonarLint.VisualStudio.Integration.Vsix.Settings;

[ExcludeFromCodeCoverage]
internal class EnabledLanguagesDialogPage : UIElementDialogPage
{
    public const string PageName = "Enabled languages";

    private EnabledLanguagesDialogControl dialogControl;
    private EnabledLanguagesViewModel viewModel;

    protected override UIElement Child => dialogControl ??= new EnabledLanguagesDialogControl(ViewModel);

    private EnabledLanguagesViewModel ViewModel =>
        viewModel ??= new EnabledLanguagesViewModel(
            Site.GetMefService<IEnabledLanguagesService>(),
            Site.GetMefService<ISLCoreLanguageProvider>(),
            Site.GetMefService<IPluginStatusesStore>(),
            Site.GetMefService<ISLCoreServiceProvider>(),
            Site.GetMefService<IThreadHandling>(),
            Site.GetMefService<ILogger>());

    protected override void OnActivate(CancelEventArgs e)
    {
        ViewModel.Load();
        base.OnActivate(e);
    }

    protected override void OnApply(PageApplyEventArgs e)
    {
        if (e.ApplyBehavior == ApplyKind.Apply)
        {
            ViewModel.Apply();
        }

        base.OnApply(e);
    }

    protected override void OnClosed(EventArgs e)
    {
        viewModel?.Dispose();
        base.OnClosed(e);
    }
}
