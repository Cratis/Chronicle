// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Commands;
using Cratis.Chronicle.Contracts.Identities;
using Grpc.Core;
using Microsoft.AspNetCore.Routing;
using ProtoBuf.Grpc;
using ProtoBuf.Grpc.Client;

namespace Cratis.Chronicle.Server.for_KernelHostComposition.when_authentication_is_required_by_default;

public class and_an_undeclared_kernel_command_is_called_over_grpc : given.an_authenticated_kernel_pipeline_requiring_authentication_by_default
{
    IIdentities _service;
    RouteEndpoint _endpoint;
    Exception _anonymous;
    string? _anonymousEndpoint;
    int _storageCallsWhenAnonymous;
    CommandResult _authenticated;
    CommandResult _identityTicketCaller;
    Exception _invalidBearer;
    int _storageCallsWithInvalidBearer;

    void Establish()
    {
        _service = _channel.CreateGrpcService<IIdentities>();
        _endpoint = MappedGrpcEndpoint<IIdentities>(nameof(IIdentities.RenameIdentity));
    }

    async Task Because()
    {
        _anonymous = await Catch.Exception(async () => await Rename([]));
        _anonymousEndpoint = TakeMatchedEndpoint();
        _storageCallsWhenAnonymous = _storage.ReceivedCalls().Count();
        _invalidBearer = await Catch.Exception(async () => await Rename(new Metadata { { "authorization", "Bearer not-a-token" } }));
        _storageCallsWithInvalidBearer = _storage.ReceivedCalls().Count() - _storageCallsWhenAnonymous;
        _authenticated = await Rename(new Metadata { { "authorization", $"Bearer {_token}" } });
        _identityTicketCaller = await Rename(new Metadata { { "authorization", $"Bearer {CreateIdentityTicket()}" } });
    }

    [Fact] void should_have_the_setting_on() => _arc.RequireAuthenticationByDefault.ShouldEqual(true);
    [Fact] void should_match_the_mapped_operation_for_the_anonymous_caller() => _anonymousEndpoint.ShouldEqual(_endpoint.DisplayName);
    [Fact] void should_refuse_the_anonymous_caller_as_unauthenticated() => ((RpcException)_anonymous).StatusCode.ShouldEqual(StatusCode.Unauthenticated);
    [Fact] void should_not_run_the_command_for_the_anonymous_caller() => _storageCallsWhenAnonymous.ShouldEqual(0);
    [Fact] void should_accept_the_authenticated_caller() => _authenticated.IsSuccess.ShouldBeTrue();
    [Fact] void should_accept_the_identity_ticket_caller() => _identityTicketCaller.IsSuccess.ShouldBeTrue();

    [Fact] void should_refuse_the_invalid_bearer_as_unauthenticated() => ((RpcException)_invalidBearer).StatusCode.ShouldEqual(StatusCode.Unauthenticated);
    [Fact] void should_not_run_the_command_for_the_invalid_bearer() => _storageCallsWithInvalidBearer.ShouldEqual(0);

    Task<CommandResult> Rename(Metadata headers) => _service.RenameIdentity(
        new() { EventStore = EventStore, Namespace = Namespace, Subject = IdentitySubject, Name = "Renamed" },
        new CallContext(new CallOptions(headers, cancellationToken: TestContext.Current.CancellationToken)));
}
