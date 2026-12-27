// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.Compliance;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.given;

/// <summary>
/// Makes protecting the content of events fail the way the metadata manager reports a failure of the key store.
/// </summary>
internal static class KeyFenceFailures
{
    /// <summary>
    /// Gets a fence whose store did not answer.
    /// </summary>
    internal static EncryptionKeyFenceUnavailable Temporary => EncryptionKeyFenceUnavailable.Temporarily("subject", new TimeoutException("The key store did not answer."));

    /// <summary>
    /// Fails protecting the content for the subjects that have a failure.
    /// </summary>
    /// <param name="manager">The substituted manager.</param>
    /// <param name="failureFor">Gives the failure for a subject, or null when its key store answers.</param>
    internal static void FailProtectionFor(this IJsonSchemaMetadataManager manager, Func<string, Exception?> failureFor)
    {
        manager.Apply(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), Arg.Any<JsonSchema>(), Arg.Any<string>(), Arg.Any<JsonObject>())
            .Returns(call => failureFor(call.Arg<string>()) is { } failure
                ? Task.FromException<JsonObject>(Reported(failure, call.Arg<string>()))
                : Task.FromResult(new JsonObject()));
        manager.ApplyReportingKeys(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), Arg.Any<JsonSchema>(), Arg.Any<string>(), Arg.Any<JsonObject>())
            .Returns(call => failureFor(call.Arg<string>()) is { } failure
                ? Task.FromException<(JsonObject, IReadOnlyList<ProtectedValueUse>)>(Reported(failure, call.Arg<string>()))
                : Task.FromResult<(JsonObject, IReadOnlyList<ProtectedValueUse>)>((new JsonObject(), [])));
    }

    static SchemaMetadataActionFailed Reported(Exception failure, string subject) => new("encrypt", "name", subject, failure);
}
