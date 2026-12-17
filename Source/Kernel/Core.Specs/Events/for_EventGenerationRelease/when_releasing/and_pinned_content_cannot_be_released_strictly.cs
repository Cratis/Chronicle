// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Storage.Compliance;
using NSubstitute.ExceptionExtensions;

namespace Cratis.Chronicle.Events.for_EventGenerationRelease.when_releasing;

public class and_pinned_content_cannot_be_released_strictly : given.a_release_boundary
{
    Exception _failure;

    void Establish() => _metadata.ReleaseStrict(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), _schema, "person", Arg.Any<JsonObject>())
        .ThrowsAsync(new MissingEncryptionKey("person"));

    async Task Because() => _failure = await Catch.Exception(() => _release.ReleaseStrict("store", [_pin], _schemas, [_event]));

    [Fact] void should_fail_instead_of_returning_an_event() => _failure.ShouldBeOfExactType<MissingEncryptionKey>();
}
