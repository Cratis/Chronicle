// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Compliance;
using Cratis.Chronicle.Compliance.GDPR;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Json;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.ProtectedValues;
using Cratis.Chronicle.ReadModels;
using Cratis.Chronicle.Releases;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.Compliance;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps.for_EncryptChangeset.given;

/// <summary>
/// Real-encryption harness: two compliance subjects write into one materialized read model instance, one event at a time,
/// each event starting from the stored (protected) state released the way DecryptInitialState does.
/// </summary>
public class two_subjects_writing_one_read_model : Specification
{
    protected const string DocumentKey = "document-1";
    protected const string SubjectA = "person-a";
    protected const string SubjectB = "person-b";
    protected const string NameOfA = "Ada Lovelace";
    protected const string TickOfB = "tick-by-b";

    protected InMemoryEncryptionKeyStorage _keyStorage;
    protected ReadModelsCompliance _compliance;
    protected EncryptChangeset _step;
    protected IProjection _projection;
    protected JsonSchema _schema;
    protected ObjectComparer _objectComparer;
    protected IClusterReleases _releases;

    protected virtual string SchemaJson => """
        {
          "type": "object",
          "properties": {
            "profile": {
              "type": "object",
              "properties": {
                "name": { "type": "string", "compliance": [ { "metadataType": "PII", "details": "" } ] },
                "tick": { "type": "string", "compliance": [ { "metadataType": "PII", "details": "" } ] }
              }
            },
            "contacts": {
              "type": "array",
              "items": {
                "type": "object",
                "properties": {
                  "contactId": { "type": "string" },
                  "name": { "type": "string", "compliance": [ { "metadataType": "PII", "details": "" } ] }
                }
              }
            }
          }
        }
        """;

    async Task Establish()
    {
        _schema = await JsonSchema.FromJsonAsync(SchemaJson);
        _keyStorage = new InMemoryEncryptionKeyStorage();
        var encryption = new Encryption();
        var provisioner = new ManagedEncryptionKeyProvisioner(_keyStorage, encryption);
        var manager = new JsonSchemaMetadataManager(
            new KnownInstancesOf<IJsonSchemaMetadataValueHandler>(
                new PIICompliancePropertyValueHandler(provisioner, _keyStorage, encryption)),
            NullLogger<JsonSchemaMetadataManager>.Instance);
        _compliance = new ReadModelsCompliance(manager, new ExpandoObjectConverter(new TypeFormats()));
        _objectComparer = new ObjectComparer();
        _releases = Substitute.For<IClusterReleases>();
        _releases.Summarize().Returns(new ClusterReleaseSummary([(ClusterReleaseBoundary.NestedReadModelSubjects, 1)], 0, 0));
        _step = new EncryptChangeset(_compliance, _objectComparer, "test-store", "test-namespace", _releases);
        _projection = Substitute.For<IProjection>();
        _projection.TargetReadModelSchema.Returns(_schema);
    }

    /// <summary>
    /// Processes one event by <paramref name="subject"/> against the stored state and returns the new protected state.
    /// </summary>
    /// <param name="stored">The stored protected state, or null for a new instance.</param>
    /// <param name="subject">The event's compliance subject.</param>
    /// <param name="operation">The projection operation type.</param>
    /// <param name="write">Mutates the released current state and returns the changes the projection would record.</param>
    /// <returns>The protected state.</returns>
    protected async Task<ExpandoObject> Process(
        ExpandoObject? stored,
        string subject,
        ProjectionOperationType operation,
        Func<ExpandoObject, IChangeset<AppendedEvent, ExpandoObject>, Task> write)
    {
        var initial = new ExpandoObject();
        if (stored is not null)
        {
            var storedValues = (IDictionary<string, object?>)stored;
            initial = await _compliance.Release("test-store", "test-namespace", _schema, stored);
            var initialValues = (IDictionary<string, object?>)initial;
            initialValues[WellKnownProperties.Subject] = storedValues[WellKnownProperties.Subject];
            if (storedValues.TryGetValue(WellKnownProperties.Subjects, out var subjects))
            {
                initialValues[WellKnownProperties.Subjects] = subjects;
            }
        }

        var @event = new AppendedEvent(
            EventContext.From(
                "test-store",
                "test-namespace",
                EventType.Unknown,
                EventSourceType.Default,
                DocumentKey,
                EventStreamType.All,
                EventStreamId.Default,
                EventSequenceNumber.First,
                CorrelationId.NotSet,
                subject: (Subject)subject),
            new ExpandoObject());
        var changeset = new Changeset<AppendedEvent, ExpandoObject>(_objectComparer, @event, initial);
        await write(initial, changeset);
        var context = new ProjectionEventContext(new Key(DocumentKey, ArrayIndexers.NoIndexers), @event, changeset, operation, operation == ProjectionOperationType.Join);
        await _step.Perform(_projection, context);
        return context.ProtectedState!;
    }

    protected async Task<string> ReleasedValue(ExpandoObject stored, string path)
    {
        var released = await _compliance.Release("test-store", "test-namespace", _schema, stored);
        return new PropertyPath(path).GetValue(released, ArrayIndexers.NoIndexers)?.ToString() ?? string.Empty;
    }

    protected static void Set(ExpandoObject state, string path, object value) =>
        new PropertyPath(path).SetValue(state, value, ArrayIndexers.NoIndexers);
}
