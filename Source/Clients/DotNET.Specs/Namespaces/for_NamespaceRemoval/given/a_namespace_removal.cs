// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts;
using Cratis.Chronicle.Contracts.Commands;
using Cratis.Chronicle.Contracts.Namespaces;

namespace Cratis.Chronicle.Namespaces.for_NamespaceRemoval.given;

public class a_namespace_removal : Specification
{
    protected INamespaces _namespaces;
    protected RemoveNamespaceIncarnationRequest _request;
    protected Exception _error;
    NamespaceRemoval _removal;

    protected Task Remove(NamespaceIncarnationId incarnation) => _removal.Remove("tenant", incarnation, CancellationToken.None);

    void Establish()
    {
        var services = Substitute.For<IServices>();
        _namespaces = Substitute.For<INamespaces>();
        services.Namespaces.Returns(_namespaces);
        var accessor = Substitute.For<IChronicleServicesAccessor>();
        accessor.Services.Returns(services);
        _namespaces.RemoveNamespaceIncarnation(default!, default).ReturnsForAnyArgs(call =>
        {
            _request = call.ArgAt<RemoveNamespaceIncarnationRequest>(0);
            return Task.FromResult(new CommandResult { CorrelationId = Guid.NewGuid() });
        });
        _removal = new("store", accessor);
        _namespaces.ClearReceivedCalls();
    }
}
