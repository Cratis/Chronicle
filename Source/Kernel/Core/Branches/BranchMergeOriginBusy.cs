// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;

namespace Cratis.Chronicle.Branches;

/// <summary>The exception thrown when another merge holds an origin event source.</summary>
/// <param name="scope">The branch scope being merged.</param>
/// <param name="sequence">The origin sequence.</param>
/// <param name="sources">The event sources held by another merge.</param>
public class BranchMergeOriginBusy(BranchScope scope, EventSequenceId sequence, IReadOnlyCollection<EventSourceId> sources)
    : Exception($"Merging '{scope}' into '{sequence}' was refused because another merge holds event sources: {string.Join(", ", sources)}. Nothing was merged.");
