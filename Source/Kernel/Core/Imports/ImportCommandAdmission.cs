// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Claims;
using Cratis.Arc.Commands;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Security;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.Imports;

/// <summary>Passes kernel-validated admission evidence from the authorization filter to the import closing handler in the same command scope.</summary>
/// <param name="options">The kernel configuration.</param>
internal sealed class ImportCommandAdmission(IOptions<ChronicleOptions> options)
{
    CompleteImport? _command;
    PrincipalKey? _caller;
    ImportAdmission? _basis;

    /// <summary>Gets evidence for the same command instance that was admitted.</summary>
    /// <param name="command">The command being handled.</param>
    /// <returns>The qualified caller and admission basis, if captured.</returns>
    internal (PrincipalKey? Caller, ImportAdmission? Basis) For(CompleteImport command) =>
        ReferenceEquals(_command, command) ? (_caller, _basis) : default;

    /// <summary>Applies the scoped append decision and captures its admission basis.</summary>
    /// <param name="context">The closing command's context.</param>
    /// <param name="caller">The principal selected for authorization.</param>
    /// <param name="store">The import's event store.</param>
    /// <param name="namespace">The import's namespace.</param>
    /// <param name="trustedInProcess">Whether the command arrived in a trusted in-process host without a remote caller.</param>
    /// <returns>A refusal or null if the command may continue.</returns>
    internal async Task<CommandResult> Authorize(CommandContext context, ClaimsPrincipal? caller, string store, string? @namespace, bool trustedInProcess)
    {
        _command = null;
        if (trustedInProcess)
        {
            Record(context, null, ImportAdmission.TrustedInProcess);
            return null!;
        }

        var (permitted, _, decision) = await StoreCapabilityDecision.DecideCapability(
            context.ServiceProvider!, caller, WellKnownCapabilities.AppendEventStore.Value, store, @namespace);
        if (!permitted) return CommandResult.Unauthorized(context.CorrelationId, StoreEntitlementCommandFilter.Refused);

        var basis = decision switch
        {
            { ByExternalAdministrator: true } => ImportAdmission.Administrator,
            { Reason: AuthorizationReason.Granted } => ImportAdmission.ExplicitGrant,
            _ => (ImportAdmission?)null
        };
        Record(context, PrincipalKey.From(caller, options.Value.Authentication), basis);
        return null!;
    }

    void Record(CommandContext context, PrincipalKey? caller, ImportAdmission? basis)
    {
        _caller = caller;
        _basis = basis;
        _command = (CompleteImport)context.Command;
    }
}
