// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Commands.ModelBound;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Imports;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Grpc;
using Cratis.Chronicle.Security;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.Imports;

/// <summary>
/// Represents the command for closing an import's staging and committing it.
/// </summary>
/// <param name="EventStore">The event store the import belongs to.</param>
/// <param name="Namespace">The namespace within the event store.</param>
/// <param name="ImportId">The identifier of the import.</param>
/// <param name="ExpectedChunks">How many chunks the client added; the import fails when staging holds a different number.</param>
/// <param name="ExpectedEvents">How many events the client added; the import fails when staging holds a different number.</param>
/// <remarks>
/// When the counts hold, the import is validated against the constraints as a whole and committed by a job; this
/// returns as soon as that job starts. Observe the import to follow it to completion.
/// </remarks>
[StoreAccess(StoreAccess.Append)]
[Command]
[BelongsTo(WellKnownServices.Imports)]
public record CompleteImport(
    EventStoreName EventStore,
    EventStoreNamespaceName Namespace,
    ImportId ImportId,
    int ExpectedChunks,
    long ExpectedEvents)
{
    /// <summary>
    /// Handles the command.
    /// </summary>
    /// <param name="grainFactory">The <see cref="IGrainFactory"/>.</param>
    /// <param name="services">The kernel command services.</param>
    /// <returns>The <see cref="ImportStatus"/>.</returns>
    public async Task<ImportStatus> Handle(IGrainFactory grainFactory, IServiceProvider services)
    {
        var key = new ImportKey(EventStore, Namespace, ImportId);
        var import = grainFactory.GetGrain<IImport>(key);
        var authentication = services.GetRequiredService<IOptions<ChronicleOptions>>().Value.Authentication;
        var result = authentication.EnforceStoreEntitlements
            ? await import.Complete(ExpectedChunks, ExpectedEvents, PrincipalKey.From(services.GetService<IHttpContextAccessor>()?.HttpContext?.User, authentication))
            : await import.Complete(ExpectedChunks, ExpectedEvents);
        return result.ToStatus(key.ImportId);
    }
}
