// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Imports.for_ImportCommitWork.when_running;

public class and_it_is_stopped_while_the_commit_is_held : given.an_import_being_committed
{
    readonly CancellationTokenSource _stop = new();
    DirectoryInfo _gateDirectory;
    Exception? _error;

    void Establish()
    {
        _gateDirectory = Directory.CreateTempSubdirectory("chronicle-import-gate-");
        File.WriteAllText(Path.Combine(_gateDirectory.FullName, "hold"), string.Empty);
        _work = new(_key, _import, _storage, _ => _sequence, 1000, 3, retryDelay: _ => TimeSpan.Zero)
        {
            AfterChunk = async (_, token) =>
            {
                var hold = ImportCommitGate.WhileHeld(_gateDirectory.FullName, token);
                await _stop.CancelAsync();
                await hold.WaitAsync(TimeSpan.FromSeconds(5));
            }
        };
    }

    async Task Because() => _error = await Catch.Exception(() => _work.Run(_stop.Token));

    void Destroy()
    {
        _stop.Dispose();
        _gateDirectory.Delete(recursive: true);
    }

    [Fact] void should_propagate_cancellation() => Assert.IsType<OperationCanceledException>(_error, exactMatch: false);
    [Fact] void should_leave_the_next_chunk_uncommitted() => _committedChunks.ShouldEqual([0]);
    [Fact] async Task should_not_fail_the_import() => await _import.DidNotReceive().Fail(Arg.Any<string>());
}
