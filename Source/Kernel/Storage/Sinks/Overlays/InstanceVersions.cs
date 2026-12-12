// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using System.Globalization;
using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Storage.Sinks.Overlays;

/// <summary>
/// Reads which version of a read model instance a sink returned: the event that last updated it.
/// </summary>
/// <remarks>
/// Sinks that keep the sequence number of the event that last updated an instance with the instance return it in
/// <see cref="WellKnownProperties.LastHandledEventSequenceNumber"/>. Sinks that keep it elsewhere return no version, and
/// every check here then leaves the instance alone.
/// </remarks>
public static class InstanceVersions
{
    /// <summary>
    /// Get the sequence number of the event that last updated an instance, when the sink returned it.
    /// </summary>
    /// <param name="instance">The instance.</param>
    /// <returns>The <see cref="EventSequenceNumber"/>, or null when it is not known.</returns>
    public static EventSequenceNumber? LastUpdated(ExpandoObject? instance)
    {
        if (instance is null || !((IDictionary<string, object?>)instance).TryGetValue(WellKnownProperties.LastHandledEventSequenceNumber, out var value))
        {
            return null;
        }

        return value switch
        {
            EventSequenceNumber eventSequenceNumber => eventSequenceNumber,
            ulong unsigned => new EventSequenceNumber(unsigned),
            long signed when signed >= 0 => new EventSequenceNumber((ulong)signed),
            int signed when signed >= 0 => new EventSequenceNumber((ulong)signed),
            decimal or double when Convert.ToDecimal(value, CultureInfo.InvariantCulture) >= 0 => new EventSequenceNumber(Convert.ToUInt64(value, CultureInfo.InvariantCulture)),
            _ => null
        };
    }

    /// <summary>
    /// Check whether an instance was last updated after a fork point, so a branch forked there must not see it.
    /// </summary>
    /// <param name="instance">The instance as the origin has it.</param>
    /// <param name="forkPoint">The fork point of the branch.</param>
    /// <returns>True when the instance is known to be newer than the fork point.</returns>
    public static bool IsNewerThan(ExpandoObject? instance, EventSequenceNumber forkPoint) =>
        LastUpdated(instance) is { IsActualValue: true } lastUpdated &&
        (!forkPoint.IsActualValue || lastUpdated.Value > forkPoint.Value);
}
