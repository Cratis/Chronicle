// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Security;

namespace Cratis.Chronicle.Storage.Sql.for_SystemStorage;

public class when_replacing_and_removing_the_federation_pending_key : given.a_system_storage
{
    readonly FederationPendingKeyState _initial = new("enrollment", DateTimeOffset.UnixEpoch, "first", "wrapped-first", null);
    readonly FederationPendingKeyState _replacement = new("renewal", DateTimeOffset.UnixEpoch.AddDays(1), "second", "wrapped-second", "installed", "operation", DateTimeOffset.UnixEpoch.AddDays(1).AddMinutes(2));
    FederationPendingKeyState? _afterSave;
    FederationPendingKeyState? _afterReplacement;
    FederationPendingKeyState? _afterDelete;

    async Task Because()
    {
        var storage = _storage.FederationPendingKeys;
        await storage.Save(_initial);
        _afterSave = await storage.Get();
        await storage.Save(_replacement);
        _afterReplacement = await storage.Get();
        await storage.Delete();
        _afterDelete = await storage.Get();
    }

    [Fact] void should_load_the_initial_state() => _afterSave.ShouldEqual(_initial);
    [Fact] void should_load_the_replacement_state() => _afterReplacement.ShouldEqual(_replacement);
    [Fact] void should_be_absent_after_deletion() => _afterDelete.ShouldBeNull();
}
