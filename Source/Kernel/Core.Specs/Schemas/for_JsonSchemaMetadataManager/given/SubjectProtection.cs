// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Compliance;
using Cratis.Chronicle.Compliance.GDPR;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.ProtectedValues;
using Cratis.Chronicle.Storage.Compliance;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Chronicle.Schemas.for_JsonSchemaMetadataManager.given;

internal class SubjectProtection
{
    readonly InMemoryEncryptionKeyStorage _keys = new();

    internal SubjectProtection()
    {
        var encryption = new Encryption();
        var handler = new PIICompliancePropertyValueHandler(new ManagedEncryptionKeyProvisioner(_keys, encryption), _keys, encryption);
        Manager = new(new KnownInstancesOf<IJsonSchemaMetadataValueHandler>(handler), NullLogger<JsonSchemaMetadataManager>.Instance);
    }

    internal JsonSchemaMetadataManager Manager { get; }

    internal async Task Erase(EventStoreName store, EventStoreNamespaceName ns, string subject)
    {
        await _keys.RecordErasureFor(store, ns, subject);
        await _keys.DeleteFor(store, ns, subject);
    }
}
