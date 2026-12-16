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

namespace SonarLint.VisualStudio.IssueVisualization.Security.ReportView.Filters;

internal interface IIssueTypeFilterViewModel
{
    IssueType IssueType { get; }
    bool IsSelected { get; set; }
    bool IsAvailable { get; }
}

internal class IssueTypeFilterViewModel(IssueType issueType) : ViewModelBase, IIssueTypeFilterViewModel
{
    private bool isSelected = true;
    private bool isAvailable = true;
    public IssueType IssueType { get; } = issueType;

    public bool IsSelected
    {
        get => isSelected;
        set
        {
            isSelected = value;
            RaisePropertyChanged();
        }
    }

    /// <summary>
    /// When false, the filter is hidden and the issues of its type are not shown, whatever <see cref="IsSelected"/> is
    /// </summary>
    public bool IsAvailable
    {
        get => isAvailable;
        set
        {
            isAvailable = value;
            RaisePropertyChanged();
        }
    }
}
