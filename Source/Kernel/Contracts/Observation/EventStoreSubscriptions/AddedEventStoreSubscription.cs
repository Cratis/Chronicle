// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Contracts.Observation.EventStoreSubscriptions;

/// <summary>
/// Reports the commit revision and readiness of a registration.
/// </summary>
[ProtoContract]
public class AddedEventStoreSubscription
{
    /// <summary>
    /// Gets or sets the subscription identifier.
    /// </summary>
    [ProtoMember(1)]
    public string Identifier { get; set; }

    /// <summary>
    /// Gets or sets the revision of the registration this call appended, or null when no registration was appended or it is no longer intact.
    /// </summary>
    [ProtoMember(2)]
    public EventStoreSubscriptionRevision? Revision { get; set; }

    /// <summary>
    /// Gets or sets whether the registration was ready within the configured wait.
    /// </summary>
    [ProtoMember(3)]
    public bool Ready { get; set; }
}
