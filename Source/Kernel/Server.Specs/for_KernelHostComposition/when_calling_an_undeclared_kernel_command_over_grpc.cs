// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Identities;
using Cratis.Chronicle.Identities;
using Grpc.Core;
using Microsoft.AspNetCore.Routing;
using ProtoBuf.Grpc;
using ProtoBuf.Grpc.Client;

namespace Cratis.Chronicle.Server.for_KernelHostComposition;

public class when_calling_an_undeclared_kernel_command_over_grpc : given.an_authenticated_kernel_pipeline
{
    IIdentities _service;
    RouteEndpoint _endpoint;
    string _anonymous;
    string? _anonymousEndpoint;
    int _storageCallsWhenAnonymous;
    string _authenticated;
    string? _authenticatedEndpoint;

    void Establish()
    {
        _service = _channel.CreateGrpcService<IIdentities>();
        _endpoint = MappedGrpcEndpoint<IIdentities>(nameof(IIdentities.RenameIdentity));
    }

    async Task Because()
    {
        _anonymous = await Rename([]);
        _anonymousEndpoint = TakeMatchedEndpoint();
        _storageCallsWhenAnonymous = _storage.ReceivedCalls().Count();

        _authenticated = await Rename(new Metadata { { "authorization", $"Bearer {_token}" } });
        _authenticatedEndpoint = TakeMatchedEndpoint();
    }

    [Fact] void should_call_an_operation_without_an_authorization_declaration() => AuthorizationDeclarationsOn(typeof(RenameIdentity), typeof(RenameIdentity).GetMethod(nameof(RenameIdentity.Handle))!).ShouldBeEmpty();
    [Fact] void should_match_the_mapped_operation_for_the_anonymous_caller() => _anonymousEndpoint.ShouldEqual(_endpoint.DisplayName);
    [Fact] void should_refuse_the_anonymous_caller_as_unauthenticated() => _anonymous.ShouldEqual("Status: Unauthenticated");
    [Fact] void should_not_run_the_command_for_the_anonymous_caller() => _storageCallsWhenAnonymous.ShouldEqual(0);
    [Fact] void should_match_the_mapped_operation_for_the_authenticated_caller() => _authenticatedEndpoint.ShouldEqual(_endpoint.DisplayName);
    [Fact] void should_accept_the_authenticated_caller() => _authenticated.ShouldEqual("Reply: IsAuthorized=True, IsSuccess=True, Reasons=[]");
    [Fact] void should_run_the_command_for_the_authenticated_caller() => _identities.Received(1).Rename(IdentitySubject, "Renamed");

    async Task<string> Rename(Metadata headers)
    {
        // A refusal inside an ordinary reply is a different contract from a gRPC status, so the two never read the same.
        try
        {
            var reply = await _service.RenameIdentity(
                new() { EventStore = EventStore, Namespace = Namespace, Subject = IdentitySubject, Name = "Renamed" },
                new CallContext(new CallOptions(headers, cancellationToken: TestContext.Current.CancellationToken)));
            var reasons = string.Join("; ", reply.ValidationResults.Select(_ => _.Message).Concat(reply.ExceptionMessages));
            return $"Reply: IsAuthorized={reply.IsAuthorized}, IsSuccess={reply.IsSuccess}, Reasons=[{reasons}]";
        }
        catch (RpcException exception)
        {
            return exception.StatusCode == StatusCode.Unauthenticated ? "Status: Unauthenticated" : $"Status: {exception.StatusCode}, {exception.Status.Detail}";
        }
    }
}
