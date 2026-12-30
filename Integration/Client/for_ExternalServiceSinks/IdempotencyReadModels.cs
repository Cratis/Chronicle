// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#pragma warning disable SA1402, SA1649

using Cratis.Chronicle.Events;
using Cratis.Chronicle.Projections.ModelBound;
using Cratis.Chronicle.Reducers;
using Cratis.Chronicle.Sinks;

namespace Cratis.Chronicle.Integration.for_ExternalServiceSinks;

/// <summary>
/// A projected read model stored through an upsert that is not idempotent, with replay stated as allowed.
/// </summary>
/// <param name="Name">The name of the customer.</param>
/// <param name="Age">The age of the customer.</param>
[ExternalServiceSink(CustomersService.Name, customers_context.NonIdempotentOperation, Read = "Get", Replay = ExternalServiceReplay.Allowed)]
[FromEvent<CustomerRegistered>]
public record AllowedOverNonIdempotentProjection(string Name, int Age);

/// <summary>
/// A reduced read model stored through an upsert that is not idempotent, with replay stated as allowed.
/// </summary>
/// <param name="Name">The name of the customer.</param>
/// <param name="Age">The age of the customer.</param>
[ExternalServiceSink(CustomersService.Name, customers_context.NonIdempotentOperation, Read = "Get", Replay = ExternalServiceReplay.Allowed)]
public record AllowedOverNonIdempotentState(string Name, int Age);

/// <summary>
/// Reduces the customer state stored through an upsert that is not idempotent, with replay stated as allowed.
/// </summary>
public class AllowedOverNonIdempotentReducer : IReducerFor<AllowedOverNonIdempotentState>
{
    public AllowedOverNonIdempotentState OnCustomerRegistered(CustomerRegistered @event, AllowedOverNonIdempotentState? current, EventContext context) => new(@event.Name, @event.Age);
}

/// <summary>
/// A projected read model stored through an upsert that is not idempotent, with replay not stated.
/// </summary>
/// <param name="Name">The name of the customer.</param>
/// <param name="Age">The age of the customer.</param>
[ExternalServiceSink(CustomersService.Name, customers_context.NonIdempotentOperation, Read = "Get")]
[FromEvent<CustomerRegistered>]
public record DerivedOverNonIdempotentProjection(string Name, int Age);

/// <summary>
/// A reduced read model stored through an upsert that is not idempotent, with replay not stated.
/// </summary>
/// <param name="Name">The name of the customer.</param>
/// <param name="Age">The age of the customer.</param>
[ExternalServiceSink(CustomersService.Name, customers_context.NonIdempotentOperation, Read = "Get")]
public record DerivedOverNonIdempotentState(string Name, int Age);

/// <summary>
/// Reduces the customer state stored through an upsert that is not idempotent, with replay not stated.
/// </summary>
public class DerivedOverNonIdempotentReducer : IReducerFor<DerivedOverNonIdempotentState>
{
    public DerivedOverNonIdempotentState OnCustomerRegistered(CustomerRegistered @event, DerivedOverNonIdempotentState? current, EventContext context) => new(@event.Name, @event.Age);
}

/// <summary>
/// A projected read model stored through an upsert declared idempotent, with replay stated as allowed.
/// </summary>
/// <param name="Name">The name of the customer.</param>
/// <param name="Age">The age of the customer.</param>
[ExternalServiceSink(CustomersService.Name, customers_context.IdempotentOperation, Read = "Get", Replay = ExternalServiceReplay.Allowed)]
[FromEvent<CustomerRegistered>]
public record AllowedOverIdempotentProjection(string Name, int Age);

/// <summary>
/// A reduced read model stored through an upsert declared idempotent, with replay stated as allowed.
/// </summary>
/// <param name="Name">The name of the customer.</param>
/// <param name="Age">The age of the customer.</param>
[ExternalServiceSink(CustomersService.Name, customers_context.IdempotentOperation, Read = "Get", Replay = ExternalServiceReplay.Allowed)]
public record AllowedOverIdempotentState(string Name, int Age);

/// <summary>
/// Reduces the customer state stored through an upsert declared idempotent, with replay stated as allowed.
/// </summary>
public class AllowedOverIdempotentReducer : IReducerFor<AllowedOverIdempotentState>
{
    public AllowedOverIdempotentState OnCustomerRegistered(CustomerRegistered @event, AllowedOverIdempotentState? current, EventContext context) => new(@event.Name, @event.Age);
}
