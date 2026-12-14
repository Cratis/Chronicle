// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.ScheduledAppends;
using Cratis.Chronicle.Storage.Sql.EventStores.ScheduledAppends;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.ScheduledAppends.for_ScheduledAppendsStorage.given;

public class a_scheduled_appends_storage : Namespaces.given.a_migrated_namespace_database
{
    protected static readonly DateTimeOffset _now = DateTimeOffset.UnixEpoch.AddDays(100);

    protected ScheduledAppendsStorage<NamespaceDbContext> NewStorage() => new(() => _database.Namespace(_eventStore, _namespace));

    protected static ScheduledAppend Schedule(string key = "trial:1", string fingerprint = "a", DateTimeOffset? due = default) =>
        new("log", key, 0, "vessel-1", "trial-ended+1", due ?? _now, "{\"event\":1}", fingerprint, ScheduledAppendState.Pending, _now);
}
