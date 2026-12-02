// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle;

/// <summary>A kind of work performed during startup registration.</summary>
public enum RegistrationArtifactKind
{
    /// <summary>Event type registration.</summary>
    EventType = 0,

    /// <summary>Event source registration.</summary>
    EventSource = 1,

    /// <summary>Read model registration.</summary>
    ReadModel = 2,

    /// <summary>Constraint registration.</summary>
    Constraint = 3,

    /// <summary>Projection registration.</summary>
    Projection = 4,

    /// <summary>Reactor registration.</summary>
    Reactor = 5,

    /// <summary>Reducer registration.</summary>
    Reducer = 6,

    /// <summary>Occurrence registration.</summary>
    Occurrence = 7,

    /// <summary>External event store subscription registration.</summary>
    ExternalSubscription = 8,

    /// <summary>Seed data registration.</summary>
    SeedData = 9
}
