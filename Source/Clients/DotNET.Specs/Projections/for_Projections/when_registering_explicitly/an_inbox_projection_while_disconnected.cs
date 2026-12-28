// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.EventSequences;

namespace Cratis.Chronicle.Projections.for_Projections.when_registering_explicitly;

public class an_inbox_projection_while_disconnected : given.projections_for_explicit_registration
{
    Task Because() => _projections.Register<Inventory>(projection => projection.FromEventSequence($"{EventSequenceId.InboxPrefix}other").From<ItemAdded>());

    [Fact] void should_not_request_an_external_subscription() => _ensureExternalSubscription.DidNotReceive()(Arg.Any<string>(), Arg.Any<string>());
}
