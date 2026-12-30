// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#pragma warning disable SA1402, SA1649

using Cratis.Chronicle.Compliance.GDPR;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.Projections.ModelBound;
using Cratis.Chronicle.Reducers;
using Cratis.Chronicle.Sinks;

namespace Cratis.Chronicle.Integration.for_ExternalServiceSinks;

[EventType]
public record CustomerRegistered(string Name, int Age);

[EventType]
public record CustomerRenamed(string Name);

[EventType]
public record CustomerRemoved;

/// <summary>
/// A projected read model stored in the customers service.
/// </summary>
/// <param name="Name">The name of the customer.</param>
/// <param name="Age">The age of the customer.</param>
[ExternalServiceSink(CustomersService.Name, "Put", Remove = "Delete", Read = "Get")]
[FromEvent<CustomerRegistered>]
[RemovedWith<CustomerRemoved>]
public record CustomerProjection(
    [property: SetFrom<CustomerRenamed>]
    string Name,
    int Age);

/// <summary>
/// A reduced read model stored in the customers service.
/// </summary>
/// <param name="Name">The name of the customer.</param>
/// <param name="Age">The age of the customer.</param>
[ExternalServiceSink(CustomersService.Name, "Put", Remove = "Delete", Read = "Get")]
public record CustomerState(string Name, int Age);

/// <summary>
/// Reduces the customer state.
/// </summary>
public class CustomerReducer : IReducerFor<CustomerState>
{
    public CustomerState OnCustomerRegistered(CustomerRegistered @event, CustomerState? current, EventContext context) => new(@event.Name, @event.Age);

    public CustomerState OnCustomerRenamed(CustomerRenamed @event, CustomerState? current, EventContext context) => (current ?? new(string.Empty, 0)) with { Name = @event.Name };

    public CustomerState? OnCustomerRemoved(CustomerRemoved @event, CustomerState? current, EventContext context) => null;
}

/// <summary>
/// A reduced read model stored in the customers service, which cannot be written again.
/// </summary>
/// <param name="Name">The name of the customer.</param>
/// <param name="Age">The age of the customer.</param>
[ExternalServiceSink(CustomersService.Name, "Put", Remove = "Delete", Read = "Get", Replay = ExternalServiceReplay.None)]
public record NonReplayableCustomerState(string Name, int Age);

/// <summary>
/// Reduces the customer state that cannot be written again.
/// </summary>
public class NonReplayableCustomerReducer : IReducerFor<NonReplayableCustomerState>
{
    public NonReplayableCustomerState OnCustomerRegistered(CustomerRegistered @event, NonReplayableCustomerState? current, EventContext context) => new(@event.Name, @event.Age);

    public NonReplayableCustomerState? OnCustomerRemoved(CustomerRemoved @event, NonReplayableCustomerState? current, EventContext context) => null;
}

/// <summary>
/// A projected read model stored in the customers service, which cannot be written again.
/// </summary>
/// <param name="Name">The name of the customer.</param>
/// <param name="Age">The age of the customer.</param>
[ExternalServiceSink(CustomersService.Name, "Put", Remove = "Delete", Read = "Get", Replay = ExternalServiceReplay.None)]
[FromEvent<CustomerRegistered>]
public record NonReplayableCustomerProjection(string Name, int Age);

/// <summary>
/// A reduced read model with personal information, which cannot be stored in a service Chronicle does not own.
/// </summary>
/// <param name="Name">The name of the customer.</param>
/// <param name="Age">The age of the customer.</param>
[ExternalServiceSink(CustomersService.Name, "Put", Remove = "Delete", Read = "Get")]
public record ProtectedCustomerState([property: PII] string Name, int Age);

/// <summary>
/// Reduces the customer state with personal information.
/// </summary>
public class ProtectedCustomerReducer : IReducerFor<ProtectedCustomerState>
{
    public ProtectedCustomerState OnCustomerRegistered(CustomerRegistered @event, ProtectedCustomerState? current, EventContext context) => new(@event.Name, @event.Age);
}

/// <summary>
/// A projected read model with personal information, which cannot be stored in a service Chronicle does not own.
/// </summary>
/// <param name="Name">The name of the customer.</param>
/// <param name="Age">The age of the customer.</param>
[ExternalServiceSink(CustomersService.Name, "Put", Remove = "Delete", Read = "Get")]
[FromEvent<CustomerRegistered>]
public record ProtectedCustomerProjection([property: PII] string Name, int Age);

/// <summary>
/// The names the customers service is known by.
/// </summary>
public static class CustomersService
{
    /// <summary>
    /// The name the service is registered under.
    /// </summary>
    public const string Name = "Customers";

    /// <summary>
    /// The bearer token a credentialed service is registered with.
    /// </summary>
    public const string BearerToken = "integration-bearer-token";

    /// <summary>
    /// The value of the sensitive header a credentialed service is registered with.
    /// </summary>
    public const string ApiKey = "integration-api-key";
}
