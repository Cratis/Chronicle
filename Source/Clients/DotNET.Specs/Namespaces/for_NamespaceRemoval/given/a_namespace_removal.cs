// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Connections;
using Cratis.Chronicle.Contracts;
using Cratis.Chronicle.Contracts.Clients;
using Cratis.Chronicle.Contracts.Commands;
using Cratis.Chronicle.Contracts.Namespaces;

namespace Cratis.Chronicle.Namespaces.for_NamespaceRemoval.given;

public class a_namespace_removal : Specification
{
    protected IChronicleConnection _connection;
    protected INamespaces _namespaces;
    NamespaceRemoval _removal;
    protected RemoveNamespaceRequest _request;
    protected bool _capabilityAdvertised = true;
    protected bool _capabilitiesKnown = true;
    protected Exception _error;

    protected Task Remove(NamespaceIncarnationId? expected) => _removal.Remove("tenant", expected, CancellationToken.None);

    void Establish()
    {
        _connection = Substitute.For<IChronicleConnection, IChronicleServicesAccessor, IKernelCapabilities>();
        var services = Substitute.For<IServices>();
        _namespaces = Substitute.For<INamespaces>();
        services.Namespaces.Returns(_namespaces);
        ((IChronicleServicesAccessor)_connection).Services.Returns(services);
        ((IKernelCapabilities)_connection).CapabilitiesAreKnown.Returns(_ => _capabilitiesKnown);
        ((IKernelCapabilities)_connection).Capabilities.Returns(_ => _capabilityAdvertised ? [KernelCapabilities.NamespaceRemovalIncarnations] : []);
        _namespaces.RemoveNamespace(default!, default).ReturnsForAnyArgs(call =>
        {
            _request = call.ArgAt<RemoveNamespaceRequest>(0);
            return Task.FromResult(new CommandResult { CorrelationId = Guid.NewGuid() });
        });
        _removal = new("store", _connection, (IChronicleServicesAccessor)_connection);
        _namespaces.ClearReceivedCalls();
    }
}
