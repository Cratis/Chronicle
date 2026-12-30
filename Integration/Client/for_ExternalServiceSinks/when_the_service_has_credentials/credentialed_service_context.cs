// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#pragma warning disable SA1402

namespace Cratis.Chronicle.Integration.for_ExternalServiceSinks.when_the_service_has_credentials;

/// <summary>
/// The context that registers a service with a bearer token and a sensitive header, which the kernel stores encrypted, and writes to it.
/// </summary>
/// <param name="fixture">The fixture.</param>
/// <param name="grpc">Whether the service is a gRPC service.</param>
/// <param name="kind">What stores the state in the service.</param>
public abstract class credentialed_service_context(ChronicleFixture fixture, bool grpc, ReadModelKind kind) : customers_context(fixture, grpc, kind)
{
    public override bool CarriesCredentials => true;

    async Task Because()
    {
        await Start();
        var registered = await Append(new CustomerRegistered("Alice", 30));
        await WaitUntilObserved(registered);
        await Service.WaitForCalls(UpsertOperation, 1);
    }
}

/// <summary>
/// The kernel stores the credentials of a service encrypted and decrypts them only to build the request, so the service gets the
/// credentials as they were registered.
/// </summary>
/// <typeparam name="TContext">The type of the scenario context.</typeparam>
/// <param name="context">The scenario context.</param>
public abstract class and_the_state_is_written<TContext>(TContext context) : Given<TContext>(context)
    where TContext : credentialed_service_context
{
    RecordedCall Upsert => Context.Service.Calls.First(_ => _.Operation == Context.UpsertOperation);

    [InProcessFact] public void should_write_the_state() => Context.NameHeldByService().ShouldEqual("Alice");
    [InProcessFact] public void should_send_the_bearer_token_as_it_was_registered() => Upsert.Authorization.ShouldEqual($"Bearer {CustomersService.BearerToken}");
    [InProcessFact] public void should_send_the_sensitive_header_as_it_was_registered() => Upsert.ApiKey.ShouldEqual(CustomersService.ApiKey);
}

[Collection(ChronicleCollection.Name)]
public class and_a_projection_is_stored_in_an_http_service(and_a_projection_is_stored_in_an_http_service.context context) : and_the_state_is_written<and_a_projection_is_stored_in_an_http_service.context>(context)
{
    public class context(ChronicleFixture fixture) : credentialed_service_context(fixture, false, ReadModelKind.Projection);
}

[Collection(ChronicleCollection.Name)]
public class and_a_reducer_is_stored_in_a_grpc_service(and_a_reducer_is_stored_in_a_grpc_service.context context) : and_the_state_is_written<and_a_reducer_is_stored_in_a_grpc_service.context>(context)
{
    public class context(ChronicleFixture fixture) : credentialed_service_context(fixture, true, ReadModelKind.Reducer);
}
