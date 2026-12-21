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
using Moq;
using SonarLint.VisualStudio.Core;
using SonarLint.VisualStudio.IssueVisualization.Editor;
using SonarLint.VisualStudio.IssueVisualization.Helpers;
using SonarLint.VisualStudio.IssueVisualization.IssueVisualizationControl.ViewModels.Commands;
using SonarLint.VisualStudio.IssueVisualization.Models;
using ThreadHelper = SonarLint.VisualStudio.TestInfrastructure.ThreadHelper;

namespace SonarLint.VisualStudio.IssueVisualization.UnitTests.IssueVisualizationControl.ViewModelCommands
{
    /// <summary>
    /// These tests exist solely to exercise the public, [ImportingConstructor]-annotated,
    /// single-argument constructors of the NavigateTo*Command classes (which chain to the
    /// internal constructor using Microsoft.VisualStudio.Shell.ThreadHelper.JoinableTaskFactory).
    /// The "normal" behavioural tests for these commands (using the internal,
    /// test-friendly constructor that accepts an explicit JoinableTaskFactory) live in the
    /// sibling NavigateTo*CommandTests.cs files.
    /// </summary>
    [TestClass]
    public class NavigationCommandsPublicCtorTests
    {
        [TestInitialize]
        public void TestInitialize()
        {
            // The public constructors delegate to Microsoft.VisualStudio.Shell.ThreadHelper.JoinableTaskFactory,
            // which requires the current thread to have been set up as the VS UI thread.
            ThreadHelper.SetCurrentThreadAsUIThread();
        }

        #region NavigateToCodeLocationCommand

        [TestMethod]
        public void NavigateToCodeLocationCommand_PublicCtor_CanExecute_NullParameter_False()
        {
            var locationNavigator = new Mock<ILocationNavigator>();

            var testSubject = new NavigateToCodeLocationCommand(locationNavigator.Object);

            var result = testSubject.CanExecute(null);
            result.Should().BeFalse();

            locationNavigator.VerifyNoOtherCalls();
        }

        [TestMethod]
        public void NavigateToCodeLocationCommand_PublicCtor_CanExecute_ParameterIsLocationVisualization_True()
        {
            var locationNavigator = new Mock<ILocationNavigator>();

            var testSubject = new NavigateToCodeLocationCommand(locationNavigator.Object);

            var result = testSubject.CanExecute(Mock.Of<IAnalysisIssueLocationVisualization>());
            result.Should().BeTrue();

            locationNavigator.VerifyNoOtherCalls();
        }

        [TestMethod]
        public void NavigateToCodeLocationCommand_PublicCtor_Execute_LocationNavigated()
        {
            var locationNavigator = new Mock<ILocationNavigator>();
            var locationViz = Mock.Of<IAnalysisIssueLocationVisualization>();

            var testSubject = new NavigateToCodeLocationCommand(locationNavigator.Object);

            testSubject.Execute(locationViz);

            locationNavigator.Verify(x => x.TryNavigatePartial(locationViz), Times.Once);
            locationNavigator.VerifyNoOtherCalls();
        }

        #endregion

        #region NavigateToDocumentationCommand

        [TestMethod]
        public void NavigateToDocumentationCommand_PublicCtor_CanExecute_True()
        {
            var browserService = new Mock<IShowInBrowserService>();

            var testSubject = new NavigateToDocumentationCommand(browserService.Object);

            var result = testSubject.CanExecute(null);
            result.Should().BeTrue();

            browserService.VerifyNoOtherCalls();
        }

        [TestMethod]
        public void NavigateToDocumentationCommand_PublicCtor_Execute_DocumentationShown()
        {
            var browserService = new Mock<IShowInBrowserService>();

            var testSubject = new NavigateToDocumentationCommand(browserService.Object);

            testSubject.Execute(null);

            browserService.Verify(x => x.ShowDocumentation(), Times.Once);
            browserService.VerifyNoOtherCalls();
        }

        #endregion

        #region NavigateToRuleDescriptionCommand

        [TestMethod]
        public void NavigateToRuleDescriptionCommand_PublicCtor_CanExecute_InvalidObjectType_False()
        {
            var educationService = new Mock<IEducation>();

            var testSubject = new NavigateToRuleDescriptionCommand(educationService.Object);

            var result = testSubject.CanExecute("not a valid param");
            result.Should().BeFalse();

            educationService.VerifyNoOtherCalls();
        }

        [TestMethod]
        public void NavigateToRuleDescriptionCommand_PublicCtor_CanExecute_ValidRuleKey_True()
        {
            var educationService = new Mock<IEducation>();

            var testSubject = new NavigateToRuleDescriptionCommand(educationService.Object);

            var executeParam = new NavigateToRuleDescriptionCommandParam { FullRuleKey = "csharpsquid:S222" };

            var result = testSubject.CanExecute(executeParam);
            result.Should().BeTrue();

            educationService.VerifyNoOtherCalls();
        }

        [TestMethod]
        public void NavigateToRuleDescriptionCommand_PublicCtor_CanExecute_InvalidRuleKey_False()
        {
            var educationService = new Mock<IEducation>();

            var testSubject = new NavigateToRuleDescriptionCommand(educationService.Object);

            var executeParam = new NavigateToRuleDescriptionCommandParam { FullRuleKey = "not a valid rule key" };

            var result = testSubject.CanExecute(executeParam);
            result.Should().BeFalse();

            educationService.VerifyNoOtherCalls();
        }

        [TestMethod]
        public void NavigateToRuleDescriptionCommand_PublicCtor_Execute_RuleDocumentationShown()
        {
            var educationService = new Mock<IEducation>();

            var testSubject = new NavigateToRuleDescriptionCommand(educationService.Object);

            var executeParam = new NavigateToRuleDescriptionCommandParam { FullRuleKey = "csharpsquid:S222" };

            testSubject.Execute(executeParam);

            educationService.Verify(x => x.ShowRuleHelp(It.IsAny<SonarCompositeRuleId>(), null), Times.Once);
            educationService.VerifyNoOtherCalls();

            var actualRuleId = (SonarCompositeRuleId)educationService.Invocations[0].Arguments[0];
            SonarCompositeRuleId.TryParse(executeParam.FullRuleKey, out var expectedId);

            actualRuleId.RepoKey.Should().Be(expectedId.RepoKey);
            actualRuleId.RuleKey.Should().Be(expectedId.RuleKey);
        }

        [TestMethod]
        public void NavigateToRuleDescriptionCommand_PublicCtor_Execute_IssueIdProvided_RuleDocumentationShownForIssue()
        {
            var issueId = Guid.NewGuid();
            var educationService = new Mock<IEducation>();

            var testSubject = new NavigateToRuleDescriptionCommand(educationService.Object);

            var executeParam = new NavigateToRuleDescriptionCommandParam { FullRuleKey = "csharp:S100", IssueId = issueId };

            testSubject.Execute(executeParam);

            educationService.Verify(x => x.ShowRuleHelp(It.IsAny<SonarCompositeRuleId>(), issueId), Times.Once);
            educationService.VerifyNoOtherCalls();
        }

        [TestMethod]
        public void NavigateToRuleDescriptionCommand_PublicCtor_Execute_WrongTypeParameter_DoesNotCrash()
        {
            var educationService = new Mock<IEducation>();

            var testSubject = new NavigateToRuleDescriptionCommand(educationService.Object);

            testSubject.Execute("wrong param");

            educationService.VerifyNoOtherCalls();
        }

        #endregion
    }
}
