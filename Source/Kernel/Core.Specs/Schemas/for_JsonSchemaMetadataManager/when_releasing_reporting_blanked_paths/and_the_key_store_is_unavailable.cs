// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Compliance;

namespace Cratis.Chronicle.Schemas.for_JsonSchemaMetadataManager.when_releasing_reporting_blanked_paths;

public class and_the_key_store_is_unavailable : given.a_protected_value
{
    JsonSchemaMetadataManager _manager;
    Exception _exception;

    void Establish() => _manager = _protection.ManagerWithUnreadableKeys(new EncryptionKeyStorageUnavailable(Person, [new TimeoutException()]));

    async Task Because() => _exception = await Catch.Exception(async () => await _manager.ReleaseReportingBlankedPaths("store", "ns", _schema, Person, _stored));

    [Fact] void should_fail_the_release() => _exception.ShouldNotBeNull();
    [Fact] void should_not_name_the_subject() => _exception.ToString().ShouldNotContain(Person);
}
