// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { useState } from 'react';
import { useParams, useSearchParams } from 'react-router-dom';
import { Allotment } from 'allotment';
import { FaArrowsRotate } from 'react-icons/fa6';
import { type Guid } from '@cratis/fundamentals';
import { withViewModel } from '@cratis/arc.react.mvvm';
import { ActionMenubar, Button, Tooltip } from '@cratis/components/Common';
import { Column, DataTableCore } from '@cratis/components/DataTables';
import { Tag } from '@cratis/components/Display';
import { Page } from 'Components/Common/Page';
import { GetFailedPartitionSummaries, type FailedPartitionListItem } from 'Features/Observation';
import { type EventStoreAndNamespaceParams } from 'Shared';
import strings from 'Strings';
import { usePolling } from '../../Dashboard/usePolling';
import { FailedPartitionDetails } from './FailedPartitionDetails';
import { FailedPartitionsViewModel } from './FailedPartitionsViewModel';
import { getFailedPartitionSeverity } from './getFailedPartitionSeverity';
import { getFailedPartitionStatus } from './getFailedPartitionStatus';
import { getFailedPartitionStatusLabel } from './getFailedPartitionStatusLabel';

const labels = strings.eventStore.namespaces.failedPartitions;

const statusColumnBody = (row: FailedPartitionListItem) => {
    const status = getFailedPartitionStatus(row);
    return <Tag value={getFailedPartitionStatusLabel(status)} severity={getFailedPartitionSeverity(status)} />;
};

const partitionColumnBody = (row: FailedPartitionListItem) => row.lastErrorGlimpse
    ? <Tooltip content={row.lastErrorGlimpse} position='bottom'><span>{row.partition}</span></Tooltip>
    : row.partition;

export const FailedPartitions = withViewModel(FailedPartitionsViewModel, ({ viewModel }) => {
    const { eventStore = '', namespace = '' } = useParams<EventStoreAndNamespaceParams>();
    const [searchParams, setSearchParams] = useSearchParams();
    const observerId = searchParams.get('observerId') ?? undefined;
    const scope = JSON.stringify([eventStore, namespace, observerId]);
    const [paging, setPaging] = useState<{ scope: string; cursors: Guid[] }>({ scope, cursors: [] });
    const [refresh, setRefresh] = useState(0);
    const [search, setSearch] = useState('');
    const cursors = paging.scope === scope ? paging.cursors : [];
    const after = cursors[cursors.length - 1];
    const request = JSON.stringify([scope, after?.toString(), refresh]);
    const result = usePolling(async () => {
        const response = await new GetFailedPartitionSummaries().perform({ eventStore, namespace, observerId, after, limit: 100 });
        if (!response.isSuccess) throw new Error('Failed to read failed partition summaries');
        return { request, page: response.data };
    }, 10_000, [request]);
    const page = result.value?.request === request ? result.value.page : undefined;
    const term = search.trim().toLowerCase();
    const rows = (page?.items ?? []).filter(row => !term || row.partition.toLowerCase().includes(term));
    const selected = viewModel.selectedFailedPartition;
    const selection = !observerId || selected?.observerId === observerId ? selected : undefined;
    const selectedRow = rows.find(row => row.id.toString() === selection?.id.toString());
    const details = selection ? viewModel.details : undefined;
    const detailState = selection && viewModel.detailState !== 'idle' && viewModel.detailState !== 'ready' ? viewModel.detailState : undefined;
    const restoration = viewModel.restorationState;

    const changePage = (next: Guid[]) => {
        void viewModel.selectFailedPartition(undefined);
        setPaging({ scope, cursors: next });
    };

    const clearObserverFilter = () => {
        changePage([]);
        const next = new URLSearchParams(searchParams);
        next.delete('observerId');
        setSearchParams(next);
    };

    return (
        <Page title={labels.title}>
            {observerId && <div className='px-4 py-2 flex items-center gap-2'>
                <span>{labels.filteredByObserver.replace('{observerId}', observerId)}</span>
                <button type='button' className='underline' onClick={clearObserverFilter}>{labels.clearObserverFilter}</button>
            </div>}
            {restoration !== 'idle' && restoration !== 'ready' && <p role='status'>{labels.restoration[restoration]}</p>}
            {(restoration === 'failed' || restoration === 'denied') && (
                <button type='button' onClick={() => viewModel.retryRestoration()}>{labels.restoration.retry}</button>
            )}
            <div className='px-4 py-2 flex flex-wrap items-center gap-2'>
                <ActionMenubar model={[{
                    label: labels.actions.retry,
                    icon: <FaArrowsRotate />,
                    disabled: !selection || detailState === 'missing',
                    command: async () => {
                        await viewModel.retry();
                        setRefresh(value => value + 1);
                    }
                }]} />
                <input type='search' className='rounded border border-surface-400 px-2 py-1' value={search} aria-label={labels.paging.search} placeholder={labels.paging.search} onChange={event => setSearch(event.target.value)} />
                <Button label={labels.paging.previous} disabled={!cursors.length} onClick={() => changePage(cursors.slice(0, -1))} />
                <Button label={labels.paging.next} disabled={!page?.next} onClick={() => page?.next && changePage([...cursors, page.next])} />
                <Button label={labels.paging.restart} onClick={() => { changePage([]); setRefresh(value => value + 1); }} />
                {page && <span>{labels.paging.total.replace('{count}', page.totalCount.toLocaleString())}</span>}
                {result.failed && <p role='status'>{labels.paging.failed}</p>}
            </div>
            <div className='flex-1 overflow-hidden px-4 pb-4'>
                <Allotment className='h-full' proportionalLayout={false}>
                    <Allotment.Pane className='flex-grow'>
                        <DataTableCore<FailedPartitionListItem>
                            data={rows}
                            dataKey='id'
                            selectionMode='single'
                            selection={selectedRow ?? null}
                            onSelectionChange={event => viewModel.selectFailedPartition(event.value)}
                            emptyMessage={!page ? (result.failed ? labels.paging.failed : labels.paging.loading) : term ? labels.paging.noMatches : labels.empty}
                            scrollable scrollHeight='flex' style={{ height: '100%' }}>
                            <Column field='isQuarantined' header={labels.columns.status} body={statusColumnBody} />
                            <Column field='partition' header={labels.columns.partition} sortable body={partitionColumnBody} />
                            <Column field='attemptCount' header={labels.columns.attempts} sortable />
                            <Column field='lastAttemptAt' header={labels.columns.lastAttempt} sortable body={(row: FailedPartitionListItem) => row.lastAttemptAt?.toLocaleString() ?? ''} />
                        </DataTableCore>
                    </Allotment.Pane>
                    {selection && <Allotment.Pane preferredSize='450px'>
                        {details && <FailedPartitionDetails key={details.id.toString()} item={details} />}
                        {detailState && <p role='status'>{labels.details.lookup[detailState]}</p>}
                        {(detailState === 'failed' || detailState === 'denied') && (
                            <button type='button' onClick={() => viewModel.selectFailedPartition(selection)}>{labels.restoration.retry}</button>
                        )}
                    </Allotment.Pane>}
                </Allotment>
            </div>
        </Page>
    );
});
