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

using SonarLint.VisualStudio.SLCore.Service.Plugin.Models;
using Language = SonarLint.VisualStudio.SLCore.Common.Models.Language;

namespace SonarLint.VisualStudio.Integration.Vsix.Settings;

public enum EnabledLanguageTone
{
    Active,
    Failed,
    Warning,
    Foreground,
    Muted
}

public enum EnabledLanguagePending
{
    None,
    WillEnable,
    WillDisable
}

/// <summary>
/// Row state for the Enabled languages options page. The saved selection is captured when the model is created,
/// so checkbox changes do not reorder the list until the page is applied.
/// </summary>
internal sealed class EnabledLanguagesModel
{
    public const string Disclaimer = "These settings apply only in standalone mode, when not connected to SonarQube Server or Cloud.";
    public const string ConnectedOnlyStatus = "Only with Cloud or Server";
    public const string Installing = "Installing...";
    public const string WillEnable = "(will be enabled)";
    public const string WillDisable = "(will be disabled)";
    public const string Retry = "Retry";

    private readonly HashSet<Language> standaloneLanguages;
    private readonly HashSet<Language> selectedAtBuild;
    private readonly Dictionary<Language, bool> checkedLanguages = new();
    private List<PluginStatusDto> visible = new();

    public EnabledLanguagesModel(IEnumerable<Language> standaloneLanguages, IEnumerable<Language> savedSelection)
    {
        this.standaloneLanguages = standaloneLanguages.ToHashSet();
        selectedAtBuild = new HashSet<Language>();
        foreach (var language in savedSelection)
        {
            if (this.standaloneLanguages.Contains(language))
            {
                selectedAtBuild.Add(language);
                checkedLanguages[language] = true;
            }
        }
    }

    public void Show(IReadOnlyList<PluginStatusDto> statuses) => visible = Sort(Filter(statuses ?? new List<PluginStatusDto>()));

    /// <summary>
    /// Replaces rows present in <paramref name="updates"/>. A notification for a bound scope is ignored.
    /// </summary>
    public void ApplyUpdate(string configurationScopeId, IReadOnlyList<PluginStatusDto> updates)
    {
        if (!string.IsNullOrEmpty(configurationScopeId))
        {
            return;
        }

        Show(Merge(visible, updates ?? new List<PluginStatusDto>()));
    }

    public bool SetChecked(Language language, bool value)
    {
        var row = Row(language);
        if (row == null || !row.IsEditable)
        {
            return false;
        }

        checkedLanguages[language] = value;
        return true;
    }

    public IReadOnlyCollection<Language> SelectedLanguages() =>
        checkedLanguages.Where(pair => pair.Value && standaloneLanguages.Contains(pair.Key)).Select(pair => pair.Key).ToHashSet();

    public bool IsSelectionChanged() => !selectedAtBuild.SetEquals(SelectedLanguages());

    public IReadOnlyList<EnabledLanguageRow> Rows() => visible.Select(ToRow).ToList();

    public EnabledLanguageRow Row(Language language) => Rows().FirstOrDefault(row => row.Language == language);

    private EnabledLanguageRow ToRow(PluginStatusDto status)
    {
        var connectedOnly = IsConnectedOnly(status);
        var displayed = DisplayedState(status);
        var pending = Pending(status, connectedOnly);
        return new EnabledLanguageRow(
            status.language,
            NameOf(status),
            IsChecked(status, connectedOnly),
            IsEditable(status, connectedOnly),
            connectedOnly,
            StatusLabel(status, connectedOnly, displayed),
            Tone(connectedOnly, displayed),
            pending,
            PendingText(pending),
            !connectedOnly && displayed == PluginStateDto.FAILED && status.source == ArtifactSourceDto.ON_DEMAND);
    }

    private bool IsChecked(PluginStatusDto status, bool connectedOnly)
    {
        if (connectedOnly)
        {
            return false;
        }

        return checkedLanguages.TryGetValue(status.language, out var enabled) && enabled;
    }

    private static bool IsEditable(PluginStatusDto status, bool connectedOnly) =>
        !connectedOnly && status.state != PluginStateDto.PREMIUM && status.state != PluginStateDto.UNSUPPORTED;

    private EnabledLanguagePending Pending(PluginStatusDto status, bool connectedOnly)
    {
        if (connectedOnly)
        {
            return EnabledLanguagePending.None;
        }

        var enabled = IsChecked(status, false);
        var saved = selectedAtBuild.Contains(status.language);
        if (enabled && !saved)
        {
            return EnabledLanguagePending.WillEnable;
        }

        if (!enabled && saved)
        {
            return EnabledLanguagePending.WillDisable;
        }

        return EnabledLanguagePending.None;
    }

    private PluginStateDto DisplayedState(PluginStatusDto status)
    {
        if (!selectedAtBuild.Contains(status.language) && status.state != PluginStateDto.PREMIUM && status.state != PluginStateDto.UNSUPPORTED)
        {
            return PluginStateDto.DISABLED;
        }

        return status.state;
    }

    private static string StatusLabel(PluginStatusDto status, bool connectedOnly, PluginStateDto displayed)
    {
        if (connectedOnly)
        {
            return ConnectedOnlyStatus;
        }

        if (displayed == PluginStateDto.DOWNLOADING)
        {
            return Installing;
        }

        return displayed switch
        {
            PluginStateDto.ACTIVE => "Active",
            PluginStateDto.SYNCED => "Synced",
            PluginStateDto.FAILED => "Failed",
            PluginStateDto.PREMIUM => "Premium",
            PluginStateDto.UNSUPPORTED => "Unsupported",
            PluginStateDto.DISABLED => "Disabled",
            _ => displayed.ToString()
        };
    }

    private static EnabledLanguageTone Tone(bool connectedOnly, PluginStateDto displayed)
    {
        if (connectedOnly)
        {
            return EnabledLanguageTone.Muted;
        }

        return displayed switch
        {
            PluginStateDto.ACTIVE => EnabledLanguageTone.Active,
            PluginStateDto.FAILED => EnabledLanguageTone.Failed,
            PluginStateDto.DISABLED => EnabledLanguageTone.Foreground,
            _ => EnabledLanguageTone.Warning
        };
    }

    private static string PendingText(EnabledLanguagePending pending) => pending switch
    {
        EnabledLanguagePending.WillEnable => WillEnable,
        EnabledLanguagePending.WillDisable => WillDisable,
        _ => null
    };

    private bool IsConnectedOnly(PluginStatusDto status) => !standaloneLanguages.Contains(status.language);

    private List<PluginStatusDto> Filter(IReadOnlyList<PluginStatusDto> statuses) =>
        statuses.Where(ShouldShow).ToList();

    private bool ShouldShow(PluginStatusDto status)
    {
        if (status.state == PluginStateDto.UNSUPPORTED)
        {
            return false;
        }

        if (!standaloneLanguages.Contains(status.language))
        {
            return true;
        }

        return status.state != PluginStateDto.PREMIUM;
    }

    private List<PluginStatusDto> Sort(List<PluginStatusDto> statuses) =>
        statuses
            .OrderBy(IsConnectedOnly)
            .ThenBy(status => !selectedAtBuild.Contains(status.language))
            .ThenBy(NameOf, StringComparer.OrdinalIgnoreCase)
            .ToList();

    private static List<PluginStatusDto> Merge(IReadOnlyList<PluginStatusDto> current, IReadOnlyList<PluginStatusDto> updates)
    {
        if (current.Count == 0)
        {
            return updates.ToList();
        }

        var updatesByLanguage = updates.ToDictionary(update => update.language);
        var merged = new List<PluginStatusDto>(current.Count + updates.Count);
        var shown = new HashSet<Language>();
        foreach (var row in current)
        {
            merged.Add(updatesByLanguage.TryGetValue(row.language, out var update) ? update : row);
            shown.Add(row.language);
        }

        foreach (var update in updates)
        {
            if (shown.Add(update.language))
            {
                merged.Add(update);
            }
        }

        return merged;
    }

    private static string NameOf(PluginStatusDto status) =>
        string.IsNullOrEmpty(status.pluginName) ? status.language.ToString() : status.pluginName;
}

internal sealed class EnabledLanguageRow
{
    public EnabledLanguageRow(
        Language language,
        string name,
        bool isChecked,
        bool isEditable,
        bool isConnectedOnly,
        string statusLabel,
        EnabledLanguageTone tone,
        EnabledLanguagePending pending,
        string pendingText,
        bool canRetry)
    {
        Language = language;
        Name = name;
        IsChecked = isChecked;
        IsEditable = isEditable;
        IsConnectedOnly = isConnectedOnly;
        StatusLabel = statusLabel;
        Tone = tone;
        Pending = pending;
        PendingText = pendingText;
        CanRetry = canRetry;
    }

    public Language Language { get; }
    public string Name { get; }
    public bool IsChecked { get; }
    public bool IsEditable { get; }
    public bool IsConnectedOnly { get; }
    public string StatusLabel { get; }
    public EnabledLanguageTone Tone { get; }
    public EnabledLanguagePending Pending { get; }
    public string PendingText { get; }
    public bool CanRetry { get; }
    public bool HasPending => Pending != EnabledLanguagePending.None;
}
