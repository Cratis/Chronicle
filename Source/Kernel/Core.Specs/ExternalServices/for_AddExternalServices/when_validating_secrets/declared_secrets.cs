// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.ExternalServices;
using Cratis.Chronicle.Contracts.Security;
using Cratis.Chronicle.Secrets;
using Cratis.Chronicle.Secrets.given;
using FluentValidation.Results;

namespace Cratis.Chronicle.ExternalServices.for_AddExternalServices.when_validating_secrets;

public class declared_secrets : Specification
{
    InMemorySecretStore _store;
    ValidationResult _missing;
    ValidationResult _stored;
    ValidationResult _storedInAnotherEventStore;
    ValidationResult _templated;
    ValidationResult _singleMissing;
    ValidationResult _singleStored;
    ValidationResult _withoutResolver;

    async Task Because()
    {
        _store = new();
        var resolver = new SecretResolver(_store);
        var validator = new AddExternalServicesValidator(null, resolver);

        _missing = await validator.ValidateAsync(Command("orders-api-key", "orders-client-secret"));
        await _store.Set(SecretAddress.ForEventStore("store", "orders-api-key"), "value-1");
        await _store.Set(SecretAddress.ForNamespace("store", "tenant-a", "orders-client-secret"), "value-2");
        _stored = await validator.ValidateAsync(Command("orders-api-key", "orders-client-secret"));
        await _store.Set(SecretAddress.ForEventStore("other-store", "only-elsewhere"), "value-3");
        _storedInAnotherEventStore = await validator.ValidateAsync(Command("only-elsewhere", "orders-client-secret"));
        _templated = await validator.ValidateAsync(Command("customer-{key}-token", "orders-client-secret"));
        _singleMissing = await new AddExternalServiceValidator(null, resolver).ValidateAsync(Single("nobody-stored-this"));
        await _store.Set(SecretAddress.Global("nobody-stored-this"), "value-4");
        _singleStored = await new AddExternalServiceValidator(null, resolver).ValidateAsync(Single("nobody-stored-this"));
        _withoutResolver = await new AddExternalServicesValidator().ValidateAsync(Command("anything", "anything"));
    }

    [Fact] void should_refuse_a_service_that_names_secrets_that_are_not_stored() => _missing.IsValid.ShouldBeFalse();
    [Fact] void should_name_the_missing_header_secret() => _missing.ToString().ShouldContain("'orders-api-key'");
    [Fact] void should_name_the_missing_body_secret() => _missing.ToString().ShouldContain("'orders-client-secret'");
    [Fact] void should_name_the_operation_and_the_service() => _missing.ToString().ShouldContain("operation 'Put' of external service 'Customers'");
    [Fact] void should_accept_secrets_stored_in_any_scope_the_event_store_sees() => _stored.IsValid.ShouldBeTrue();
    [Fact] void should_not_accept_a_secret_of_another_event_store() => _storedInAnotherEventStore.ToString().ShouldContain("'only-elsewhere'");
    [Fact] void should_check_a_name_with_a_placeholder_when_a_request_is_built() => _templated.IsValid.ShouldBeTrue();
    [Fact] void should_check_a_single_service_registration_too() => _singleMissing.ToString().ShouldContain("'nobody-stored-this'");
    [Fact] void should_accept_a_single_service_with_a_global_secret() => _singleStored.IsValid.ShouldBeTrue();
    [Fact] void should_not_check_what_it_cannot_see_without_a_secret_store() => _withoutResolver.IsValid.ShouldBeTrue();

    static AddExternalServices Command(string headerSecret, string bodySecret) => new("store",
    [
        new ExternalServiceDefinition
        {
            Id = "c",
            Name = "Customers",
            Endpoint = new()
            {
                Type = ExternalServiceEndpointType.Http,
                Http = new() { Url = "https://customers" },
                Writes = new()
                {
                    AllowWrites = true,
                    Operations = new Dictionary<string, ExternalServiceOperation>
                    {
                        ["Put"] = new()
                        {
                            Role = ExternalServiceOperationRole.Upsert,
                            Method = "PUT",
                            Route = "/customers/{key}",
                            HeaderSecrets = new Dictionary<string, string> { ["X-Api-Key"] = headerSecret },
                            BodySecrets = new Dictionary<string, string> { ["client_secret"] = bodySecret }
                        }
                    }
                }
            }
        }
    ]);

    static AddExternalService Single(string headerSecret) => new(
        "store",
        "c",
        "Customers",
        ExternalServiceEndpointType.Http,
        "https://customers",
        AuthorizationType.None,
        string.Empty,
        string.Empty,
        string.Empty,
        string.Empty,
        string.Empty,
        string.Empty,
        new Dictionary<string, string>(),
        string.Empty,
        0,
        string.Empty,
        string.Empty,
        string.Empty,
        new Dictionary<string, string>())
    {
        Writes = new()
        {
            AllowWrites = true,
            Operations = new Dictionary<string, ExternalServiceOperation>
            {
                ["Put"] = new() { Role = ExternalServiceOperationRole.Upsert, Method = "PUT", Route = "/customers/{key}", HeaderSecrets = new Dictionary<string, string> { ["X-Api-Key"] = headerSecret } }
            }
        }
    };
}
