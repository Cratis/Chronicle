// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Events;
using Cratis.Chronicle.Reactors;

namespace Cratis.Chronicle.Integration.for_Observers.when_a_delivery_outlasts_the_subscriber_timeout;

[DependencyInjection.IgnoreConvention]
[Reactor(Id)]
public class WorkReactor(DeliveryGate gate) : IReactor
{
    public const string Id = "work-reactor";

    public Task Requested(WorkRequested @event, EventContext context) => gate.Enter();
}
