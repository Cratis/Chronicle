// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Setup.Serialization;
using Microsoft.Extensions.DependencyInjection;
using Orleans.Serialization;

namespace Cratis.Chronicle.Branches.for_BranchStorageRemovalFailed;

public class when_crossing_the_orleans_codec : Specification
{
    Exception _result = null!;

    async Task Because()
    {
        var services = new ServiceCollection();
        services.AddSerializer(_ => { });
        services.AddExceptionSerialization();
        await using var provider = services.BuildServiceProvider();
        var serializer = provider.GetRequiredService<Serializer>();
        Exception original = new BranchStorageRemovalFailed("tenant+branch", [new InvalidOperationException("the collection could not be dropped")]);
        _result = serializer.Deserialize<Exception>(serializer.SerializeToArray(original))!;
    }

    [Fact] void should_arrive_as_the_same_type() => _result.ShouldBeOfExactType<BranchStorageRemovalFailed>();
    [Fact] void should_keep_the_scoped_namespace() => ((BranchStorageRemovalFailed)_result).ScopedNamespace.ShouldEqual("tenant+branch");
}
