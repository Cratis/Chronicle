// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Connections;
using Cratis.Chronicle.Contracts;
using Cratis.Chronicle.Contracts.Commands;
using Cratis.Chronicle.Contracts.Secrets;
using Microsoft.Extensions.Logging;
using ContractSecrets = Cratis.Chronicle.Contracts.Secrets.ISecrets;

namespace Cratis.Chronicle.Specs.Secrets.for_Secrets.given;

public class a_secrets_client : Specification
{
    protected const string Value = "the-value-that-must-never-be-read-back";

    protected ContractSecrets _service;
    protected IEventStore _eventStore;
    protected Chronicle.Secrets.Secrets _secrets;

    void Establish()
    {
        var connection = Substitute.For<IChronicleConnection, IChronicleServicesAccessor>();
        var accessor = (IChronicleServicesAccessor)connection;
        var services = Substitute.For<IServices>();
        _service = Substitute.For<ContractSecrets>();
        services.Secrets.Returns(_service);
        accessor.Services.Returns(services);
        _service.SetSecret(Arg.Any<SetSecretRequest>()).Returns(Task.FromResult(CommandResult.Success(Guid.NewGuid())));
        _service.SetGlobalSecret(Arg.Any<SetGlobalSecretRequest>()).Returns(Task.FromResult(CommandResult.Success(Guid.NewGuid())));
        _service.RemoveSecret(Arg.Any<RemoveSecretRequest>()).Returns(Task.FromResult(new CommandResult<bool> { Response = true }));
        _service.RemoveGlobalSecret(Arg.Any<RemoveGlobalSecretRequest>()).Returns(Task.FromResult(new CommandResult<bool> { Response = false }));
        _eventStore = Substitute.For<IEventStore>();
        _eventStore.Name.Returns(new EventStoreName("orders"));
        _eventStore.Namespace.Returns(new EventStoreNamespaceName("tenant-a"));
        _eventStore.Connection.Returns(connection);
        _secrets = new(_eventStore, Substitute.For<ILogger<Chronicle.Secrets.Secrets>>());
    }
}
