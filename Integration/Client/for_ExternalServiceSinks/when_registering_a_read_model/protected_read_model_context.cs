// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#pragma warning disable SA1402

namespace Cratis.Chronicle.Integration.for_ExternalServiceSinks.when_registering_a_read_model;

/// <summary>
/// The context that registers a read model with personal information for storage in a service.
/// </summary>
/// <param name="fixture">The fixture.</param>
/// <param name="grpc">Whether the service is a gRPC service.</param>
/// <param name="kind">What stores the state in the service.</param>
public abstract class protected_read_model_context(ChronicleFixture fixture, bool grpc, ReadModelKind kind) : customers_context(fixture, grpc, kind)
{
    public string Refusal = string.Empty;

    async Task Because()
    {
        await StartService();
        await RegisterService();
        Refusal = await ReasonRegisteringProtectedReadModelIsRefused();
    }
}

/// <summary>
/// Compliance runs when events are appended and the state is not stored by Chronicle, so a read model carrying compliance
/// metadata cannot be stored in a service.
/// </summary>
/// <typeparam name="TContext">The type of the scenario context.</typeparam>
/// <param name="context">The scenario context.</param>
public abstract class and_it_carries_compliance_metadata<TContext>(TContext context) : Given<TContext>(context)
    where TContext : protected_read_model_context
{
    [InProcessFact] public void should_refuse_the_registration() => Context.Refusal.ShouldContain("cannot be stored outside Chronicle");
    [InProcessFact] public void should_not_have_called_the_service() => Context.Service.Calls.ShouldBeEmpty();
}

[Collection(ChronicleCollection.Name)]
public class and_a_projection_is_stored_in_an_http_service(and_a_projection_is_stored_in_an_http_service.context context) : and_it_carries_compliance_metadata<and_a_projection_is_stored_in_an_http_service.context>(context)
{
    public class context(ChronicleFixture fixture) : protected_read_model_context(fixture, false, ReadModelKind.Projection);
}

[Collection(ChronicleCollection.Name)]
public class and_a_reducer_is_stored_in_an_http_service(and_a_reducer_is_stored_in_an_http_service.context context) : and_it_carries_compliance_metadata<and_a_reducer_is_stored_in_an_http_service.context>(context)
{
    public class context(ChronicleFixture fixture) : protected_read_model_context(fixture, false, ReadModelKind.Reducer);
}

[Collection(ChronicleCollection.Name)]
public class and_a_projection_is_stored_in_a_grpc_service(and_a_projection_is_stored_in_a_grpc_service.context context) : and_it_carries_compliance_metadata<and_a_projection_is_stored_in_a_grpc_service.context>(context)
{
    public class context(ChronicleFixture fixture) : protected_read_model_context(fixture, true, ReadModelKind.Projection);
}

[Collection(ChronicleCollection.Name)]
public class and_a_reducer_is_stored_in_a_grpc_service(and_a_reducer_is_stored_in_a_grpc_service.context context) : and_it_carries_compliance_metadata<and_a_reducer_is_stored_in_a_grpc_service.context>(context)
{
    public class context(ChronicleFixture fixture) : protected_read_model_context(fixture, true, ReadModelKind.Reducer);
}
