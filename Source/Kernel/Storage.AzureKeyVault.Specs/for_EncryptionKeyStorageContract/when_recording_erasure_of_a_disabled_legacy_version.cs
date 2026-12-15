// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Compliance;
using Cratis.Chronicle.Storage.Compliance;

namespace Cratis.Chronicle.Storage.AzureKeyVault.for_EncryptionKeyStorageContract;

public class when_recording_erasure_of_a_disabled_legacy_version : given.a_fenced_store
{
    const string RequestId = "erase";
    static readonly EncryptionKeyRevision _revision = 7u;
    EncryptionKeyErasureRequest _recorded;
    Exception _purgeFailure;
    Exception _confirmationFailure;
    EncryptionKeyErasureRequest _pendingAfterFailedPurge;
    EncryptionKeyErasureRequest _confirmed;

    async Task Establish()
    {
        var name = SecretLocations.For(EventStore, Namespace, Identifier).LegacyName(_revision)!;
        var version = (await Client.SetSecretAsync(name, LegacyAzureKeyVaultEncryptionKeyStorage.Serialize(Original))).Value.Properties;
        version.Enabled = false;
        await Client.UpdateSecretPropertiesAsync(version);
    }

    async Task Because()
    {
        await Storage.RecordErasureFor(EventStore, Namespace, Identifier, new(RequestId));
        _recorded = (await Storage.GetErasureRequestFor(EventStore, Namespace, Identifier, RequestId))!;

        Client.FailPurge = true;
        _purgeFailure = await Catch.Exception(() => Storage.DeleteThroughFor(EventStore, Namespace, Identifier, RequestId));
        _confirmationFailure = await Catch.Exception(() => Storage.ConfirmErasureFor(EventStore, Namespace, Identifier, RequestId));
        _pendingAfterFailedPurge = (await Storage.GetErasureRequestFor(EventStore, Namespace, Identifier, RequestId))!;

        Client.FailPurge = false;
        await Storage.DeleteThroughFor(EventStore, Namespace, Identifier, RequestId);
        await Storage.ConfirmErasureFor(EventStore, Namespace, Identifier, RequestId);
        _confirmed = (await Storage.GetErasureRequestFor(EventStore, Namespace, Identifier, RequestId))!;
    }

    [Fact] void should_record_a_boundary_through_the_disabled_revision() => _recorded.Through.ShouldEqual(_revision);
    [Fact] void should_report_the_denied_purge() => _purgeFailure.ShouldBeOfExactType<EncryptionKeyNotPurged>();
    [Fact] void should_refuse_to_confirm_a_soft_deleted_secret() => _confirmationFailure.ShouldBeOfExactType<EncryptionKeyFenceUnavailable>();
    [Fact] void should_leave_the_request_pending_when_the_purge_is_denied() => _pendingAfterFailedPurge.Confirmed.ShouldBeFalse();
    [Fact] void should_confirm_after_the_retry_purges_the_secret() => _confirmed.Confirmed.ShouldBeTrue();
}
