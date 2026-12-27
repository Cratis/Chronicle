// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Generations.Bindings;
using Cratis.Chronicle.Storage.MongoDB.Generations.Bindings;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_SinkCollections.when_ending_a_replay;

/// <summary>
/// Without a read model from before the replay there is nothing to put back, so the replay cannot be left until it is promoted.
/// </summary>
/// <param name="fixture">The <see cref="MongoDBFixture"/>.</param>
[Collection(MongoDBCollection.Name)]
public class and_there_was_no_read_model_and_the_last_rename_fails(MongoDBFixture fixture) : given.two_silos_sharing_a_database(fixture)
{
    const string RevertName = "things-revert";

    readonly IGenerationContainerClaims _claims = Substitute.For<IGenerationContainerClaims>();
    Exception? _error;
    Exception? _leavingOnTheSameSilo;
    Exception? _leavingOnTheOtherSilo;
    string? _afterEndingAgain;

    [Fact] public void should_fail() => _error.ShouldBeOfExactType<TimeoutException>();
    [Fact] public void should_refuse_leaving_the_replay_on_the_same_silo() => _leavingOnTheSameSilo.ShouldBeOfExactType<SinkCollectionOperationRefused>();
    [Fact] public void should_refuse_leaving_the_replay_on_the_other_silo() => _leavingOnTheOtherSilo.ShouldBeOfExactType<SinkCollectionOperationRefused>();
    [Fact] public void should_promote_the_replay_when_it_is_ended_again() => _afterEndingAgain.ShouldEqual("replayed");

    /// <inheritdoc/>
    protected override IGenerationContainerClaims? FirstSiloClaims => _claims;

    protected override async Task Establish()
    {
        _claims.For(Arg.Any<string>()).Returns([]);
        await Database.DropCollectionAsync(ContainerName);
        await FirstSilo.BeginReplay(ContextRevertingTo(RevertName));
        await Write(FirstSilo, "replayed");

        // With no read model to move aside, the first lookup of its claims is the one right before the replay takes its place.
        var lookups = 0;
        _claims.For(ContainerName).Returns(_ => ++lookups == 1
            ? Task.FromException<IReadOnlyCollection<GenerationContainerClaim>>(new TimeoutException())
            : Task.FromResult<IReadOnlyCollection<GenerationContainerClaim>>([]));

        _error = await Catch.Exception(() => FirstSilo.EndReplay(ContextRevertingTo(RevertName)));
        _leavingOnTheSameSilo = await Catch.Exception(FirstSilo.EnsureReadModelIsInPlace);
        _leavingOnTheOtherSilo = await Catch.Exception(SecondSilo.EnsureReadModelIsInPlace);

        await FirstSilo.EndReplay(ContextRevertingTo(RevertName));
        _afterEndingAgain = await VersionIn(ContainerName);
    }
}
