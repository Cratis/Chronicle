// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Chronicle.Setup.Execution;
using Cratis.Chronicle.Storage.Sinks;
using Microsoft.Extensions.DependencyInjection;
using Orleans.Serialization;

namespace Cratis.Chronicle.Setup.Serialization.for_JsonSerializedTypes;

public class when_round_tripping_a_marked_bulk_window_through_orleans : Specification
{
    Exception _restored = null!;

    async Task Because()
    {
        var context = Substitute.For<IIncomingGrainCallContext>();
        context.Invoke().Returns(Task.FromException(new BulkWindowHasFailedWrites()));
        var filtered = await Catch.Exception(() => new SerializableFailureIncomingCallFilter().Invoke(context))
            ?? throw new InvalidOperationException("The call did not fail");

        var services = new ServiceCollection();
        services.AddExceptionSerialization();
        services.AddSerializer(builder => builder.AddJsonSerializer(JsonSerializedTypes.Includes, new JsonSerializerOptions()));
        await using var provider = services.BuildServiceProvider();
        var serializer = provider.GetRequiredService<Serializer>();
        _restored = serializer.Deserialize<Exception>(serializer.SerializeToArray(filtered));
    }

    [Fact] void should_keep_the_exact_type() => _restored.ShouldBeOfExactType<BulkWindowHasFailedWrites>();
}
