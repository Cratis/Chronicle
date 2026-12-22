// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { DialogResult } from '@cratis/arc.react/dialogs';
import { Guid } from '@cratis/fundamentals';
import { Append } from 'Features/Sequences';
import { ObserveEventTypes } from 'Features/EventTypes';
import { EventTypeDetails } from 'Features/EventTypes';
import { Dialog } from '@cratis/components/Dialogs';
import { ObjectContentEditor } from '@cratis/components/ObjectContentEditor';
import { InputText } from 'primereact/inputtext';
import { Dropdown } from '@cratis/components/Dropdown';
import { Button } from '@cratis/components/Common';
import { useState, useEffect } from 'react';
import strings from 'Strings';
import { useParams } from 'react-router-dom';
import { type EventStoreAndNamespaceParams } from 'Shared';
import type { Json, JsonSchema } from '@cratis/components/types';
import { hasEmptyNullableValue, hasInvalidProvidedValue, hasMissingRequiredValue, omitEmptyNullableValues, stripNullableFormats } from 'Components/NullableFormat';

export const AppendEventDialog = () => {
    const params = useParams<EventStoreAndNamespaceParams>();
    const [appendEvent] = Append.use();

    const [allEventTypes] = ObserveEventTypes.use({ eventStore: params.eventStore! });

    const [selectedEventType, setSelectedEventType] = useState<EventTypeDetails | null>(null);
    const [eventSourceId, setEventSourceId] = useState('');
    const [eventSourceType, setEventSourceType] = useState('Default');
    const [eventStreamType, setEventStreamType] = useState('All');
    const [eventStreamId, setEventStreamId] = useState('Default');
    const [eventContent, setEventContent] = useState<Json>({});
    // The schema as registered, carrying the nullable markers, and the one the editor gets with them stripped.
    const [registeredSchema, setRegisteredSchema] = useState<JsonSchema>({ type: 'object', properties: {} });
    const [schema, setSchema] = useState<JsonSchema>({ type: 'object', properties: {} });
    const [hasValidationErrors, setHasValidationErrors] = useState(true);

    const handleValidationChange = (hasErrors: boolean) => {
        setHasValidationErrors(hasErrors);
    };

    useEffect(() => {
        if (selectedEventType) {
            try {
                const parsedSchema = JSON.parse(selectedEventType.schema) as JsonSchema;
                setRegisteredSchema(parsedSchema);
                setSchema(stripNullableFormats(parsedSchema));

                // Initialize eventContent with default values based on schema
                const initialContent: Record<string, Json> = {};
                if (parsedSchema.properties) {
                    Object.entries(parsedSchema.properties).forEach(([key, prop]) => {
                        if (prop.type === 'string') {
                            initialContent[key] = null;
                        } else if (prop.type === 'number' || prop.type === 'integer') {
                            initialContent[key] = null;
                        } else if (prop.type === 'boolean') {
                            initialContent[key] = false;
                        } else if (prop.type === 'array') {
                            initialContent[key] = [];
                        } else if (prop.type === 'object') {
                            initialContent[key] = {};
                        } else {
                            initialContent[key] = null;
                        }
                    });
                }
                setEventContent(initialContent);
            } catch (error) {
                console.error('Failed to parse schema:', error);
                setRegisteredSchema({ type: 'object', properties: {} });
                setSchema({ type: 'object', properties: {} });
                setEventContent({});
            }
        } else {
            setRegisteredSchema({ type: 'object', properties: {} });
            setSchema({ type: 'object', properties: {} });
            setEventContent({});
        }
    }, [selectedEventType]);

    const generateGuid = () => {
        setEventSourceId(Guid.create().toString());
    };

    const handleClose = async (result: DialogResult) => {
        if (result !== DialogResult.Ok) {
            return true;
        }

        if (!selectedEventType || !eventSourceId) {
            return false;
        }

        appendEvent.eventStore = params.eventStore!;
        appendEvent.namespace = params.namespace!;
        appendEvent.eventSequenceId = 'event-log';
        appendEvent.eventSourceId = eventSourceId;
        appendEvent.eventSourceType = eventSourceType;
        appendEvent.eventStreamType = eventStreamType;
        appendEvent.eventStreamId = eventStreamId;
        appendEvent.eventType = selectedEventType.type;
        appendEvent.content = JSON.stringify(omitEmptyNullableValues(eventContent as Record<string, Json>, registeredSchema));

        const executeResult = await appendEvent.execute();
        return executeResult.isSuccess;
    };

    // The editor requires a value for every property; nullable ones are allowed to be empty, so when one is
    // empty the editor's verdict can't be trusted, so the required values and every provided value are checked here.
    const content = eventContent as Record<string, Json>;
    const contentIsValid = hasEmptyNullableValue(content, registeredSchema)
        ? !hasMissingRequiredValue(content, registeredSchema) && !hasInvalidProvidedValue(content, registeredSchema)
        : !hasValidationErrors;
    const isValid = selectedEventType !== null && eventSourceId.trim() !== '' && contentIsValid;

    return (
        <Dialog
            title={strings.eventStore.namespaces.sequences.dialogs.appendEvent.title}
            onClose={handleClose}
            isValid={isValid}
            width="600px"
            resizable={true}
            okLabel="Append">
            <div className="card flex flex-column gap-3 mb-3">
                <div className="field mb-3">
                    <label htmlFor="eventType">{strings.eventStore.namespaces.sequences.dialogs.appendEvent.eventType}</label>
                    <Dropdown<EventTypeDetails>
                        id="eventType"
                        value={selectedEventType ?? undefined}
                        options={allEventTypes.data}
                        onChange={(value) => setSelectedEventType(value)}
                        optionLabel="type.id"
                        placeholder={strings.eventStore.namespaces.sequences.dialogs.appendEvent.selectEventType}
                        className="w-full"
                    />
                </div>

                <div className="field mb-3">
                    <label htmlFor="eventSourceId">{strings.eventStore.namespaces.sequences.dialogs.appendEvent.eventSourceId}</label>
                    <div className="p-inputgroup">
                        <InputText
                            id="eventSourceId"
                            value={eventSourceId}
                            onChange={(e: React.ChangeEvent<HTMLInputElement>) => setEventSourceId(e.target.value)}
                            placeholder={strings.eventStore.namespaces.sequences.dialogs.appendEvent.eventSourceIdPlaceholder}
                            className="w-full"
                        />
                        <Button
                            icon="pi pi-refresh"
                            onClick={generateGuid}
                            tooltip="Generate GUID"
                            tooltipOptions={{ position: 'top' }}
                        />
                    </div>
                </div>

                <div className="field mb-3">
                    <label htmlFor="eventSourceType">Event Source Type</label>
                    <InputText
                        id="eventSourceType"
                        value={eventSourceType}
                        onChange={(e: React.ChangeEvent<HTMLInputElement>) => setEventSourceType(e.target.value)}
                        className="w-full"
                    />
                </div>

                <div className="field mb-3">
                    <label htmlFor="eventStreamType">Event Stream Type</label>
                    <InputText
                        id="eventStreamType"
                        value={eventStreamType}
                        onChange={(e: React.ChangeEvent<HTMLInputElement>) => setEventStreamType(e.target.value)}
                        className="w-full"
                    />
                </div>

                <div className="field mb-3">
                    <label htmlFor="eventStreamId">Event Stream ID</label>
                    <InputText
                        id="eventStreamId"
                        value={eventStreamId}
                        onChange={(e: React.ChangeEvent<HTMLInputElement>) => setEventStreamId(e.target.value)}
                        className="w-full"
                    />
                </div>

                {selectedEventType && (
                    <div className="field mb-3">
                        <label>{strings.eventStore.namespaces.sequences.dialogs.appendEvent.content}</label>
                        <div style={{
                            border: '1px solid var(--surface-border)',
                            borderRadius: '4px',
                            padding: '1rem',
                            maxHeight: '400px',
                            overflow: 'auto'
                        }}>
                            <ObjectContentEditor
                                object={eventContent}
                                schema={schema}
                                editMode={true}
                                onChange={setEventContent}
                                onValidationChange={handleValidationChange}
                            />
                        </div>
                    </div>
                )}
            </div>
        </Dialog>
    );
};
