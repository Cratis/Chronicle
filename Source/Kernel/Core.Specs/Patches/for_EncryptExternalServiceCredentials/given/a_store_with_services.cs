// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.ExternalServices;
using Cratis.Chronicle.Concepts.Security;
using Cratis.Chronicle.ExternalServices;
using Cratis.Chronicle.Patches;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.ExternalServices;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Chronicle.Core.Specs.Patches.for_EncryptExternalServiceCredentials.given;

public class a_store_with_services : ExternalServices.for_ExternalServiceSecrets.given.secrets_over_a_certificate
{
    protected EncryptExternalServiceCredentials _patch;
    protected IExternalServiceDefinitionsStorage _definitions;
    protected ExternalServiceDefinition _plain;
    protected ExternalServiceDefinition _alreadyEncrypted;
    protected ExternalServiceDefinition _withoutCredentials;
    protected List<ExternalServiceDefinition> _saved;

    protected virtual IExternalServiceSecrets Secrets => _secrets;

    void Establish()
    {
        _plain = new("plain", "Plain", new(ExternalServiceEndpointType.Http, new HttpEndpointConfiguration("https://plain", new BasicAuthorization("user", "plain-password"), new Dictionary<string, string>())));
        _alreadyEncrypted = _secrets.Protect(new("encrypted", "Encrypted", new(ExternalServiceEndpointType.Http, new HttpEndpointConfiguration("https://encrypted", new BearerTokenAuthorization("a-token"), new Dictionary<string, string>()))));
        _withoutCredentials = new("open", "Open", new(ExternalServiceEndpointType.Http, new HttpEndpointConfiguration("https://open", ExternalServiceAuthorization.None, new Dictionary<string, string>())));

        _saved = [];
        _definitions = Substitute.For<IExternalServiceDefinitionsStorage>();
        _definitions.GetAll().Returns(_ => Task.FromResult<IEnumerable<ExternalServiceDefinition>>([_plain, _alreadyEncrypted, _withoutCredentials]));
        _definitions.Save(Arg.Do<ExternalServiceDefinition>(_saved.Add)).Returns(Task.CompletedTask);

        var storage = Substitute.For<IStorage>();
        var eventStore = Substitute.For<IEventStoreStorage>();
        eventStore.ExternalServices.Returns(_definitions);
        storage.GetEventStores().Returns(Task.FromResult<IEnumerable<EventStoreName>>(["store"]));
        storage.GetEventStore("store").Returns(eventStore);
        _patch = new(storage, Secrets, NullLogger<EncryptExternalServiceCredentials>.Instance);
    }
}
