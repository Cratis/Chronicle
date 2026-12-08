// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.EventSequences;

namespace Cratis.Chronicle.Patches;

/// <summary>
/// Describes a constraint reindex that could not be started by a patch.
/// </summary>
/// <param name="EventStore">The event store whose constraints are being reindexed.</param>
/// <param name="Namespace">The event store namespace whose constraints are being reindexed.</param>
/// <param name="EventSequenceId">The event sequence to reindex.</param>
/// <param name="Error">The reason the job could not be started.</param>
public record ConstraintReindexRefusal(EventStoreName EventStore, EventStoreNamespaceName Namespace, EventSequenceId EventSequenceId, StartJobError Error);
