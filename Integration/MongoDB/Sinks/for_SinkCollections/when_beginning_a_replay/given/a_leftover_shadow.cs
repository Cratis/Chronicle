// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Storage.MongoDB.Sinks;
using MongoDB.Bson;

namespace Cratis.Chronicle.MongoDB.Integration.Sinks.for_SinkCollections.when_beginning_a_replay.given;

/// <summary>
/// Base for the specs where a replay begins over a shadow container left behind in another format.
/// </summary>
/// <param name="fixture">The <see cref="ChronicleInProcessFixture"/> providing the MongoDB container.</param>
public abstract class a_leftover_shadow(ChronicleInProcessFixture fixture) : Sinks.given.sinks_over_one_container(fixture)
{
    public bool ShadowRefusesOthers;
    public IEnumerable<BsonDocument> Documents = [];

    protected string ShadowName => SinkCollectionNames.For(ContainerName).Replay;

    protected abstract TimeOfDayFormat Requested { get; }

    protected abstract Task CreateLeftoverShadow();

    async Task Establish() => await CreateLeftoverShadow();

    async Task Because()
    {
        var sink = CreateSink(Requested);
        await sink.BeginReplay(_replay);
        await sink.ApplyChanges(KeyOf("replayed"), ChangeAt(new(9, 0)), 10UL);
        await sink.FlushBulk();
        ShadowRefusesOthers = await RefusesWritesFromOthers(ShadowName);
        Documents = await DocumentsIn(ShadowName);
    }
}
