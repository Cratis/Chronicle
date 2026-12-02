// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;

namespace Cratis.Chronicle;

/// <summary>An immutable observation of local startup and existing projection traffic for a store.</summary>
/// <param name="State">The local startup state.</param>
/// <param name="PendingArtifacts">The kinds of registration work not yet completed in the current attempt. Empty outside registration.</param>
/// <param name="LastSuccessfulProjectionInteraction">UTC time of the last confirmed application or successful projection definition or state reply on this connection, or <see langword="null"/> if none.</param>
/// <param name="OldestOutstandingProjectionCallAge">Age of the oldest observed projection call still in flight at the time of the snapshot. Zero is a newly started call; <see langword="null"/> means none.</param>
/// <remarks>Neither successful registration nor a recent interaction establishes projection catch-up or current kernel health.</remarks>
public sealed record EventStoreStartupStatus(
    EventStoreStartupState State,
    IImmutableSet<RegistrationArtifactKind> PendingArtifacts,
    DateTimeOffset? LastSuccessfulProjectionInteraction,
    TimeSpan? OldestOutstandingProjectionCallAge);
