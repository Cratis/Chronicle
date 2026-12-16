// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Compliance;

namespace Cratis.Chronicle.Storage.AzureKeyVault.for_EncryptionKeyStorageContract;

public class when_probing_for_absent_key_state : given.a_fenced_store
{
    bool _exists;
    bool _initialized;

    void Establish() => Authority.BeforeRead = () =>
    {
        _initialized = true;
        return Task.CompletedTask;
    };

    async Task Because() => _exists = await ((IEncryptionKeyStorage)Storage).HasKeyStateFor(EventStore, Namespace, Identifier);

    [Fact] void should_report_absence_without_initializing_a_guard() => (_exists, _initialized).ShouldEqual((false, false));
}
