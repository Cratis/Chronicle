// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation;

/// <summary>
/// The exception that is thrown when the quarantine of a partition can not be cleared because only a replay handles the events it is missing.
/// </summary>
/// <param name="partition">The partition that has to be replayed.</param>
/// <param name="observer">The observer the partition belongs to.</param>
/// <param name="type">The type of the observer.</param>
/// <param name="isReplayable">Whether the observer can be replayed.</param>
public class PartitionHasToBeReplayed(Key partition, ObserverKey observer, ObserverType type, bool isReplayable)
    : Exception($"The quarantine of partition '{partition}' on observer '{observer}' was not cleared, because its catch-up or replay stopped partway and a retry would not handle the missing events. {WayOut(type, isReplayable)}")
{
    static string WayOut(ObserverType type, bool isReplayable) => (isReplayable, type) switch
    {
        (false, _) => "This observer can not be replayed. The only way out is to clear all its failed partitions, which discards every failure recorded for the observer, in all partitions, and leaves the missing events unhandled.",
        (_, ObserverType.Reducer) => "Replay the partition. If it stays failed, its read model could not be rebuilt on its own, so replay the whole observer instead.",
        (_, ObserverType.Projection) => "Replay the whole observer instead, because replaying one partition does not rebuild its read model.",
        _ => "Replay the partition instead."
    };
}
