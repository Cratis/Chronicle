// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Federation;

/// <summary>
/// The dialer-side state of the session to the authority: the outbound connection this kernel keeps open after it was enrolled.
/// </summary>
/// <param name="Connected">Whether the session is open and at least one direction has exchanged successfully without a later denial.</param>
/// <param name="LastExchange">When a pull was last answered, an inbound batch was last delivered or a renewal last succeeded, or null when none has.</param>
/// <param name="LastError">The scrubbed error, never containing a secret. A successful exchange clears it only if neither direction remains denied.</param>
/// <param name="PullDenied">Whether the authority refused the pull direction without a later successful pull exchange.</param>
/// <param name="ServeDenied">Whether the authority refused the serve direction without a later successful serve exchange.</param>
[GenerateSerializer]
[Alias("Cratis.Chronicle.Federation.FederationDialStatus")]
public record FederationDialStatus([property: Id(0)] bool Connected, [property: Id(1)] DateTimeOffset? LastExchange, [property: Id(2)] string? LastError, [property: Id(3)] bool PullDenied = false, [property: Id(4)] bool ServeDenied = false)
{
    /// <summary>
    /// Gets the initial status before either direction has exchanged or been denied.
    /// </summary>
    public static FederationDialStatus None { get; } = new(false, null, null);

    /// <summary>
    /// Gets whether the authority refused at least one direction without a later successful exchange in that direction.
    /// </summary>
    public bool Denied => PullDenied || ServeDenied;

    /// <summary>
    /// Gets whether the pull direction has exchanged or been denied.
    /// </summary>
    [Id(5)]
    internal bool PullSeen { get; init; }

    /// <summary>
    /// Gets whether the serve direction has exchanged or been denied.
    /// </summary>
    [Id(6)]
    internal bool ServeSeen { get; init; }
}
