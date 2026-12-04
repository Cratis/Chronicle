// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Properties;

namespace Cratis.Chronicle.Storage.InMemory.Projections.for_ProjectionFuturesStorage;

public class when_saving_a_future : Specification
{
    [Theory]
    [InlineData(null)]
    [InlineData("42")]
    public async Task should_preserve_the_optional_canonical_key(string? canonicalParentKey)
    {
        var storage = new ProjectionFuturesStorage();
        var future = new ProjectionFuture(
            ProjectionFutureId.New(),
            "projection",
            new AppendedEvent(EventContext.Empty, new ExpandoObject()),
            "parents",
            "children",
            "id",
            "id",
            new Key(42, ArrayIndexers.NoIndexers),
            DateTimeOffset.UtcNow)
        {
            CanonicalParentKey = canonicalParentKey
        };

        await storage.Save(future.ProjectionId, future);

        (await storage.GetForProjection(future.ProjectionId)).Single().CanonicalParentKey.ShouldEqual(canonicalParentKey);
    }
}
