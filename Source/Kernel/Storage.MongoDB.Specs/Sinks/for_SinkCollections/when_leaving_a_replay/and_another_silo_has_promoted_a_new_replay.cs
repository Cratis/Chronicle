// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Generations.Bindings;
using Cratis.Chronicle.Storage.MongoDB.Generations.Bindings;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_SinkCollections.when_leaving_a_replay;

/// <summary>
/// A silo remembers the read model it could not put back only until a new replay is promoted, also when another silo does that.
/// </summary>
/// <param name="fixture">The <see cref="MongoDBFixture"/>.</param>
[Collection(MongoDBCollection.Name)]
public class and_another_silo_has_promoted_a_new_replay(MongoDBFixture fixture) : given.two_silos_sharing_a_database(fixture)
{
    readonly IGenerationContainerClaims _claims = Substitute.For<IGenerationContainerClaims>();
    Exception? _whileItIsMissing;
    Exception? _afterTheNewReplay;
    string? _readModel;

    [Fact] public void should_refuse_while_the_read_model_is_missing() => _whileItIsMissing.ShouldBeOfExactType<SinkCollectionOperationRefused>();
    [Fact] public void should_allow_it_after_the_new_replay() => _afterTheNewReplay.ShouldBeNull();
    [Fact] public void should_have_the_new_read_model_in_place() => _readModel.ShouldEqual("replayed-again");

    /// <inheritdoc/>
    protected override IGenerationContainerClaims? FirstSiloClaims => _claims;

    protected override async Task Establish()
    {
        _claims.For(Arg.Any<string>()).Returns([]);
        await FirstSilo.BeginReplay(ContextRevertingTo("things-revert"));
        await Write(FirstSilo, "replayed");

        // Moving the read model aside succeeds; putting anything in its place fails from then on.
        var lookups = 0;
        _claims.For(ContainerName).Returns(_ => ++lookups > 1
            ? Task.FromException<IReadOnlyCollection<GenerationContainerClaim>>(new TimeoutException())
            : Task.FromResult<IReadOnlyCollection<GenerationContainerClaim>>([]));
        await Catch.Exception(() => FirstSilo.EndReplay(ContextRevertingTo("things-revert")));
        _whileItIsMissing = await Catch.Exception(FirstSilo.EnsureReadModelIsInPlace);

        await FirstSilo.BeginReplay(ContextRevertingTo("things-revert-first"));
        await SecondSilo.BeginReplay(ContextRevertingTo("things-revert-second"));
        await Write(SecondSilo, "replayed-again");
        await SecondSilo.EndReplay(ContextRevertingTo("things-revert-second"));
        await FirstSilo.EndReplay(ContextRevertingTo("things-revert-first"));
        _afterTheNewReplay = await Catch.Exception(FirstSilo.EnsureReadModelIsInPlace);
        _readModel = await VersionIn(ContainerName);
    }
}
