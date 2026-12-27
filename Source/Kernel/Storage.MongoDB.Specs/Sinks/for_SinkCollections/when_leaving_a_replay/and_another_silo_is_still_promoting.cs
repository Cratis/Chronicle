// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Generations.Bindings;
using Cratis.Chronicle.Storage.MongoDB.Generations.Bindings;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_SinkCollections.when_leaving_a_replay;

/// <summary>
/// A replay cannot be left while another silo can still put its result in place: that would replace what the released observer has written by then.
/// </summary>
/// <param name="fixture">The <see cref="MongoDBFixture"/>.</param>
[Collection(MongoDBCollection.Name)]
public class and_another_silo_is_still_promoting(MongoDBFixture fixture) : given.two_silos_sharing_a_database(fixture)
{
    const string RevertName = "things-revert";

    // Every silo names its own revert collection.
    const string SecondRevertName = "things-revert-second";

    readonly IGenerationContainerClaims _claims = Substitute.For<IGenerationContainerClaims>();
    readonly TaskCompletionSource _claimed = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource<IReadOnlyCollection<GenerationContainerClaim>> _promotion = new(TaskCreationOptions.RunContinuationsAsynchronously);
    Exception? _error;
    Exception? _errorWhenHandedBack;

    [Fact] public void should_refuse() => _error.ShouldBeOfExactType<SinkCollectionOperationRefused>();
    [Fact] public void should_allow_it_once_the_replay_is_handed_back() => _errorWhenHandedBack.ShouldBeNull();

    /// <inheritdoc/>
    protected override IGenerationContainerClaims? FirstSiloClaims => _claims;

    protected override async Task Establish()
    {
        _claims.For(Arg.Any<string>()).Returns([]);
        await FirstSilo.BeginReplay(ContextRevertingTo(RevertName));
        await SecondSilo.ResumeReplay(ContextRevertingTo(SecondRevertName));
        await Write(FirstSilo, "replayed");

        // Looked up right before the read model is moved aside, when the replay has already been claimed.
        _claims.For(ContainerName).Returns(_ =>
        {
            _claimed.TrySetResult();
            return _promotion.Task;
        });

        var first = Catch.Exception(() => FirstSilo.EndReplay(ContextRevertingTo(RevertName)));
        await _claimed.Task;
        _error = await Catch.Exception(SecondSilo.EnsureReadModelIsInPlace);
        _promotion.SetException(new TimeoutException());
        await first;
        _errorWhenHandedBack = await Catch.Exception(SecondSilo.EnsureReadModelIsInPlace);
    }
}
