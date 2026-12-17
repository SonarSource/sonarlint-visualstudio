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
using SonarLint.VisualStudio.Core.ConfigurationScope;

namespace SonarLint.VisualStudio.ConnectedMode.Hotspots;

[Export(typeof(IHotspotsAvailabilityStore))]
[PartCreationPolicy(CreationPolicy.Shared)]
internal sealed class HotspotsAvailabilityStore : IHotspotsAvailabilityStore, IDisposable
{
    private readonly IActiveConfigScopeTracker activeConfigScopeTracker;
    private readonly object lockObject = new();
    private Availability availability = new(null, true);

    [ImportingConstructor]
    public HotspotsAvailabilityStore(IActiveConfigScopeTracker activeConfigScopeTracker)
    {
        this.activeConfigScopeTracker = activeConfigScopeTracker;
        activeConfigScopeTracker.CurrentConfigurationScopeChanged += OnCurrentConfigurationScopeChanged;
    }

    public bool AreAvailable => Volatile.Read(ref availability).Available;

    public bool IsAvailable(string configurationScopeId)
    {
        var current = Volatile.Read(ref availability);
        return current.ConfigurationScopeId != configurationScopeId || current.Available;
    }

    public bool TryUpdate(string configurationScopeId, bool areAvailable)
    {
        bool changed;
        lock (lockObject)
        {
            if (configurationScopeId is null || activeConfigScopeTracker.Current?.Id != configurationScopeId)
            {
                return false;
            }

            changed = availability.Available != areAvailable;
            Volatile.Write(ref availability, new Availability(configurationScopeId, areAvailable));
        }

        if (changed)
        {
            AvailabilityChanged?.Invoke(this, EventArgs.Empty);
        }
        return true;
    }

    public event EventHandler? AvailabilityChanged;

    public void Dispose() =>
        activeConfigScopeTracker.CurrentConfigurationScopeChanged -= OnCurrentConfigurationScopeChanged;

    // What SLCore said about a scope that is gone does not apply to the next one. The scope is compared under the lock,
    // so a value SLCore sent for the new scope before this ran is kept.
    private void OnCurrentConfigurationScopeChanged(object? sender, ConfigurationScopeChangedEventArgs e)
    {
        if (!e.DefinitionChanged)
        {
            return;
        }

        bool changed;
        lock (lockObject)
        {
            var currentId = activeConfigScopeTracker.Current?.Id;
            if (availability.ConfigurationScopeId == currentId)
            {
                return;
            }

            changed = !availability.Available;
            Volatile.Write(ref availability, new Availability(currentId, true));
        }

        if (changed)
        {
            AvailabilityChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private sealed record Availability(string? ConfigurationScopeId, bool Available);
}
