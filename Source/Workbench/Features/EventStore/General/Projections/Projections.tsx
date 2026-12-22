// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { ObserveEventTypes } from 'Features/EventTypes';
import { AllReadModelDefinitions, ReadModelSource } from 'Features/ReadModelDefinitions';
import { Page } from 'Components/Common/Page';
import type { JsonSchema } from '@cratis/components/types';
import type { JsonSchema as ProjectionJsonSchema } from '@cratis/screenplay-language/projection';
import { ProjectionEditor, setCreateReadModelCallback, setEditReadModelCallback, setDraftReadModel as setDraftReadModelInProvider, toComponentsSchema, isGraphDeclaration, organizationGraphExample } from 'Components/ProjectionEditor';
import { GraphPreview, useGraphPreview } from 'Components/GraphPreview';
import { ReadModelTypeEditor } from 'Components/ReadModelTypeEditor/ReadModelTypeEditor';
import { ActionMenubar, type ActionMenuItem } from '@cratis/components/Common';
import { Dialog } from '@cratis/components/Dialogs';
import { useState, useEffect, useMemo } from 'react';
import { useParams } from 'react-router-dom';
import { EventStoreAndNamespaceParams } from 'Shared/EventStoreAndNamespaceParams';
import strings from 'Strings';
import * as faIcons from 'react-icons/fa6';
import { DataTableCore } from '@cratis/components/DataTables';
import { Column } from '@cratis/components/DataTables';
import { Allotment } from 'allotment';
import { AllProjectionsWithDeclarations, DraftReadModel, PreviewProjection, ProjectionDeclarationSyntaxError, ProjectionWithDeclaration, SaveProjection } from 'Features/ProjectionEditor';
import { ReadModelInstance } from 'Features/ReadModelExplorer';
import { FluxCapacitor } from 'Icons';
import { useDialog, useConfirmationDialog, DialogResult, DialogButtons } from '@cratis/arc.react/dialogs';
import { TimeMachineDialog, TimeScrubberDialog, ReadModelInstances, getInstanceKey } from 'Components';
import { Json } from 'Features';
import { SaveWithInferredReadModelDialog } from './SaveWithInferredReadModelDialog';
import { ProjectionAction } from './ProjectionAction';

const projectionDeclarationPattern = /^(\s*projection\s+[\w.]+\s*=>\s*)([\w.]+)/m;

const resolveReadModelIdentifier = (
    token: string | null,
    readModels: { identifier: string; displayName: string }[] | undefined,
    draft: DraftReadModel | null
): string | null => {
    if (!token) return null;
    if (draft && (draft.identifier === token || draft.displayName === token)) {
        return draft.identifier;
    }
    const byIdentifier = readModels?.find(rm => rm.identifier === token);
    if (byIdentifier) return byIdentifier.identifier;
    const byDisplayName = readModels?.find(rm => rm.displayName === token);
    return byDisplayName?.identifier ?? null;
};

const resolveReadModelDisplayName = (
    token: string | null,
    readModels: { identifier: string; displayName: string }[] | undefined,
    draft: DraftReadModel | null
): string | null => {
    if (!token) return null;
    if (draft && (draft.identifier === token || draft.displayName === token)) {
        return draft.displayName;
    }
    const byIdentifier = readModels?.find(rm => rm.identifier === token);
    if (byIdentifier) return byIdentifier.displayName;
    const byDisplayName = readModels?.find(rm => rm.displayName === token);
    return byDisplayName?.displayName ?? token;
};

const replaceReadModelToken = (
    declaration: string,
    resolver: (token: string | null) => string | null
): string => {
    const match = declaration.match(projectionDeclarationPattern);
    if (!match) return declaration;
    const resolved = resolver(match[2]);
    if (!resolved || resolved === match[2]) return declaration;
    return declaration.replace(projectionDeclarationPattern, `$1${resolved}`);
};

const toIdentifierDeclaration = (
    declaration: string,
    readModels: { identifier: string; displayName: string }[] | undefined,
    draft: DraftReadModel | null
): string => replaceReadModelToken(declaration, token => resolveReadModelIdentifier(token, readModels, draft));

const toDisplayNameDeclaration = (
    declaration: string,
    readModels: { identifier: string; displayName: string }[] | undefined,
    draft: DraftReadModel | null
): string => replaceReadModelToken(declaration, token => resolveReadModelDisplayName(token, readModels, draft));

export const Projections = () => {

    const [declarationValue, setDeclarationValue] = useState('');
    const [originalDeclarationValue, setOriginalDeclarationValue] = useState('');
    const [selectedProjection, setSelectedProjection] = useState<unknown>(null);
    const params = useParams<EventStoreAndNamespaceParams>();
    const [isCreateReadModelDialogOpen, setIsCreateReadModelDialogOpen] = useState(false);
    const [newReadModelDisplayName, setNewReadModelDisplayName] = useState('');
    const [initialReadModelSchema, setInitialReadModelSchema] = useState<JsonSchema | undefined>(undefined);
    const [selectedInstance, setSelectedInstance] = useState<Json | null>(null);
    const [page, setPage] = useState(0);
    const [pageSize, setPageSize] = useState(50);
    const [hasValidationErrors, setHasValidationErrors] = useState(false);
    const [isPreviewing, setIsPreviewing] = useState(false);
    const [draftReadModel, setDraftReadModel] = useState<DraftReadModel | null>(null);
    const [pendingReadModel, setPendingReadModel] = useState<{ displayName: string; identifier: string; containerName: string; schema: JsonSchema } | null>(null);

    const [readModels, refreshReadModels] = AllReadModelDefinitions.use({ eventStore: params.eventStore! });
    const [eventTypes] = ObserveEventTypes.use({ eventStore: params.eventStore! });
    const eventSchemas = useMemo(() => {
        if (!eventTypes.data) return undefined;
        const out: Record<string, ProjectionJsonSchema> = {};
        for (const eventType of eventTypes.data) {
            const schema = JSON.parse(eventType.schema) as ProjectionJsonSchema;
            out[schema.title || eventType.type.id] = schema;
        }
        return out;
    }, [eventTypes.data]);
    const [readModelInstances, setReadModelInstances] = useState<ReadModelInstance[]>([]);
    const [syntaxErrors, setSyntaxErrors] = useState<ProjectionDeclarationSyntaxError[]>([]);

    const [projections, refreshProjections] = AllProjectionsWithDeclarations.use({ eventStore: params.eventStore! });
    const [previewProjection, setPreviewProjectionValues, clearPreviewProjectionValues] = PreviewProjection.use();
    const graphPreview = useGraphPreview(params.eventStore!, params.namespace!);
    const [saveProjection, setSaveProjectionValues, clearSaveProjectionValues] = SaveProjection.use();
    const [TimeMachineDialogWrapper, showTimeMachineDialog] = useDialog(TimeMachineDialog);
    const [TimeScrubberDialogWrapper, showTimeScrubberDialog] = useDialog(TimeScrubberDialog);
    const [SaveWithInferredReadModelWrapper, showSaveWithInferredReadModel] = useDialog(SaveWithInferredReadModelDialog);
    const [showConfirmation] = useConfirmationDialog();

    const normalizedDeclaration = useMemo(
        () => toIdentifierDeclaration(declarationValue, readModels.data, draftReadModel),
        [declarationValue, readModels.data, draftReadModel]
    );

    const isGraph = useMemo(() => isGraphDeclaration(declarationValue), [declarationValue]);

    const selectedReadModel = useMemo(() => {
        if (!selectedProjection || !readModels.data) return null;
        const projection = selectedProjection as { containerName: string };
        const found = readModels.data.find(rm => rm.containerName === projection.containerName) || null;
        return found;
    }, [selectedProjection, readModels.data, draftReadModel, declarationValue]);

    const readModelTokenFromDeclaration = useMemo(() => {
        const match = declarationValue.match(/projection\s+[\w.]+\s*=>\s*([\w.]+)/i);
        return match ? match[1] : null;
    }, [declarationValue]);

    const readModelIdentifierFromDeclaration = useMemo(
        () => resolveReadModelIdentifier(readModelTokenFromDeclaration, readModels.data, draftReadModel),
        [readModelTokenFromDeclaration, readModels.data, draftReadModel]
    );

    const readModelFromDeclaration = useMemo(() => {
        if (!readModelIdentifierFromDeclaration || !readModels.data) return null;
        return readModels.data.find(rm => rm.identifier === readModelIdentifierFromDeclaration) || null;
    }, [readModelIdentifierFromDeclaration, readModels.data]);

    const hasUnsavedChanges = useMemo(() => {
        return declarationValue !== originalDeclarationValue;
    }, [declarationValue, originalDeclarationValue]);

    const saveDisabledReason = useMemo(() => {
        if (!declarationValue.trim()) {
            return strings.eventStore.general.projections.saveDisabledReasons.emptyContent;
        }
        if (!hasUnsavedChanges) {
            return strings.eventStore.general.projections.saveDisabledReasons.noChanges;
        }
        if (hasValidationErrors) {
            return strings.eventStore.general.projections.saveDisabledReasons.validationErrors;
        }
        if (readModelFromDeclaration && readModelFromDeclaration.source === ReadModelSource.code) {
            return strings.eventStore.general.projections.saveDisabledReasons.readModelOwnedByCode;
        }
        if (!draftReadModel && selectedReadModel && selectedReadModel.source === ReadModelSource.code) {
            return strings.eventStore.general.projections.saveDisabledReasons.readModelOwnedByCode;
        }
        if (readModelFromDeclaration && !selectedProjection) {
            const existingProjection = projections.data?.find(p =>
                p.containerName === readModelFromDeclaration.containerName
            );
            if (existingProjection) {
                return strings.eventStore.general.projections.saveDisabledReasons.projectionAlreadyExists;
            }
        }
        return null;
    }, [declarationValue, hasUnsavedChanges, hasValidationErrors, readModelFromDeclaration, selectedProjection, projections.data, draftReadModel, selectedReadModel]);

    const previewDisabledReason = useMemo(() => {
        if (!declarationValue.trim()) {
            return strings.eventStore.general.projections.previewDisabledReasons.emptyContent;
        }
        if (hasValidationErrors) {
            return strings.eventStore.general.projections.previewDisabledReasons.validationErrors;
        }
        return null;
    }, [declarationValue, hasValidationErrors]);

    useEffect(() => {
        setCreateReadModelCallback((readModelName: string) => {
            setNewReadModelDisplayName(readModelName);
            setInitialReadModelSchema(undefined);
            setIsCreateReadModelDialogOpen(true);
        });
        setEditReadModelCallback((readModelName: string, currentSchema: ProjectionJsonSchema) => {
            setNewReadModelDisplayName(readModelName);
            setInitialReadModelSchema(toComponentsSchema(currentSchema));
            setIsCreateReadModelDialogOpen(true);
        });
    }, []);

    // Sync draft read model with the code action provider
    useEffect(() => {
        if (draftReadModel) {
            setDraftReadModelInProvider({
                identifier: draftReadModel.identifier,
                displayName: draftReadModel.displayName,
                containerName: draftReadModel.containerName,
                schema: JSON.parse(draftReadModel.schema) as ProjectionJsonSchema
            });
        } else {
            setDraftReadModelInProvider(null);
        }
    }, [draftReadModel]);

    // Update selected projection when projections data refreshes after save
    useEffect(() => {
        if (selectedProjection && projections.data) {
            const projection = selectedProjection as { declaration?: string };
            const updatedProjection = projections.data.find((p: { declaration?: string }) =>
                p.declaration === projection.declaration
            );
            if (updatedProjection && updatedProjection !== selectedProjection) {
                setSelectedProjection(updatedProjection);
            }
        }
    }, [projections.data]);

    useEffect(() => {
        if (!selectedProjection || !readModels.data) {
            return;
        }
        const projection = selectedProjection as { declaration?: string };
        if (!projection.declaration || declarationValue !== projection.declaration) {
            return;
        }
        const displayDeclaration = toDisplayNameDeclaration(projection.declaration, readModels.data, draftReadModel);
        if (displayDeclaration !== declarationValue) {
            setDeclarationValue(displayDeclaration);
            setOriginalDeclarationValue(displayDeclaration);
        }
    }, [selectedProjection, readModels.data, draftReadModel, declarationValue]);

    const handleReadModelChanged = (displayName: string, identifier: string, containerName: string, schema: JsonSchema) => {
        const trimmedDisplayName = displayName.trim();
        const trimmedIdentifier = identifier.trim();
        const trimmedContainerName = containerName.trim();
        if (!trimmedDisplayName) {
            setPendingReadModel(null);
            return;
        }
        setPendingReadModel({
            displayName: trimmedDisplayName,
            identifier: trimmedIdentifier,
            containerName: trimmedContainerName,
            schema
        });
    };

    const handleSaveReadModel = () => {
        if (!pendingReadModel) {
            return;
        }
        const draft = new DraftReadModel();
        draft.displayName = pendingReadModel.displayName;
        draft.identifier = pendingReadModel.identifier;
        draft.containerName = pendingReadModel.containerName;
        draft.schema = JSON.stringify(pendingReadModel.schema);
        setDraftReadModel(draft);
        setIsCreateReadModelDialogOpen(false);
        setNewReadModelDisplayName('');
        setInitialReadModelSchema(undefined);
        setPendingReadModel(null);
    };

    const handleCancelReadModel = () => {
        setIsCreateReadModelDialogOpen(false);
        setNewReadModelDisplayName('');
        setInitialReadModelSchema(undefined);
        setPendingReadModel(null);
    };

    const draftForDialog = draftReadModel &&
        (draftReadModel.displayName === newReadModelDisplayName || draftReadModel.identifier === newReadModelDisplayName)
        ? draftReadModel
        : null;

    const declarationUnavailableReason = (selectedProjection as ProjectionWithDeclaration | null)?.declarationUnavailableReason;

    return (
        <Page title='Projections'>
            <Allotment className="h-full" proportionalLayout={false}>
                <Allotment.Pane preferredSize="350px">
                    <div className="h-full overflow-hidden px-4 py-4">
                        <DataTableCore<ProjectionWithDeclaration>
                            data={projections.data}
                            dataKey="identifier"
                            selectionMode="single"
                            selection={selectedProjection as ProjectionWithDeclaration | null}
                            emptyMessage={strings.eventStore.general.projections.empty}
                            scrollable
                            scrollHeight='flex'
                            onSelectionChange={async (event) => {
                                if (hasUnsavedChanges) {
                                    const result = await showConfirmation(
                                        strings.eventStore.general.projections.dialogs.unsavedChanges.title,
                                        strings.eventStore.general.projections.dialogs.unsavedChanges.message,
                                        DialogButtons.YesNo
                                    );
                                    if (result !== DialogResult.Yes) {
                                        return;
                                    }
                                }
                                setSelectedProjection(event.value);
                                const newDeclaration = toDisplayNameDeclaration(event.value?.declaration ?? '', readModels.data, draftReadModel);
                                setDeclarationValue(newDeclaration);
                                setOriginalDeclarationValue(newDeclaration);
                                setReadModelInstances([]);
                                setSelectedInstance(null);
                                graphPreview.clear();
                                setPage(0);
                            }}
                            className='rounded-lg overflow-hidden'>

                            <Column field="identifier" header="Name" />
                            <Column field="containerName" header="Container Name" />
                        </DataTableCore>
                    </div>
                </Allotment.Pane>
                <Allotment.Pane className="h-full">
                    <div className="px-4 py-4" style={{ height: '100%', display: 'flex', flexDirection: 'column' }}>
                        <ActionMenubar
                            model={[
                                {
                                    label: strings.eventStore.general.projections.actions.new,
                                    icon: <faIcons.FaPlus className='mr-2' />,
                                    command: async () => {
                                        if (hasUnsavedChanges) {
                                            const result = await showConfirmation(
                                                strings.eventStore.general.projections.dialogs.unsavedChanges.title,
                                                strings.eventStore.general.projections.dialogs.unsavedChanges.message,
                                                DialogButtons.YesNo
                                            );
                                            if (result !== DialogResult.Yes) {
                                                return;
                                            }
                                        }
                                        setSelectedProjection(null);
                                        setDeclarationValue('');
                                        setOriginalDeclarationValue('');
                                        setReadModelInstances([]);
                                        setSyntaxErrors([]);
                                        setSelectedInstance(null);
                                        graphPreview.clear();
                                        setPage(0);
                                    }
                                },
                                {
                                    label: strings.eventStore.general.projections.actions.newGraph,
                                    icon: <faIcons.FaDiagramProject className='mr-2' />,
                                    command: async () => {
                                        if (hasUnsavedChanges) {
                                            const result = await showConfirmation(
                                                strings.eventStore.general.projections.dialogs.unsavedChanges.title,
                                                strings.eventStore.general.projections.dialogs.unsavedChanges.message,
                                                DialogButtons.YesNo
                                            );
                                            if (result !== DialogResult.Yes) {
                                                return;
                                            }
                                        }
                                        setSelectedProjection(null);
                                        setDeclarationValue(organizationGraphExample);
                                        setOriginalDeclarationValue('');
                                        setReadModelInstances([]);
                                        setSyntaxErrors([]);
                                        setSelectedInstance(null);
                                        graphPreview.clear();
                                        setPage(0);
                                    }
                                },
                                {
                                    label: strings.eventStore.general.projections.actions.save,
                                    icon: <faIcons.FaFloppyDisk className='mr-2' />,
                                    disabled: !!saveDisabledReason,
                                    command: saveDisabledReason ? undefined : async () => {
                                        // When there is no read model in the declaration, prompt the user to name one.
                                        if (!readModelTokenFromDeclaration && !draftReadModel) {
                                            const [result] = await showSaveWithInferredReadModel({ declaration: declarationValue });
                                            if (result === DialogResult.Ok) {
                                                await refreshProjections({ eventStore: params.eventStore! });
                                                refreshReadModels({ eventStore: params.eventStore! });
                                                setSyntaxErrors([]);
                                                setOriginalDeclarationValue(declarationValue);
                                            }
                                            return;
                                        }
                                        clearSaveProjectionValues();
                                        setSaveProjectionValues({
                                            eventStore: params.eventStore!,
                                            namespace: params.namespace!,
                                            declaration: normalizedDeclaration,
                                            draftReadModel: draftReadModel ?? undefined
                                        });
                                        const result = await saveProjection.execute();
                                        const errors = (result.response ?? []) as ProjectionDeclarationSyntaxError[];
                                        if (result.isSuccess && errors.length === 0) {
                                            await refreshProjections({ eventStore: params.eventStore! });
                                            if (draftReadModel) {
                                                refreshReadModels({ eventStore: params.eventStore! }); // Only refresh read models if we created a new one
                                            }
                                            setSyntaxErrors([]);
                                            setDraftReadModel(null); // Clear draft after successful save
                                            clearPreviewProjectionValues();
                                            clearSaveProjectionValues();
                                            setOriginalDeclarationValue(declarationValue); // Reset original after successful save
                                        } else {
                                            // Display server-side validation errors in the editor
                                            setSyntaxErrors(errors);
                                        }
                                    },
                                    // Rendered through the template so the disabled action can still explain
                                    // itself on hover; ActionMenuItem carries no tooltip of its own.
                                    template: saveDisabledReason ? (item: ActionMenuItem) => (
                                        <ProjectionAction
                                            icon={item.icon}
                                            label={item.label}
                                            disabledReason={saveDisabledReason} />
                                    ) : undefined
                                },
                                {
                                    label: strings.eventStore.general.projections.actions.preview,
                                    icon: <faIcons.FaEye className='mr-2' />,
                                    disabled: !!previewDisabledReason,
                                    command: previewDisabledReason ? undefined : async () => {
                                        if (isGraph) {
                                            // A graph projection builds a graph, not read model instances: the events run through it
                                            // in memory on the server, and the graph it leaves is shown by the graph preview.
                                            setReadModelInstances([]);
                                            setSelectedInstance(null);
                                            const result = await graphPreview.run(declarationValue);
                                            setSyntaxErrors(result?.syntaxErrors ?? []);
                                            return;
                                        }

                                        clearPreviewProjectionValues();
                                        setPreviewProjectionValues({
                                            eventStore: params.eventStore!,
                                            namespace: params.namespace!,
                                            declaration: toIdentifierDeclaration(declarationValue, readModels.data, draftReadModel),
                                            draftReadModel: draftReadModel ?? undefined
                                        });

                                        // Previewing replays the events through the projection server-side, which
                                        // takes long enough to look like nothing happened without saying so.
                                        setIsPreviewing(true);
                                        try {
                                            const result = await previewProjection.execute();

                                            const instances = (result.response?.readModelEntries ?? []).map((entry: unknown) => {
                                                const instance = new ReadModelInstance();
                                                instance.instance = entry as Record<string, Record<string, unknown>>;
                                                return instance;
                                            });
                                            setReadModelInstances(instances);
                                            setSyntaxErrors(result.response?.syntaxErrors ?? []);
                                            setSelectedInstance(null);
                                            setPage(0);
                                        } finally {
                                            setIsPreviewing(false);
                                        }
                                    },
                                    // Rendered through the template so the disabled action can still explain
                                    // itself on hover; ActionMenuItem carries no tooltip of its own.
                                    template: previewDisabledReason ? (item: ActionMenuItem) => (
                                        <ProjectionAction
                                            icon={item.icon}
                                            label={item.label}
                                            disabledReason={previewDisabledReason} />
                                    ) : undefined
                                },
                                {
                                    label: strings.eventStore.general.projections.actions.timeMachine,
                                    icon: <FluxCapacitor size={16} />,
                                    command: async () => {
                                        await showTimeMachineDialog();
                                    },
                                    disabled: !selectedProjection || !getInstanceKey(selectedInstance)
                                },
                                {
                                    label: strings.eventStore.general.projections.actions.timeScrubber,
                                    icon: <faIcons.FaSliders className='mr-2' />,
                                    command: async () => {
                                        await showTimeScrubberDialog();
                                    },
                                    disabled: !selectedProjection || !getInstanceKey(selectedInstance)
                                }
                            ]}
                        />

                        {declarationUnavailableReason && (
                            <div role='status' className='pt-4'>
                                <strong>{strings.eventStore.general.projections.declarationUnavailable}</strong>
                                <div>{declarationUnavailableReason}</div>
                            </div>
                        )}

                        <div className="pt-4" style={{ height: '500px', flexShrink: 0 }}>
                            <ProjectionEditor
                                value={declarationValue}
                                originalValue={originalDeclarationValue}
                                onChange={setDeclarationValue}
                                onValidationChange={setHasValidationErrors}
                                readModels={readModels.data}
                                eventSchemas={eventSchemas}
                                errors={syntaxErrors}
                                theme="vs-dark"
                                eventStore={params.eventStore}
                                namespace={params.namespace}
                                draftReadModel={draftReadModel}
                                normalizeDeclarationForRequests={(declaration) =>
                                    toIdentifierDeclaration(declaration, readModels.data, draftReadModel)}
                            />
                        </div>

                        <div className="pt-4" style={{ flex: 1, minHeight: 0 }}>
                            {isGraph ? (
                                <GraphPreview
                                    preview={graphPreview.preview}
                                    isPerforming={graphPreview.isPerforming}
                                    settings={graphPreview.settings}
                                    onReadView={graphPreview.readView}
                                />
                            ) : (
                                <ReadModelInstances
                                    instances={readModelInstances}
                                    page={page}
                                    pageSize={pageSize}
                                    totalItems={readModelInstances.length}
                                    isPerforming={isPreviewing}
                                    setPage={setPage}
                                    setPageSize={setPageSize}
                                    selectedInstance={selectedInstance}
                                    setSelectedInstance={setSelectedInstance}
                                />
                            )}
                        </div>
                    </div>
                </Allotment.Pane>
            </Allotment>

            <Dialog
                title={(initialReadModelSchema ? 'Edit' : 'Create') + ' Read Model: ' + newReadModelDisplayName}
                visible={isCreateReadModelDialogOpen}
                width='800px'
                style={{ height: '80vh' }}
                isValid={!!pendingReadModel?.displayName && !!pendingReadModel?.identifier && !!pendingReadModel?.containerName}
                okLabel={strings.general.buttons.ok}
                cancelLabel={strings.general.buttons.cancel}
                onConfirm={handleSaveReadModel}
                onCancel={handleCancelReadModel}>
                <ReadModelTypeEditor
                    initialDisplayName={newReadModelDisplayName}
                    initialIdentifier={draftForDialog?.identifier || newReadModelDisplayName}
                    initialContainerName={draftForDialog?.containerName || ''}
                    initialSchema={initialReadModelSchema}
                    onChanged={handleReadModelChanged}
                />
            </Dialog>

            <>
                {selectedReadModel && getInstanceKey(selectedInstance) && (
                    <TimeMachineDialogWrapper
                        readModel={selectedReadModel}
                        readModelKey={getInstanceKey(selectedInstance)}
                    />
                )}

                {selectedReadModel && getInstanceKey(selectedInstance) && (
                    <TimeScrubberDialogWrapper
                        readModel={selectedReadModel}
                        readModelKey={getInstanceKey(selectedInstance)}
                    />
                )}
            </>

            <SaveWithInferredReadModelWrapper />
        </Page>
    );
};
