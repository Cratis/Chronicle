// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Grpc.Core;

namespace Cratis.Chronicle.EventStoreSubscriptions.for_ImplicitSubscriptionContributions;

[PerFactSpecificationLifecycle]
public class when_contributing : given.contributions_over_a_gateway
{
    [Fact]
    async Task should_name_the_runtime_projection_owner_without_a_version()
    {
        Create().ProjectionOwner("inventory").ShouldEqual("app/projection/inventory");
        _gateway.Contribute(Arg.Any<string>(), Arg.Any<EventStoreSubscriptionDefinition>()).Returns(Answer(true));

        (await Create().TryContribute(Create().PassOwner, _definition)).ShouldBeTrue();

        await _gateway.Received(1).Contribute("app", _definition);
    }

    [Fact]
    async Task should_retry_once_when_contended_and_then_succeed()
    {
        _gateway.Contribute(Arg.Any<string>(), Arg.Any<EventStoreSubscriptionDefinition>()).Returns(Answer(false, ContributionRefusal.Contended), Answer(true));

        (await Create().TryContribute("app", _definition)).ShouldBeTrue();
    }

    [Fact]
    async Task should_refuse_when_still_contended_after_the_retry()
    {
        _gateway.Contribute(Arg.Any<string>(), Arg.Any<EventStoreSubscriptionDefinition>()).Returns(Answer(false, ContributionRefusal.Contended));

        var exception = await Assert.ThrowsAsync<ImplicitSubscriptionRefused>(() => Create().TryContribute("app", _definition));

        exception.Refusal.ShouldEqual(ContributionRefusal.Contended);
        await _gateway.Received(2).Contribute("app", _definition);
    }

    [Theory]
    [InlineData(ContributionRefusal.Constrained)]
    [InlineData(ContributionRefusal.IdentifierInUse)]
    [InlineData(ContributionRefusal.ConflictingPin)]
    public async Task should_refuse_without_falling_back_when_incompatible(ContributionRefusal refusal)
    {
        _gateway.Contribute(Arg.Any<string>(), Arg.Any<EventStoreSubscriptionDefinition>()).Returns(Answer(false, refusal));

        var exception = await Assert.ThrowsAsync<ImplicitSubscriptionRefused>(() => Create().TryContribute("app", _definition));

        exception.Refusal.ShouldEqual(refusal);
    }

    [Fact]
    async Task should_fall_back_when_the_cluster_cannot_take_contributions_yet()
    {
        _gateway.Contribute(Arg.Any<string>(), Arg.Any<EventStoreSubscriptionDefinition>()).Returns(Answer(false, ContributionRefusal.NotYetAvailable));

        (await Create().TryContribute("app", _definition)).ShouldBeFalse();
    }

    [Fact]
    async Task should_fall_back_when_the_kernel_answers_unimplemented()
    {
        _gateway.Contribute(Arg.Any<string>(), Arg.Any<EventStoreSubscriptionDefinition>()).Returns<Task<ContributionResult>>(_ => throw new RpcException(new Status(StatusCode.Unimplemented, "no")));

        (await Create().TryContribute("app", _definition)).ShouldBeFalse();
    }

    [Theory]
    [InlineData(false, "app")]
    [InlineData(true, "")]
    public async Task should_fall_back_without_calling_the_kernel_when_unsupported_or_unnamed(bool supported, string registrant)
    {
        _supported = supported;
        _registrant = registrant;

        (await Create().TryContribute("app", _definition)).ShouldBeFalse();

        await _gateway.DidNotReceiveWithAnyArgs().Contribute(default!, default!);
    }
}
