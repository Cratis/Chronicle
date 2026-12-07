// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Registrations;

/// <summary>
/// The stages a registration of all artifacts sends to the kernel, each retried on its own.
/// </summary>
internal enum RegistrationStage
{
    /// <summary>Ensuring the event store exists.</summary>
    EventStore = 0,

    /// <summary>Event types.</summary>
    EventTypes = 1,

    /// <summary>Event sources.</summary>
    EventSources = 2,

    /// <summary>Read models.</summary>
    ReadModels = 3,

    /// <summary>Constraints.</summary>
    Constraints = 4,

    /// <summary>Reactors.</summary>
    Reactors = 5,

    /// <summary>Reducers.</summary>
    Reducers = 6,

    /// <summary>Occurrences.</summary>
    Occurrences = 7,

    /// <summary>Projections.</summary>
    Projections = 8,

    /// <summary>Subscriptions to external event stores.</summary>
    ExternalSubscriptions = 9,

    /// <summary>Seed data.</summary>
    Seeding = 10
}
