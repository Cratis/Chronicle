// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Configuration;

/// <summary>
/// Represents the configuration of an authority this kernel trusts but does not run: an operator product that issues the
/// certificates of the peers that dial this kernel.
/// </summary>
/// <remarks>
/// With a trust root configured, a peer is admitted when its client certificate chains to the root and its identity names the
/// <see cref="Domain"/>, and its policy then decides what it may do. The kernel keeps no registry of what the authority issued, so
/// a certificate stops working by expiring, by the authority refusing to renew it, or by the policy of its subject being suspended or
/// revoked. Nothing changes for a kernel that does not configure it, and the certificates of its own hosted authority keep working.
/// </remarks>
public class FederationTrustOptions
{
    /// <summary>
    /// Gets or inits the path to the certificate of the authority root, as PEM or DER. The file is read again when it changes.
    /// </summary>
    public string? RootPath { get; init; }

    /// <summary>
    /// Gets or inits the trust domain the identities of admitted peers must name. Required with <see cref="RootPath"/>.
    /// </summary>
    public string Domain { get; init; } = string.Empty;

    /// <summary>
    /// Gets whether a trust root is configured.
    /// </summary>
    public bool IsConfigured => !string.IsNullOrEmpty(RootPath);
}
