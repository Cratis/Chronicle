// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.MongoDB.Integration.Sinks.given;
using Cratis.Chronicle.Storage.Sinks;
using MongoDB.Bson;

namespace Cratis.Chronicle.MongoDB.Integration.Sinks.for_Sink.when_another_sink_ends_a_replay.given;

/// <summary>
/// Base for the specs where a replay promotes a container of another format while a converted write is waiting to be sent.
/// </summary>
/// <param name="fixture">The <see cref="ChronicleInProcessFixture"/> providing the MongoDB container.</param>
public abstract class an_overlapping_write(ChronicleInProcessFixture fixture) : Sinks.given.sinks_over_one_container(fixture)
{
    public Exception? Error;
    public IEnumerable<FailedPartition> Failures = [];
    public IEnumerable<BsonDocument> Documents = [];

    held_writes _writes;
    ISink _sink;

    protected abstract TimeOfDayFormat Before { get; }

    protected abstract TimeOfDayFormat After { get; }

    async Task Establish()
    {
        _sink = CreateSink(Before, inner => _writes = new held_writes(inner));
        await _sink.ApplyChanges(KeyOf("before"), ChangeAt(new(8, 0)), 1UL);
    }

    async Task Because()
    {
        var held = _writes.HoldNext();
        var write = Task.Run(async () => Failures = await _sink.ApplyChanges(KeyOf("overlapping"), ChangeAt(new(10, 0)), 20UL));
        await held.WaitAsync(TimeSpan.FromSeconds(30));
        await ReplayWith(CreateSink(After), "replayed", new(9, 0));
        _writes.Release();
        Error = await Catch.Exception(async () => await write);
        Documents = await DocumentsIn();
    }
}
