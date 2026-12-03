// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB;

/// <summary>
/// Prepares settings for MongoDB clients created by the kernel.
/// </summary>
internal static class MongoDBClientSettingsPreparation
{
    /// <summary>
    /// The default application name for kernel storage clients.
    /// </summary>
    internal const string KernelStorage = "Cratis.Chronicle.Storage";

    /// <summary>
    /// The default application name for the Orleans provider client.
    /// </summary>
    internal const string OrleansProvider = "Cratis.Chronicle.Orleans";

    /// <summary>
    /// The default application name for named sink clients.
    /// </summary>
    internal const string NamedSink = "Cratis.Chronicle.NamedSink";

    /// <summary>
    /// Makes a client-specific copy, supplying a default application name only when none is configured.
    /// </summary>
    /// <param name="settings">The original settings.</param>
    /// <param name="defaultApplicationName">The application name to use when one was not configured.</param>
    /// <returns>The settings for the new client.</returns>
    internal static MongoClientSettings Prepare(MongoClientSettings settings, string defaultApplicationName)
    {
        var clientSettings = settings.Clone();
        clientSettings.ApplicationName ??= defaultApplicationName;
        return clientSettings;
    }
}
