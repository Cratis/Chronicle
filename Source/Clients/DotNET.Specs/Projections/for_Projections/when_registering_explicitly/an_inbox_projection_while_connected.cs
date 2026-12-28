// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.EventSequences;

namespace Cratis.Chronicle.Projections.for_Projections.when_registering_explicitly;

public class an_inbox_projection_while_connected : given.projections_for_explicit_registration
{
    const string SourceStore = "other";
    static readonly EventSequenceId _inbox = $"{EventSequenceId.InboxPrefix}{SourceStore}";

    void Establish() => _lifecycle.IsConnected.Returns(true);

    Task Because() => _projections.Register<Inventory>(projection => projection.FromEventSequence(_inbox).From<ItemAdded>(), "inbox-inventory");

    [Fact] void should_request_a_subscription_to_the_source_store() => _ensureExternalSubscription.Received(1)(SourceStore, Arg.Any<string>());
    [Fact] void should_use_the_inbox_for_the_read_model() => ((IKnowProjectionEventSequences)_projections).GetEventSequenceIdForModel(typeof(Inventory)).ShouldEqual(_inbox);
}
