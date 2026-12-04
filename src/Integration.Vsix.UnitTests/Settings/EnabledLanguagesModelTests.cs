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

using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using SonarLint.VisualStudio.Integration.Vsix.Settings;
using SonarLint.VisualStudio.SLCore.Service.Plugin.Models;
using Language = SonarLint.VisualStudio.SLCore.Common.Models.Language;

namespace SonarLint.VisualStudio.Integration.Vsix.UnitTests.Settings;

[TestClass]
public class EnabledLanguagesModelTests
{
    private const string JavaScriptName = "JavaScript";
    private const string SecretsName = "Secrets";
    private static readonly Language[] Standalone = { Language.CS, Language.CPP, Language.JS, Language.SECRETS };

    [TestMethod]
    public void Disclaimer_MatchesTheStandaloneScope() =>
        EnabledLanguagesModel.Disclaimer.Should().Be("These settings apply only in standalone mode, when not connected to SonarQube Server or Cloud.");

    [TestMethod]
    public void SelectedLanguagesStayFirst_AndAToggleDoesNotReorderThem()
    {
        var model = new EnabledLanguagesModel(Standalone, new[] { Language.CPP, Language.CS, Language.SECRETS });
        model.Show(new[]
        {
            Status(Language.JS, JavaScriptName, PluginStateDto.DISABLED, ArtifactSourceDto.EMBEDDED),
            Status(Language.CS, "C#", PluginStateDto.ACTIVE, ArtifactSourceDto.EMBEDDED),
            Status(Language.SECRETS, SecretsName, PluginStateDto.ACTIVE, ArtifactSourceDto.EMBEDDED),
            Status(Language.CPP, "C++", PluginStateDto.DOWNLOADING, ArtifactSourceDto.ON_DEMAND)
        });

        Names(model).Should().Equal("C#", "C++", SecretsName, JavaScriptName);
        model.Row(Language.CPP).StatusLabel.Should().Be("Installing...");
        model.Row(Language.CPP).Tone.Should().Be(EnabledLanguageTone.Warning);
        model.Row(Language.JS).StatusLabel.Should().Be("Disabled");
        model.Row(Language.JS).Tone.Should().Be(EnabledLanguageTone.Foreground);

        model.SetChecked(Language.SECRETS, false).Should().BeTrue();
        model.SetChecked(Language.JS, true).Should().BeTrue();

        Names(model).Should().Equal("C#", "C++", SecretsName, JavaScriptName);
        model.Row(Language.SECRETS).IsChecked.Should().BeFalse();
        model.Row(Language.SECRETS).Pending.Should().Be(EnabledLanguagePending.WillDisable);
        model.Row(Language.SECRETS).PendingText.Should().Be("(will be disabled)");
        model.Row(Language.JS).IsChecked.Should().BeTrue();
        model.Row(Language.JS).Pending.Should().Be(EnabledLanguagePending.WillEnable);
        model.Row(Language.JS).StatusLabel.Should().Be("Disabled");
        model.SelectedLanguages().Should().BeEquivalentTo(new[] { Language.CS, Language.CPP, Language.JS });
    }

    [TestMethod]
    public void ConnectedOnlyLanguagesStayAtTheBottom_AndCannotBeChecked()
    {
        var model = new EnabledLanguagesModel(Standalone, new[] { Language.SECRETS });
        model.Show(new[]
        {
            Status(Language.SHELL, "Shell", PluginStateDto.DISABLED, null),
            Status(Language.JS, JavaScriptName, PluginStateDto.DISABLED, ArtifactSourceDto.EMBEDDED),
            Status(Language.AZUREPIPELINES, "Azure Pipelines", PluginStateDto.PREMIUM, null),
            Status(Language.SECRETS, SecretsName, PluginStateDto.ACTIVE, ArtifactSourceDto.EMBEDDED),
            Status(Language.CS, "C#", PluginStateDto.DISABLED, ArtifactSourceDto.EMBEDDED)
        });

        Names(model).Should().Equal(SecretsName, "C#", JavaScriptName, "Azure Pipelines", "Shell");
        var shell = model.Row(Language.SHELL);
        shell.IsConnectedOnly.Should().BeTrue();
        shell.IsChecked.Should().BeFalse();
        shell.IsEditable.Should().BeFalse();
        shell.StatusLabel.Should().Be("Only with Cloud or Server");
        shell.Tone.Should().Be(EnabledLanguageTone.Muted);
        model.SetChecked(Language.SHELL, true).Should().BeFalse();
        model.Row(Language.SHELL).IsChecked.Should().BeFalse();
    }

    [TestMethod]
    public void OnlyASavedFailedOnDemandAnalyzerOffersRetry()
    {
        var model = new EnabledLanguagesModel(Standalone, new[] { Language.CPP, Language.SECRETS });
        model.Show(new[]
        {
            Status(Language.CPP, "C++", PluginStateDto.FAILED, ArtifactSourceDto.ON_DEMAND),
            Status(Language.SECRETS, SecretsName, PluginStateDto.FAILED, ArtifactSourceDto.EMBEDDED),
            Status(Language.JS, JavaScriptName, PluginStateDto.FAILED, ArtifactSourceDto.ON_DEMAND)
        });

        model.Row(Language.CPP).CanRetry.Should().BeTrue();
        model.Row(Language.CPP).Tone.Should().Be(EnabledLanguageTone.Failed);
        model.Row(Language.SECRETS).CanRetry.Should().BeFalse();
        model.Row(Language.JS).CanRetry.Should().BeFalse();
        model.Row(Language.JS).StatusLabel.Should().Be("Disabled");
    }

    [TestMethod]
    public void UnsupportedAndStandalonePremiumRowsAreHidden()
    {
        var model = new EnabledLanguagesModel(Standalone.Append(Language.JAVA), new[] { Language.JS });
        model.Show(new[]
        {
            Status(Language.JS, JavaScriptName, PluginStateDto.ACTIVE, ArtifactSourceDto.EMBEDDED),
            Status(Language.JAVA, "Java", PluginStateDto.PREMIUM, null),
            Status(Language.GO, "Go", PluginStateDto.UNSUPPORTED, null)
        });

        Names(model).Should().Equal(JavaScriptName);
    }

    [TestMethod]
    public void ABoundScopeUpdate_DoesNotReplaceStandaloneStatuses()
    {
        var model = new EnabledLanguagesModel(Standalone, new[] { Language.JS });
        model.Show(new[] { Status(Language.JS, JavaScriptName, PluginStateDto.ACTIVE, ArtifactSourceDto.EMBEDDED) });

        model.ApplyUpdate("bound-scope", new[] { Status(Language.JS, JavaScriptName, PluginStateDto.FAILED, ArtifactSourceDto.ON_DEMAND) });

        model.Row(Language.JS).StatusLabel.Should().Be("Active");
        model.Row(Language.JS).Tone.Should().Be(EnabledLanguageTone.Active);
    }

    [TestMethod]
    public void AStandaloneUpdate_RefreshesTheStatusWithoutMovingTheRow()
    {
        var model = new EnabledLanguagesModel(Standalone, new[] { Language.CPP, Language.JS });
        model.Show(new[]
        {
            Status(Language.JS, JavaScriptName, PluginStateDto.ACTIVE, ArtifactSourceDto.EMBEDDED),
            Status(Language.CPP, "C++", PluginStateDto.DOWNLOADING, ArtifactSourceDto.ON_DEMAND)
        });
        model.SetChecked(Language.JS, false);

        model.ApplyUpdate(null, new[] { Status(Language.CPP, "C++", PluginStateDto.ACTIVE, ArtifactSourceDto.ON_DEMAND) });

        Names(model).Should().Equal("C++", JavaScriptName);
        model.Row(Language.CPP).StatusLabel.Should().Be("Active");
        model.Row(Language.JS).Pending.Should().Be(EnabledLanguagePending.WillDisable);
    }

    private static IEnumerable<string> Names(EnabledLanguagesModel model) => model.Rows().Select(row => row.Name);

    private static PluginStatusDto Status(Language language, string name, PluginStateDto state, ArtifactSourceDto? source) =>
        new(language, name, state, source, null, null, null);
}
