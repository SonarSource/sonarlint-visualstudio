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

using System.ComponentModel.Composition;
using System.Diagnostics.CodeAnalysis;
using System.Windows.Input;
using Microsoft.VisualStudio.PlatformUI;
using Microsoft.VisualStudio.Threading;
using SonarLint.VisualStudio.IssueVisualization.Helpers;

namespace SonarLint.VisualStudio.IssueVisualization.IssueVisualizationControl.ViewModels.Commands
{
    public interface INavigateToDocumentationCommand : ICommand
    {
    }

    [Export(typeof(INavigateToDocumentationCommand))]
    [PartCreationPolicy(CreationPolicy.Shared)]
    internal class NavigateToDocumentationCommand : DelegateCommand, INavigateToDocumentationCommand
    {
        [ImportingConstructor]
        [ExcludeFromCodeCoverage] // Only supplies the VS ThreadHelper.JoinableTaskFactory, which cannot be resolved outside Visual Studio
        public NavigateToDocumentationCommand(IShowInBrowserService showInBrowserService)
            : this(showInBrowserService, Microsoft.VisualStudio.Shell.ThreadHelper.JoinableTaskFactory)
        {
        }

        // For testing
        internal NavigateToDocumentationCommand(IShowInBrowserService showInBrowserService, JoinableTaskFactory joinableTaskFactory)
            : base(parameter => showInBrowserService.ShowDocumentation(), parameter => true, joinableTaskFactory)
        {
        }
    }
}
