// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.MongoDB;
using Cratis.Chronicle.Concepts.Sinks;
using MongoDB.Bson.Serialization;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks;

/// <summary>
/// Represents the class map for <see cref="SinkDefinition"/>.
/// </summary>
/// <remarks>
/// The external service target is omitted when absent so that the stored document of every other sink is unchanged
/// and kernels from before external service sinks read and write the same documents.
/// </remarks>
public class SinkDefinitionClassMap : IBsonClassMapFor<SinkDefinition>
{
    /// <inheritdoc/>
    public void Configure(BsonClassMap<SinkDefinition> classMap)
    {
        classMap.AutoMap();
        classMap.GetMemberMap(_ => _.ExternalService).SetIgnoreIfNull(true);
    }
}
