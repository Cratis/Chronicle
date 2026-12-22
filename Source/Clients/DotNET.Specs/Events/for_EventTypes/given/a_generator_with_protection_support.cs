// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Compliance;
using Cratis.Chronicle.Compliance.GDPR;
using Cratis.Chronicle.Confidentiality;
using Cratis.Chronicle.Connections;
using Cratis.Chronicle.Contracts.EventTypes;
using Cratis.Chronicle.ProtectedValues;
using Cratis.Chronicle.Schemas;
using Cratis.Serialization;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Events.for_EventTypes.given;

public class a_generator_with_protection_support : all_dependencies
{
    protected const string LegacyShape = """{"default":null}""";
    protected JsonSchemaGenerator _generator;
    protected RegisterEventTypesRequest _request;

    void Establish()
    {
        var piiProvider = new PIIMetadataProvider();
        var encryptedProvider = new EncryptedMetadataProvider();
        _generator = new(
            new ComplianceMetadataResolver(
                new KnownInstancesOf<ICanProvideComplianceMetadataForType>([piiProvider]),
                new KnownInstancesOf<ICanProvideComplianceMetadataForProperty>([piiProvider])),
            new SecurityMetadataResolver(
                new KnownInstancesOf<ICanProvideSecurityMetadataForType>([encryptedProvider]),
                new KnownInstancesOf<ICanProvideSecurityMetadataForProperty>([encryptedProvider])),
            new CamelCaseNamingPolicy());
        ((IKernelCapabilities)_eventStore.Connection).Capabilities.Returns([]);
        _eventTypesService.RegisterEventTypes(Arg.Do<RegisterEventTypesRequest>(request => _request = request));
    }

    protected async Task<EventTypes> Register(Type type, ILogger<EventTypes>? logger = null)
    {
        _clientArtifacts.EventTypes.Returns([type]);
        var subject = new EventTypes(_eventStore, _generator, _clientArtifacts, _eventTypeMigrators);
        if (logger is not null) subject.UseLogger(logger);
        await subject.Discover();
        await subject.Register();
        return subject;
    }
}
