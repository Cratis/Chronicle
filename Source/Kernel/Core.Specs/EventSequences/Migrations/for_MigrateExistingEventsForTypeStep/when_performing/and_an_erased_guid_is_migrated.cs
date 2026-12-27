// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.EventSequences.Migrations.for_MigrateExistingEventsForTypeStep.when_performing;

public class and_an_erased_guid_is_migrated : given.protected_events
{
    protected override string SourceSchemaJson => """{"type":"object","properties":{"name":{"type":"string","format":"guid","compliance":[{"metadataType":"PII","details":""}]}}}""";
    protected override string SourceContentJson => """{"name":"6936c08e-530d-4fa7-a642-1aa69fbd2e6f"}""";
    protected override string TargetSchemaJson => """{"type":"object","properties":{"renamed":{"type":"string","format":"guid","compliance":[{"metadataType":"PII","details":""}]}}}""";
    protected override string MigrationSuffix => string.Empty;

    async Task Establish()
    {
        await _keys.RecordErasureFor(Store, Namespace, "erased-owner");
        await _keys.DeleteFor(Store, Namespace, "erased-owner");
    }

    async Task Because() => await Perform();

    [Fact] void should_give_the_migration_a_readable_guid() => _migrationInputs[0].ShouldEqual(Guid.Empty.ToString());
    [Fact] void should_store_the_erased_marker_in_the_new_generation() => Target(1)["renamed"]!.GetValue<string>().ShouldEqual(string.Empty);
    [Fact] async Task should_not_create_a_key() => (await _keys.TryGetFor(Store, Namespace, "erased-owner")).ShouldBeNull();
}
