// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import strings from 'Strings';
import { Link, useParams } from 'react-router-dom';
import { IDetailsComponentProps } from '@cratis/components/DataPage';
import { BranchInformation, GetBranchHistory } from 'Features/Branches';
import { type EventStoreAndNamespaceParams } from 'Shared';
import { getBranchKindLabel, getBranchStatusLabel, getForkPointLabel, getGraceEndsLabel, getLeaseLabel, getLifecycleEventLabel, getOriginLabel } from './branchLabels';
import { branchEventsPath, branchReadModelsPath } from './branchPaths';
import css from './BranchDetails.module.css';

export const BranchDetails = ({ item }: IDetailsComponentProps<BranchInformation>) => {
    const params = useParams<EventStoreAndNamespaceParams>();
    const branchStrings = strings.eventStore.namespaces.branches;
    const detailStrings = branchStrings.details;
    const [history] = GetBranchHistory.use({
        eventStore: params.eventStore!,
        namespace: params.namespace!,
        name: item.name,
        id: item.id
    });

    const eventsPath = branchEventsPath(params.eventStore!, item);
    const readModelsPath = branchReadModelsPath(params.eventStore!, item);

    const properties = [
        { label: branchStrings.columns.name, value: item.name },
        { label: branchStrings.columns.id, value: item.id },
        { label: branchStrings.columns.kind, value: getBranchKindLabel(item.kind) },
        { label: branchStrings.columns.origin, value: getOriginLabel(item) },
        { label: branchStrings.columns.forkPoint, value: getForkPointLabel(item) },
        { label: branchStrings.columns.status, value: getBranchStatusLabel(item.status) },
        { label: detailStrings.started, value: item.started?.toLocaleString() ?? '' },
        { label: detailStrings.lastChanged, value: item.lastChanged?.toLocaleString() ?? '' },
        { label: branchStrings.columns.lease, value: getLeaseLabel(item) },
        { label: detailStrings.graceEnds, value: getGraceEndsLabel(item) },
        { label: detailStrings.allowMerge, value: item.allowMerge ? detailStrings.yes : detailStrings.no },
        { label: detailStrings.tags, value: (item.tags ?? []).join(', ') },
        { label: detailStrings.namespace, value: item.namespace },
        { label: detailStrings.suffix, value: item.suffix }
    ];

    return (
        <div className={css.branchDetails}>
            <h2 className={css.title}>{item.name}</h2>
            <dl className={css.properties}>
                {properties.map(property => (
                    <div key={property.label} className={css.property}>
                        <dt className={css.propertyLabel}>{property.label}</dt>
                        <dd className={css.propertyValue}>{property.value}</dd>
                    </div>
                ))}
            </dl>

            {eventsPath && readModelsPath
                ? (
                    <div className={css.browse}>
                        <Link to={eventsPath}>{detailStrings.browseEvents}</Link>
                        <Link to={readModelsPath}>{detailStrings.browseReadModels}</Link>
                    </div>)
                : <p className={css.ended}>{detailStrings.ended}</p>}

            <h3 className={css.sectionTitle}>{detailStrings.history}</h3>
            {history.data.length === 0
                ? <p className={css.empty}>{detailStrings.historyEmpty}</p>
                : (
                    <ol className={css.history}>
                        {history.data.map(entry => (
                            <li key={entry.sequenceNumber} className={css.entry}>
                                <div className={css.entryHeader}>
                                    <span className={css.entryEvent}>{getLifecycleEventLabel(entry.eventType)}</span>
                                    <span className={css.entryMeta}>
                                        {`${detailStrings.historyColumns.sequenceNumber}${entry.sequenceNumber} · ${entry.occurred?.toLocaleString() ?? ''}`}
                                    </span>
                                </div>
                                <pre className={css.entryContent}>{entry.content}</pre>
                            </li>
                        ))}
                    </ol>)}
        </div>
    );
};
