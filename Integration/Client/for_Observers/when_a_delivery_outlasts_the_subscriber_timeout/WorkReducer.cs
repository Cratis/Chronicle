// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Events;
using Cratis.Chronicle.Reducers;

namespace Cratis.Chronicle.Integration.for_Observers.when_a_delivery_outlasts_the_subscriber_timeout;

[DependencyInjection.IgnoreConvention]
[Reducer(Id)]
public class WorkReducer(DeliveryGate gate) : IReducerFor<Work>
{
    public const string Id = "work-reducer";

    public async Task<Work?> Requested(WorkRequested @event, Work? current, EventContext context)
    {
        await gate.Enter();
        return new(@event.Name);
    }
}
