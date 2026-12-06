// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Imports;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Security;

namespace Cratis.Chronicle.Imports;

/// <summary>Decides whether a background append can continue under the recorded admission basis.</summary>
internal static class ImportAppendAuthorization
{
    /// <summary>Rechecks grants on each append attempt when entitlement enforcement is on.</summary>
    /// <param name="authentication">The current authentication configuration.</param>
    /// <param name="key">The import's key and authorization scope.</param>
    /// <param name="state">The persisted step state carrying the admission evidence.</param>
    /// <param name="entitlements">The local grant snapshot, if available.</param>
    /// <returns>Whether the append may proceed.</returns>
    internal static bool Permits(Authentication authentication, ImportKey key, ImportEventsStepState state, IStoreEntitlementsCache? entitlements) =>
        !authentication.EnforceStoreEntitlements || state.Admission switch
        {
            ImportAdmission.Administrator or ImportAdmission.TrustedInProcess => true,
            ImportAdmission.ExplicitGrant or null => HasGrant(key, state.Caller, entitlements),
            _ => false
        };

    static bool HasGrant(ImportKey key, PrincipalKey? caller, IStoreEntitlementsCache? entitlements) =>
        caller is { IsUnidentified: false } holder && !string.IsNullOrEmpty(holder.Subject) &&
        entitlements is { IsFresh: true } && entitlements.Snapshot.Allows(holder, key.EventStore, key.Namespace, StoreAccess.Append);
}
