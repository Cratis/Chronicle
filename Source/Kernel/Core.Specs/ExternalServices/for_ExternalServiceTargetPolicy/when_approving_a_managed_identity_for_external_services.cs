// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.ExternalServices.for_ExternalServiceTargetPolicy;

public class when_approving_a_managed_identity_for_external_services : given.a_capture_target_policy
{
    Observation.Webhooks.Validation.WebhookTargetValidation _approved;
    Observation.Webhooks.Validation.WebhookTargetValidation _wrongScope;
    Observation.Webhooks.Validation.WebhookTargetValidation _unknownClient;
    Observation.Webhooks.Validation.WebhookTargetValidation _systemAssigned;
    Observation.Webhooks.Validation.WebhookTargetValidation _unlistedHost;

    void Establish() => Configure(new()
    {
        AllowedHosts = ["orders.example"],
        ManagedIdentity = new() { AllowedScopes = ["api://orders/.default"], AllowedClientIds = ["client"] }
    });

    void Because()
    {
        _approved = _policy.CheckManagedIdentity(new("client", "api://orders/.default"), "https://orders.example", "orders");
        _wrongScope = _policy.CheckManagedIdentity(new("client", "api://other/.default"), "https://orders.example", "orders");
        _unknownClient = _policy.CheckManagedIdentity(new("someone-else", "api://orders/.default"), "https://orders.example", "orders");
        _systemAssigned = _policy.CheckManagedIdentity(new(string.Empty, "api://orders/.default"), "https://orders.example", "orders");
        _unlistedHost = _policy.CheckManagedIdentity(new("client", "api://orders/.default"), "https://evil.example", "orders");
    }

    [Fact] void should_approve_the_listed_identity_scope_and_host() => _approved.IsAllowed.ShouldBeTrue();
    [Fact] void should_refuse_a_scope_that_is_not_listed_naming_the_external_services_setting() => _wrongScope.Reason.ShouldEqual("Managed identity scope is not in ExternalServices:ManagedIdentity:AllowedScopes.");
    [Fact] void should_refuse_a_client_that_is_not_listed() => _unknownClient.IsAllowed.ShouldBeFalse();
    [Fact] void should_refuse_the_system_assigned_identity_unless_allowed() => _systemAssigned.IsAllowed.ShouldBeFalse();
    [Fact] void should_refuse_a_host_that_is_not_listed() => _unlistedHost.IsAllowed.ShouldBeFalse();
}
