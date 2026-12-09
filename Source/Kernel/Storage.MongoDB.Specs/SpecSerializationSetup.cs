// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc;
using Cratis.Arc.MongoDB;
using Cratis.Chronicle.Storage.MongoDB.Events.Constraints;
using Cratis.Chronicle.Storage.MongoDB.Serializers;
using Microsoft.Extensions.DependencyInjection;
using MongoDB.Bson.Serialization;

namespace Cratis.Chronicle.Storage.MongoDB;

/// <summary>
/// Registers the same MongoDB serialization the real server uses, once, before any spec runs.
/// </summary>
/// <remarks>
/// The setup is invoked by <see cref="MongoDBTestFramework"/>. At that point all module initializers in the spec
/// assembly have completed, including the generated type-discovery provider registration. Calling Arc's public
/// composition APIs can therefore initialize the process-wide type universe, derived types, conventions, providers,
/// and class maps from the complete generated discovery graph rather than freezing a hand-built subset.
/// <para>
/// The kernel's Chronicle-specific providers are registered in addition to Arc's canonical initialization.
/// <see cref="ConstraintDefinitionSerializationProvider"/> upgrades older constraint definitions and
/// <see cref="JsonElementSerializationProvider"/> preserves JSON property values.
/// </para>
/// </remarks>
internal static class SpecSerializationSetup
{
    static readonly Lazy<bool> _initialization = new(InitializeCore);

    /// <summary>
    /// Registers the server's MongoDB serialization conventions, providers and class maps.
    /// </summary>
    internal static void Initialize() => _ = _initialization.Value;

    /// <summary>
    /// Configures the MongoDB builder the way the server does.
    /// </summary>
    /// <param name="builder">The <see cref="IMongoDBBuilder"/> to configure.</param>
    /// <remarks>
    /// Arc keeps the naming policy in process-wide state, and element names are decided from it whenever a class map is
    /// first built. A specification that adds MongoDB without the server's policy would replace it for every class map built
    /// after it, so specifications that add MongoDB use this.
    /// </remarks>
    internal static void ConfigureLikeTheServer(IMongoDBBuilder builder) => builder.WithCamelCaseNamingPolicy();

    static bool InitializeCore()
    {
        var services = new ServiceCollection();
        services.AddCratisArcCore();
        services.AddCratisMongoDB(configureMongoDB: ConfigureLikeTheServer);
        BsonSerializer.RegisterSerializationProvider(new ConstraintDefinitionSerializationProvider());
        BsonSerializer.RegisterSerializationProvider(new JsonElementSerializationProvider());
        return true;
    }
}
