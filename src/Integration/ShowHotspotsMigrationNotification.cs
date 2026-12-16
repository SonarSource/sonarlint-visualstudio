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
using SonarLint.VisualStudio.Core;
using SonarLint.VisualStudio.Core.Notifications;
using SonarLint.VisualStudio.Integration.Resources;

namespace SonarLint.VisualStudio.Integration;

public interface IShowHotspotsMigrationNotification
{
    void ShowHotspotsMigrationMessage(string text, string docsUrl, string notificationId);
}

[Export(typeof(IShowHotspotsMigrationNotification))]
[PartCreationPolicy(CreationPolicy.Shared)]
[method: ImportingConstructor]
public sealed class ShowHotspotsMigrationNotification(
    INotificationService notificationService,
    IDoNotShowAgainNotificationAction doNotShowAgainNotificationAction,
    IBrowserService browserService) : IShowHotspotsMigrationNotification
{
    public void ShowHotspotsMigrationMessage(string text, string docsUrl, string notificationId)
    {
        var learnMoreAction = new NotificationAction(Strings.HotspotsMigrationNotification_LearnMoreAction, _ => browserService.Navigate(docsUrl), false);

        var notification = new Notification(
            id: notificationId,
            message: text,
            actions: [learnMoreAction, doNotShowAgainNotificationAction],
            closeOnSolutionClose: false);
        notificationService.ShowNotification(notification);
    }
}
