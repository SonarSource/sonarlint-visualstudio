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
using System.Diagnostics;
using Microsoft.VisualStudio;
using Microsoft.VisualStudio.Shell;
using SonarLint.VisualStudio.Core;
using ErrorHandler = Microsoft.VisualStudio.ErrorHandler;

namespace SonarLint.VisualStudio.Integration.Helpers
{
    [Export(typeof(IOutputWindowService))]
    internal class OutputWindowService : IOutputWindowService
    {
        private readonly IServiceProvider serviceProvider;
        private readonly IToolWindowService toolWindowService;

        [ImportingConstructor]
        public OutputWindowService([Import(typeof(SVsServiceProvider))] IServiceProvider serviceProvider,
            IToolWindowService toolWindowService)
        {
            this.serviceProvider = serviceProvider;
            this.toolWindowService = toolWindowService;
        }

        public void Show()
        {
            var sonarLintOutputPane = VsShellUtils.GetOrCreateSonarLintOutputPane(serviceProvider);
            Debug.Assert(sonarLintOutputPane != null, "Failed to create SonarLint pane");

#pragma warning disable S2589
            // Release builds omit the debug assertion, so the null guard still handles a failed attempt to create the output pane.
            if (sonarLintOutputPane == null)
            {
                return;
            }
#pragma warning restore S2589

            var hr = sonarLintOutputPane.Activate();
            Debug.Assert(ErrorHandler.Succeeded(hr), "Failed to activate SonarLint pane: " + hr);

            if (ErrorHandler.Succeeded(hr))
            {
                toolWindowService.Show(VSConstants.StandardToolWindows.Output);
            }
        }
    }
}
