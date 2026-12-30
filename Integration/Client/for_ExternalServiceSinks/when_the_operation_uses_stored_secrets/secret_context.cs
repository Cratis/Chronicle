// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#pragma warning disable SA1402

using System.Text.Json;
using Cratis.Chronicle.Secrets;

namespace Cratis.Chronicle.Integration.for_ExternalServiceSinks.when_the_operation_uses_stored_secrets;

/// <summary>
/// The context that stores secrets, registers an HTTP service whose upsert takes a header and a body value from them, and writes to it.
/// </summary>
/// <param name="fixture">The fixture.</param>
public abstract class secret_context(ChronicleFixture fixture) : customers_context(fixture, false, ReadModelKind.Projection)
{
    public const string ApiKeySecret = "customers-api-key";
    public const string ClientSecretSecret = "customers-client-secret";
    public const string ApiKeyValue = "the-api-key-from-the-secret-store";
    public const string ClientSecretValue = "the-client-secret-from-the-secret-store";
    public const string TenantApiKeyValue = "the-api-key-stored-for-this-namespace";
    public const string InstanceTokenValue = "the-token-of-this-customer";

    public string InstanceSecret => $"customer-{Source.Value}-token";

    public virtual bool StoreTheNamespaceSecret => false;

    async Task Because()
    {
        await StartService();
        await EventStore.Secrets.Set(ApiKeySecret, ApiKeyValue);
        await EventStore.Secrets.Set(ClientSecretSecret, ClientSecretValue);
        await EventStore.Secrets.Set(InstanceSecret, InstanceTokenValue);
        if (StoreTheNamespaceSecret)
        {
            await EventStore.Secrets.Set(ApiKeySecret, TenantApiKeyValue, SecretStoreScope.Namespace);
        }

        await EventStore.ExternalServices.Register(CustomersService.Name, builder => builder.Http(Service.Url)
            .AllowWrites()
            .HttpPutUpsert("Put", "/customers/{key}", _ => _
                .WithSecretHeader("X-Api-Key", ApiKeySecret)
                .WithSecretHeader("X-Customer-Token", "customer-{key}-token")
                .WithSecretValue("client_secret", ClientSecretSecret))
            .HttpDeleteRemove("Delete", "/customers/{key}", _ => _.WithoutBody())
            .HttpGetRead("Get", "/customers/{key}"));
        await RegisterReadModel();
        var registered = await Append(new CustomerRegistered("Alice", 30));
        await WaitUntilObserved(registered);
        await Service.WaitForCalls(UpsertOperation, 1);
        Names = [.. (await EventStore.Secrets.List()).Select(_ => $"{_.Scope}:{_.Name}")];
    }

    public IReadOnlyList<string> Names { get; private set; } = [];
}

/// <summary>
/// A sink whose operation takes a header and a body value from stored secrets reaches the service with the stored values, and the
/// secret names are all the client can read back.
/// </summary>
/// <typeparam name="TContext">The type of the scenario context.</typeparam>
/// <param name="context">The scenario context.</param>
public abstract class and_the_state_is_written<TContext>(TContext context) : Given<TContext>(context)
    where TContext : secret_context
{
    protected RecordedCall Upsert => Context.Service.Calls.First(_ => _.Operation == Context.UpsertOperation);

    [InProcessFact] public void should_write_the_state() => Context.NameHeldByService().ShouldEqual("Alice");
    [InProcessFact] public void should_send_the_body_value_from_the_secret() => JsonElement.Parse(Upsert.Body!).GetProperty("client_secret").GetString().ShouldEqual(secret_context.ClientSecretValue);
    [InProcessFact] public void should_send_the_secret_of_this_instance_chosen_by_its_key() => Upsert.Headers!["X-Customer-Token"].ShouldEqual(secret_context.InstanceTokenValue);
    [InProcessFact] public void should_list_the_names_of_the_secrets_and_nothing_else() => Context.Names.ShouldContain($"EventStore:{secret_context.ApiKeySecret}");
    [InProcessFact] public void should_never_list_a_value() => string.Join(' ', Context.Names).ShouldNotContain(secret_context.ApiKeyValue);
}

[Collection(ChronicleCollection.Name)]
public class and_the_secret_is_stored_for_the_event_store(and_the_secret_is_stored_for_the_event_store.context context) : and_the_state_is_written<and_the_secret_is_stored_for_the_event_store.context>(context)
{
    public class context(ChronicleFixture fixture) : secret_context(fixture);

    [InProcessFact] public void should_send_the_header_from_the_secret() => Upsert.ApiKey.ShouldEqual(secret_context.ApiKeyValue);
}

[Collection(ChronicleCollection.Name)]
public class and_a_narrower_secret_is_stored_for_the_namespace(and_a_narrower_secret_is_stored_for_the_namespace.context context) : and_the_state_is_written<and_a_narrower_secret_is_stored_for_the_namespace.context>(context)
{
    public class context(ChronicleFixture fixture) : secret_context(fixture)
    {
        public override bool StoreTheNamespaceSecret => true;
    }

    [InProcessFact] public void should_send_the_header_from_the_narrowest_secret() => Upsert.ApiKey.ShouldEqual(secret_context.TenantApiKeyValue);
}

/// <summary>
/// A service that names a secret nobody stored is refused when it is registered, naming the secret.
/// </summary>
/// <param name="fixture">The fixture.</param>
public abstract class missing_secret_context(ChronicleFixture fixture) : customers_context(fixture, false, ReadModelKind.Projection)
{
    public string Reason { get; private set; } = string.Empty;

    async Task Because()
    {
        await StartService();
        var error = await Catch.Exception(() => EventStore.ExternalServices.Register(CustomersService.Name, builder => builder.Http(Service.Url)
            .AllowWrites()
            .HttpPutUpsert("Put", "/customers/{key}", _ => _.WithSecretHeader("X-Api-Key", "nobody-stored-this"))));
        Reason = error?.ToString() ?? string.Empty;
    }
}

[Collection(ChronicleCollection.Name)]
public class and_the_secret_does_not_exist(and_the_secret_does_not_exist.context context) : Given<and_the_secret_does_not_exist.context>(context)
{
    public class context(ChronicleFixture fixture) : missing_secret_context(fixture);

    [InProcessFact] public void should_refuse_the_service() => Context.Reason.ShouldNotBeEmpty();
    [InProcessFact] public void should_name_the_secret() => Context.Reason.ShouldContain("nobody-stored-this");
}
