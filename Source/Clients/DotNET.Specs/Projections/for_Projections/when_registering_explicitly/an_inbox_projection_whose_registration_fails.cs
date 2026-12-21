// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts;
using Cratis.Chronicle.Contracts.Commands;
using Cratis.Chronicle.Contracts.Observation.EventStoreSubscriptions;
using Cratis.Chronicle.Contracts.Projections;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.EventStoreSubscriptions;

namespace Cratis.Chronicle.Projections.for_Projections.when_registering_explicitly;

[PerFactSpecificationLifecycle]
public class an_inbox_projection_whose_registration_fails : given.projections_for_explicit_registration
{
    const string SourceStore = "other";
    static readonly EventSequenceId _inbox = $"{EventSequenceId.InboxPrefix}{SourceStore}";
    readonly InvalidOperationException _registrationFailure = new("rejected");
    IEventStoreSubscriptionContributions _contributions;

    void Establish()
    {
        _lifecycle.IsConnected.Returns(true);
        _projectionsService
            .When(_ => _.Register(Arg.Any<RegisterRequest>(), Arg.Any<ProtoBuf.Grpc.CallContext>()))
            .Do(_ => throw _registrationFailure);

        var accessor = (IChronicleServicesAccessor)_eventStore.Connection;
        _contributions = Substitute.For<IEventStoreSubscriptionContributions>();
        accessor.Services.EventStoreSubscriptionContributions.Returns(_contributions);
        var gateway = new ContributionGateway(accessor, _eventStore.Name.Value);
        var contributions = new ImplicitSubscriptionContributions(gateway, () => true, "application");
        _projections.ExternalEventStoreSubscriptionWithdrawn = (source, owner) => contributions.Withdraw(owner, source);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_retry_withdrawal_and_surface_any_cleanup_failure_alongside_registration_failure(bool accepted_on_retry)
    {
        var refused = CommandResult<ContributeToEventStoreSubscriptionResponse>.Success(Guid.NewGuid(), new()
        {
            Refusal = EventStoreSubscriptionContributionRefusal.Contended
        });
        var accepted = CommandResult<ContributeToEventStoreSubscriptionResponse>.Success(Guid.NewGuid(), new() { Accepted = true });
        _contributions.WithdrawEventStoreSubscriptionContribution(Arg.Any<WithdrawEventStoreSubscriptionContributionRequest>())
            .Returns(refused, accepted_on_retry ? accepted : refused);

        var error = await Catch.Exception(() => _projections.Register<Inventory>(projection => projection.FromEventSequence(_inbox).From<ItemAdded>(), "inbox-inventory"));

        await _contributions.Received(2).WithdrawEventStoreSubscriptionContribution(Arg.Is<WithdrawEventStoreSubscriptionContributionRequest>(request => request.EventStore == SourceStore));
        if (accepted_on_retry)
        {
            error.ShouldEqual(_registrationFailure);
        }
        else
        {
            var failures = ((AggregateException)error).InnerExceptions;
            failures[0].ShouldEqual(_registrationFailure);
            ((ImplicitSubscriptionRefused)failures[1]).Refusal.ShouldEqual(ContributionRefusal.Contended);
        }
    }
}
