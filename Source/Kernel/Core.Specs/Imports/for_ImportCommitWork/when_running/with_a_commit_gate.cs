// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Imports.for_ImportCommitWork.when_running;

public class with_a_commit_gate : given.an_import_being_committed
{
    readonly List<(int Chunk, int Checkpoint, int Appends)> _holds = [];

    void Establish() => _work = new(_key, _import, _storage, _ => _sequence, 1000, 3, retryDelay: _ => TimeSpan.Zero)
    {
        AfterChunk = (chunk, _) =>
        {
            _holds.Add((chunk, _record.LastCommittedChunk, _committedFrom.Count));
            return Task.CompletedTask;
        }
    };

    async Task Because() => await _work.Run(CancellationToken.None);

    [Fact] void should_only_pause_between_checkpointed_chunks() => _holds.ShouldEqual([(0, 0, 1)]);
    [Fact] void should_commit_all_chunks() => _committedChunks.ShouldEqual([0, 1]);
}
