// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.Webhooks;

/// <summary>
/// Represents which properties have changed in a webhook definition.
/// </summary>
/// <param name="EventTypesChanged">Whether event types changed.</param>
/// <param name="TargetUrlChanged">Whether target URL changed.</param>
/// <param name="TargetHeadersChanged">Whether target headers changed.</param>
/// <param name="AuthorizationChanged">Whether authorization changed.</param>
/// <param name="IsReplayableChanged">Whether IsReplayable changed.</param>
/// <param name="IsActiveChanged">Whether IsActive changed.</param>
/// <param name="OwnerChanged">Whether Owner changed.</param>
/// <param name="EventSequenceIdChanged">Whether EventSequenceId changed.</param>
public record WebhookDefinitionChangedProperties(
    bool EventTypesChanged,
    bool TargetUrlChanged,
    bool TargetHeadersChanged,
    bool AuthorizationChanged,
    bool IsReplayableChanged,
    bool IsActiveChanged,
    bool OwnerChanged,
    bool EventSequenceIdChanged)
{
    /// <summary>
    /// Gets whether the generation delivery policy changed.
    /// </summary>
    public bool GenerationDeliveryChanged { get; init; }

    /// <summary>
    /// Gets whether the signing policy changed.
    /// </summary>
    public bool SigningChanged { get; init; }

    /// <summary>
    /// Gets whether the authorization change only adds authorization to a webhook that had none, or a scope to OAuth authorization that had none.
    /// </summary>
    /// <remarks>
    /// The first registration does this too: the webhook is recorded before its authorization, and the OAuth client before its scope.
    /// </remarks>
    public bool AuthorizationAdded { get; init; }

    /// <summary>
    /// Gets whether the changes affect which events are delivered.
    /// </summary>
    public bool AffectsDeliveredEvents => HasTargetChanges() || HasSubscriptionChanges();

    bool HasTargetChanges() => TargetUrlChanged || TargetHeadersChanged || (AuthorizationChanged && !AuthorizationAdded);

    bool HasSubscriptionChanges() => EventTypesChanged || IsReplayableChanged || IsActiveChanged ||
        OwnerChanged || EventSequenceIdChanged || GenerationDeliveryChanged;
}
