// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.Compliance;
using Microsoft.Extensions.Logging;
using NSubstitute.ExceptionExtensions;

namespace Cratis.Chronicle.Events.for_EventGenerationRelease.when_releasing;

public class and_the_key_store_cannot_answer_outside_the_kernel : given.a_release_boundary
{
    Exception _failure;

    void Establish() =>
        _metadata.ReleaseReportingErasedPropertiesForDelivery(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), Arg.Any<JsonSchema>(), Arg.Any<string>(), Arg.Any<JsonObject>())
            .ThrowsAsync(new EncryptionKeyStoreNotResponding("subject-42", new TimeoutException()));

    async Task Because() => _failure = await Catch.Exception(() => _release.ReleaseForDelivery(_event.Context.EventStore, [_pin], _schemas, [_event]));

    [Fact] void should_hold_the_delivery() => _failure.ShouldBeOfExactType<ProtectedContentUnavailable>();
    [Fact] void should_warn_with_the_types_of_the_causes() => _complianceLogger.Count(LogLevel.Warning, $"{nameof(EncryptionKeyStoreNotResponding)} -> {nameof(TimeoutException)}").ShouldEqual(1);
    [Fact] void should_warn_only_once() => (_complianceLogger.Warnings + _logger.Warnings).ShouldEqual(1);
    [Fact] void should_keep_the_subject_out_of_the_log() => (_complianceLogger.Contains("subject-42") || _logger.Contains("subject-42")).ShouldBeFalse();
    [Fact] void should_keep_the_subject_out_of_the_failure() => _failure.ToString().Contains("subject-42", StringComparison.Ordinal).ShouldBeFalse();
}
