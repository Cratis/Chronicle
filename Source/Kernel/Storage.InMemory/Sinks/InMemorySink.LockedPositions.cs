// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Storage.InMemory.Sinks;

/// <content>
/// The applied positions of the <see cref="InMemorySink"/>, kept under the same lock as its documents.
/// </content>
public partial class InMemorySink
{
    sealed class LockedPositions(Dictionary<string, ulong> positions) : IAppliedPositions
    {
        public Task<EventSequenceNumber> Get(Key partition) =>
            Task.FromResult(positions.TryGetValue(IdFor(partition), out var applied) ? (EventSequenceNumber)applied : EventSequenceNumber.Unavailable);

        public Task Record(Key partition, EventSequenceNumber eventSequenceNumber)
        {
            var id = IdFor(partition);
            positions[id] = positions.TryGetValue(id, out var applied) ? Math.Max(applied, eventSequenceNumber.Value) : eventSequenceNumber.Value;
            return Task.CompletedTask;
        }

        static string IdFor(Key partition) => $"{partition}";
    }
}
