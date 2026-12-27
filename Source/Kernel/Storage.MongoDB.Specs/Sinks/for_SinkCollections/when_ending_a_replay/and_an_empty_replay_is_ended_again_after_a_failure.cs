// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Generations.Bindings;
using Cratis.Chronicle.Storage.MongoDB.Generations.Bindings;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_SinkCollections.when_ending_a_replay;

/// <summary>
/// An empty replay is claimed before it is dropped. When dropping it fails, ending it again must not put the empty collection in place.
/// </summary>
/// <param name="fixture">The <see cref="MongoDBFixture"/>.</param>
[Collection(MongoDBCollection.Name)]
public class and_an_empty_replay_is_ended_again_after_a_failure(MongoDBFixture fixture) : given.two_silos_sharing_a_database(fixture)
{
    const string RevertName = "things-revert";

    readonly IGenerationContainerClaims _claims = Substitute.For<IGenerationContainerClaims>();
    Exception? _error;
    string? _readModel;
    IReadOnlyList<string> _collections = [];

    [Fact] public void should_fail_the_first_time() => _error.ShouldBeOfExactType<TimeoutException>();
    [Fact] public void should_keep_the_read_model() => _readModel.ShouldEqual("before");
    [Fact] public void should_leave_nothing_of_the_replay_behind() => _collections.ShouldContainOnly(ContainerName);

    /// <inheritdoc/>
    protected override IGenerationContainerClaims? FirstSiloClaims => _claims;

    protected override async Task Establish()
    {
        _claims.For(Arg.Any<string>()).Returns([]);
        await FirstSilo.BeginReplay(ContextRevertingTo(RevertName));
        await Database.CreateCollectionAsync(ReplayName);

        // The claims of the promoting collection are looked up when the replay is claimed and again right before it is dropped.
        var lookups = 0;
        _claims.For(PromotingName).Returns(_ => ++lookups == 2
            ? Task.FromException<IReadOnlyCollection<GenerationContainerClaim>>(new TimeoutException())
            : Task.FromResult<IReadOnlyCollection<GenerationContainerClaim>>([]));

        _error = await Catch.Exception(() => FirstSilo.EndReplay(ContextRevertingTo(RevertName)));
        await FirstSilo.EndReplay(ContextRevertingTo(RevertName));
        _readModel = await VersionIn(ContainerName);
        _collections = await CollectionNames();
    }
}
