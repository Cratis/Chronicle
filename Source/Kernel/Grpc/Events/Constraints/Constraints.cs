// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events.Constraints;
using Cratis.Chronicle.Contracts.Events.Constraints;
using Cratis.Chronicle.Registrations;
using Cratis.Chronicle.Registrations.Telemetry;
using Cratis.Chronicle.Security;
using Microsoft.AspNetCore.Http;

namespace Cratis.Chronicle.Services.Events.Constraints;

/// <summary>
/// Represents the service for working with constraints.
/// </summary>
/// <param name="grainFactory">The <see cref="IGrainFactory"/> to use.</param>
/// <param name="httpContextAccessor">The current request accessor.</param>
/// <param name="telemetry">The optional registration metrics recorder.</param>
internal sealed class Constraints(IGrainFactory grainFactory, IHttpContextAccessor? httpContextAccessor = null, IRegistrationTelemetry? telemetry = null) : IConstraints
{
    /// <inheritdoc/>
    public async Task Register(RegisterConstraintsRequest request)
    {
        using var duration = RegistrationTelemetry.StartDuration(telemetry, RegistrationKind.Constraints);
        telemetry?.Received(RegistrationKind.Constraints, request.Constraints.Count);
        try
        {
            await SystemStoreGuard.EnsureNotSystemFromRequest(httpContextAccessor?.HttpContext, new(request.EventStore), StoreAccess.Manage);
        }
        catch
        {
            telemetry?.Outcome(RegistrationKind.Constraints, KernelRegistrationOutcome.Refused);
            throw;
        }

        var key = new ConstraintsKey(request.EventStore);
        var grain = grainFactory.GetGrain<Chronicle.Events.Constraints.IConstraints>(key);

        var constraints = request.Constraints.Select(_ => _.ToChronicle()).ToArray();
        using var route = RegistrationRoute.Enter(RegistrationRoute.Origin.Client, RegistrationKind.Constraints);
        await grain.Register(constraints);
    }
}
