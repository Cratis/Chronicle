// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts;
using Cratis.Chronicle.Contracts.Commands;
using Cratis.Chronicle.Contracts.Observation.EventStoreSubscriptions;
using Cratis.Chronicle.Contracts.Projections;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.EventStoreSubscriptions;

namespace Cratis.Chronicle.Projections.for_Projections.given;

public abstract class a_failing_inbox_projection_registration : projections_for_explicit_registration
{
    const string SourceStore = "other";
    static readonly EventSequenceId _inbox = $"{EventSequenceId.InboxPrefix}{SourceStore}";
    protected readonly InvalidOperationException _registrationFailure = new("rejected");
    protected Exception _error;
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

    protected void RespondToWithdrawal(ContributeToEventStoreSubscriptionResponse first, params ContributeToEventStoreSubscriptionResponse[] later) =>
        _contributions.WithdrawEventStoreSubscriptionContribution(Arg.Any<WithdrawEventStoreSubscriptionContributionRequest>())
            .Returns(Success(first), later.Select(Success).ToArray());

    protected async Task CaptureRegistrationError() =>
        _error = await Catch.Exception(() => _projections.Register<Inventory>(projection => projection.FromEventSequence(_inbox).From<ItemAdded>(), "inbox-inventory"));

    protected Task VerifyWithdrawalAttempts(int attempts) =>
        _contributions.Received(attempts).WithdrawEventStoreSubscriptionContribution(Arg.Is<WithdrawEventStoreSubscriptionContributionRequest>(request => request.EventStore == SourceStore));

    static CommandResult<ContributeToEventStoreSubscriptionResponse> Success(ContributeToEventStoreSubscriptionResponse response) =>
        CommandResult<ContributeToEventStoreSubscriptionResponse>.Success(Guid.NewGuid(), response);
}
