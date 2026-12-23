// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.ProtectedValues;
using Cratis.Chronicle.Storage.Compliance;

namespace Cratis.Chronicle.Compliance.GDPR.for_PIICompliancePropertyValueHandler.when_reporting_erasure;

public class for_a_stored_future : given.a_property_handler
{
    void Establish()
    {
        _encryption.IsEncrypted(Arg.Any<byte[]>()).Returns(true);
        _keyStore.TryGetLatestFor(EventStoreName.NotSet, EventStoreNamespaceName.NotSet, Identifier).Returns(Task.FromResult<EncryptionKeyAtRevision?>(null));
    }

    [Fact]
    public async Task should_report_a_recorded_erasure_without_creating_a_key()
    {
        _keyStore.GetErasureForRelease(EventStoreName.NotSet, EventStoreNamespaceName.NotSet, Identifier).Returns(new EncryptionKeyErasure(1, [], true));

        var (value, isErased) = await Release();

        isErased.ShouldBeTrue();
        value.ToString().ShouldEqual(string.Empty);
        _encryption.DidNotReceive().GenerateKey();
    }

    [Fact]
    public async Task should_fail_instead_of_returning_an_empty_value_when_the_key_is_missing_without_erasure()
    {
        await Assert.ThrowsAsync<MissingEncryptionKey>(Release);

        _encryption.DidNotReceive().GenerateKey();
    }

    async Task<(JsonNode Value, bool IsErased)> Release()
    {
        using var scope = new StoredFutureReleaseScope();
        return await _handler.ReleaseReportingErasure(EventStoreName.NotSet, EventStoreNamespaceName.NotSet, Identifier, JsonValue.Create(Convert.ToBase64String(new byte[256])));
    }
}
