// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Services;
using Grpc.Core;

namespace Cratis.Chronicle.Security.for_StoreCapabilityGuard;

public class when_registering_a_stream_without_a_grant : Specification
{
    Services.given.an_entitled_caller _enforcing;
    Services.given.an_entitled_caller _auditing;
    readonly TaskCompletionSource<int> _refused = new();
    readonly TaskCompletionSource<int> _accepted = new();
    RpcException _legacyRefusal;

    RpcException Refusal => (RpcException)_refused.Task.Exception!.InnerException!;

    void Establish()
    {
        _enforcing = new();
        _auditing = new(enforce: false);
        _enforcing.Revoke();
        _auditing.Revoke();
    }

    async Task Because()
    {
        await SystemStoreGuard.CompleteRegistration(_enforcing.Context, "store", "ns", StoreAccess.Read, _refused, 42);
        await SystemStoreGuard.CompleteRegistration(_auditing.Context, "store", "ns", StoreAccess.Read, _accepted, 42);
        _legacyRefusal = SystemStoreGuard.RegistrationRefusal(new(Concepts.EventStoreName.System.Value))!;
    }

    void Destroy()
    {
        _enforcing.Dispose();
        _auditing.Dispose();
    }

    [Fact] void should_keep_the_status_and_detail() => Refusal.Status.ShouldEqual(_legacyRefusal.Status);
    [Fact] void should_mark_the_enforced_refusal() => Refusal.Trailers.GetValue(StoreCapabilityGuard.EntitlementRefusalTrailer).ShouldEqual("true");
    [Fact] void should_not_mark_the_unconditional_system_store_refusal() => _legacyRefusal.Trailers.GetValue(StoreCapabilityGuard.EntitlementRefusalTrailer).ShouldBeNull();
    [Fact] void should_allow_registration_in_audit_mode() => _accepted.Task.IsCompletedSuccessfully.ShouldBeTrue();
}
