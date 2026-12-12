// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;

namespace Cratis.Chronicle.Branches;

/// <summary>
/// Represents an event source that both the origin and the rehearsal or branch changed since the rehearsal or branch last saw it.
/// </summary>
/// <param name="EventSequenceId">The <see cref="EventSequenceId"/> the conflict is in.</param>
/// <param name="EventSourceId">The <see cref="EventSourceId"/> that conflicts.</param>
public record BranchMergeConflict(EventSequenceId EventSequenceId, EventSourceId EventSourceId);
