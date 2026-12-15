// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Storage.Namespaces;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces;

/// <summary>
/// Stores complete lifecycle tombstones using a single atomic insert or revision-conditional update.
/// </summary>
/// <param name="open">Opens the event-store context, never the removable namespace context.</param>
public sealed class NamespaceLifecycleStorage(Func<Task<DbContextScope<EventStoreDbContext>>> open) : INamespaceLifecycleStorage
{
    static readonly JsonSerializerOptions _payloadOptions = new()
    {
        TypeInfoResolver = new DefaultJsonTypeInfoResolver { Modifiers = { OmitUnusedLocation } }
    };

    /// <inheritdoc/>
    /// <remarks>SQL cannot reserve separate locations until ownership discovery resolves routed lifecycle placements.</remarks>
    public bool SeparatesRecreatedData => false;

    /// <inheritdoc/>
    public async Task<NamespaceLifecycle?> Get(EventStoreNamespaceName name)
    {
        await using var scope = await open();
        return await Read(scope.DbContext, name);
    }

    /// <inheritdoc/>
    public async Task<bool> TryWrite(EventStoreNamespaceName name, long? expectedRevision, NamespaceLifecycle next)
    {
        if (next.Revision != (expectedRevision ?? 0) + 1 || !name.Value.Equals(next.Namespace.Value, StringComparison.OrdinalIgnoreCase)) return false;
        var key = Key(name);
        var payload = JsonSerializer.Serialize(next, _payloadOptions);
        await using var scope = await open();
        var rows = scope.DbContext.Set<NamespaceLifecycleRow>();
        if (expectedRevision is not null)
        {
            return await rows.Where(row => row.NameKey == key && row.Revision == expectedRevision.Value)
                .ExecuteUpdateAsync(set => set.SetProperty(row => row.Revision, next.Revision).SetProperty(row => row.Payload, payload)) == 1;
        }
        rows.Add(new() { NameKey = key, Revision = next.Revision, Payload = payload });
        try
        {
            await scope.DbContext.SaveChangesAsync();
            return true;
        }
        catch (DbUpdateException error) when (error.IsUniqueViolation())
        {
            return false;
        }
    }

    /// <summary>Reads the retained lifecycle through an existing event-store context.</summary>
    /// <param name="context">The event-store context.</param>
    /// <param name="name">The logical namespace.</param>
    /// <returns>The lifecycle, if one exists.</returns>
    /// <exception cref="InvalidOperationException">The stored payload is invalid.</exception>
    internal static async Task<NamespaceLifecycle?> Read(EventStoreDbContext context, EventStoreNamespaceName name)
    {
        var key = Key(name);
        var row = await context.Set<NamespaceLifecycleRow>().AsNoTracking().SingleOrDefaultAsync(row => row.NameKey == key);
        if (row is null)
        {
            return null;
        }

        return JsonSerializer.Deserialize<NamespaceLifecycle>(row.Payload, _payloadOptions)
            ?? throw new InvalidOperationException("The namespace lifecycle record is invalid.");
    }

    static void OmitUnusedLocation(JsonTypeInfo type)
    {
        if (type.Type != typeof(NamespaceLifecycle)) return;
        foreach (var property in type.Properties)
        {
            if (property.Name == nameof(NamespaceLifecycle.StorageName)) property.ShouldSerialize = static (_, value) => value is not null;
            if (property.Name == nameof(NamespaceLifecycle.DataGeneration)) property.ShouldSerialize = static (_, value) => value is long generation && generation != 0;
        }
    }

    static byte[] Key(EventStoreNamespaceName name) => Encoding.UTF8.GetBytes(name.Value.ToUpperInvariant());
}
