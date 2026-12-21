// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Projections;
using Cratis.Chronicle.EventSequences;

namespace Cratis.Chronicle.Projections.for_Projections.when_registering_explicitly;

public class an_inbox_projection_whose_registration_fails : given.projections_for_explicit_registration
{
    const string SourceStore = "other";
    static readonly EventSequenceId _inbox = $"{EventSequenceId.InboxPrefix}{SourceStore}";

    Exception _exception;

    void Establish()
    {
        _lifecycle.IsConnected.Returns(true);
        _projectionsService
            .When(_ => _.Register(Arg.Any<RegisterRequest>(), Arg.Any<ProtoBuf.Grpc.CallContext>()))
            .Do(_ => throw new InvalidOperationException("rejected"));
    }

    async Task Because()
    {
        try
        {
            await _projections.Register<Inventory>(projection => projection.FromEventSequence(_inbox).From<ItemAdded>(), "inbox-inventory");
        }
        catch (Exception ex)
        {
            _exception = ex;
        }
    }

    [Fact] void should_surface_the_failure() => _exception.ShouldBeOfExactType<InvalidOperationException>();
    [Fact] void should_withdraw_what_the_projection_contributed() => _withdrawExternalSubscription.Received(1)(SourceStore, Arg.Any<string>());
}
