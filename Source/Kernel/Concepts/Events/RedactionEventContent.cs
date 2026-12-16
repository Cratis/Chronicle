// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using System.Globalization;
using Cratis.Chronicle.Concepts.Auditing;
using Cratis.Chronicle.Concepts.Identities;

namespace Cratis.Chronicle.Concepts.Events;

/// <summary>
/// Represents the content of a redaction event.
/// </summary>
/// <param name="Reason">The reason for redaction.</param>
/// <param name="OriginalEventType">The original type the redaction is for.</param>
/// <param name="Occurred">When the original event occurred.</param>
/// <param name="CorrelationId">The original event's correlation identifier.</param>
/// <param name="Causation">The original causation types and times, without property values.</param>
/// <param name="CausedBy">The original caused-by identity chain.</param>
/// <param name="ImportId">The import identifier of an <see cref="CausationType.Import"/> causation, kept so an import can recover redacted events.</param>
/// <param name="ImportEventIndex">The index of the event in its import, kept alongside <paramref name="ImportId"/>.</param>
public record RedactionEventContent(
    RedactionReason Reason,
    EventTypeId OriginalEventType,
    DateTimeOffset Occurred,
    CorrelationId CorrelationId,
    IEnumerable<Causation> Causation,
    IEnumerable<IdentityId> CausedBy,
    string? ImportId = null,
    string? ImportEventIndex = null)
{
    /// <summary>
    /// The payload field carrying <see cref="OriginalEventType"/>; present in every kernel-created redaction.
    /// </summary>
    public const string OriginalEventTypeField = "originalEventType";

    /// <summary>
    /// The payload field carrying <see cref="ImportId"/>.
    /// </summary>
    public const string ImportIdField = "importId";

    /// <summary>
    /// The payload field carrying <see cref="ImportEventIndex"/>.
    /// </summary>
    public const string ImportEventIndexField = "importEventIndex";

    /// <summary>
    /// Creates redaction content from the original event, discarding all causation property values.
    /// </summary>
    /// <param name="reason">The redaction reason.</param>
    /// <param name="originalEventType">The original event type.</param>
    /// <param name="occurred">When the original event occurred.</param>
    /// <param name="correlationId">The original correlation identifier.</param>
    /// <param name="causation">The original causation chain.</param>
    /// <param name="causedBy">The original caused-by identity chain.</param>
    /// <returns>Content with only the auditable, non-property causation metadata.</returns>
    public static RedactionEventContent FromOriginal(
        RedactionReason reason,
        EventTypeId originalEventType,
        DateTimeOffset occurred,
        CorrelationId correlationId,
        IEnumerable<Causation> causation,
        IEnumerable<IdentityId> causedBy)
    {
        var causes = causation.ToArray();
        var import = causes.FirstOrDefault(cause =>
            cause.Type == CausationType.Import &&
            cause.Properties.TryGetValue(ImportIdField, out var id) && Guid.TryParse(id, out _) &&
            cause.Properties.TryGetValue("eventIndex", out var index) &&
            long.TryParse(index, NumberStyles.None, CultureInfo.InvariantCulture, out _));
        return new(
            reason,
            originalEventType,
            occurred,
            correlationId,
            causes.Select(cause => new Causation(cause.Occurred, cause.Type, new Dictionary<string, string>())).ToArray(),
            causedBy.ToArray(),
            import is null ? null : Guid.Parse(import.Properties[ImportIdField]).ToString("D", CultureInfo.InvariantCulture),
            import is null ? null : long.Parse(import.Properties["eventIndex"], NumberStyles.None, CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture));
    }

    /// <summary>
    /// Builds the common stored payload, omitting the causation Properties field entirely.
    /// </summary>
    /// <returns>The redaction payload with camel-cased field names.</returns>
    public ExpandoObject ToPayload()
    {
        var payload = new ExpandoObject();
        var values = (IDictionary<string, object?>)payload;
        values["reason"] = Reason.Value;
        values[OriginalEventTypeField] = OriginalEventType.Value;
        values["occurred"] = Occurred;
        values["correlationId"] = CorrelationId.Value;
        values["causation"] = Causation.Select(cause => new { type = cause.Type.Value, occurred = cause.Occurred }).ToArray();
        values["causedBy"] = CausedBy.Select(identity => identity.ToString()).ToArray();
        if (ImportId is not null && ImportEventIndex is not null)
        {
            values[ImportIdField] = ImportId;
            values[ImportEventIndexField] = ImportEventIndex;
        }

        return payload;
    }
}
