// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { Children, createElement, isValidElement, type ReactNode } from 'react';
import { renderToStaticMarkup } from 'react-dom/server';
import { vi } from 'vitest';
import sinon from 'sinon';
import { Guid, JsonSerializer } from '@cratis/fundamentals';
import { FailedPartitionDetail, FailedPartitionListItem, GetFailedPartitionDetail, GetFailedPartitionSummaries, RetryPartition } from 'Features/Observation';
import { FailedPartitionsViewModel } from '../FailedPartitionsViewModel';
import { FailedPartitions } from '../FailedPartitions';

const boundary = vi.hoisted(() => ({
    vm: undefined as FailedPartitionsViewModel | undefined,
    search: '',
    setSearchParams: vi.fn(),
    readPage: undefined as (() => Promise<unknown>) | undefined,
    clearObserver: undefined as (() => void) | undefined,
    rows: [] as FailedPartitionListItem[],
    selection: undefined as FailedPartitionListItem | null | undefined,
    onSelectionChange: undefined as ((event: { value: FailedPartitionListItem | null }) => Promise<void>) | undefined,
    details: undefined as FailedPartitionDetail | undefined,
    retry: undefined as { disabled?: boolean; command: () => Promise<void> } | undefined
}));

vi.mock('@cratis/arc.react.mvvm', () => ({
    withViewModel: (type: unknown, render: (context: unknown) => ReactNode) => {
        void type;
        return () => render({ viewModel: boundary.vm, props: {} });
    }
}));
vi.mock('react-router-dom', () => ({
    useParams: () => ({ eventStore: 'store', namespace: 'namespace' }),
    useSearchParams: () => [new URLSearchParams(boundary.search), boundary.setSearchParams]
}));
vi.mock('Components/Common/Page', () => ({ Page: ({ children }: { children: ReactNode }) => {
    const findClear = (nodes: ReactNode): (() => void) | undefined => {
        for (const node of Children.toArray(nodes)) {
            if (!isValidElement<{ children?: ReactNode; onClick?: () => void }>(node)) continue;
            if (node.type === 'button') return node.props.onClick;
            const nested = findClear(node.props.children);
            if (nested) return nested;
        }
        return undefined;
    };
    boundary.clearObserver = findClear(children);
    return children;
} }));
vi.mock('allotment', () => {
    const Pane = ({ children }: { children: ReactNode }) => children;
    return { Allotment: Object.assign(Pane, { Pane }) };
});
vi.mock('@cratis/components/Common', () => ({
    ActionMenubar: ({ model }: { model: NonNullable<typeof boundary.retry>[] }) => {
        boundary.retry = model[0];
        return undefined;
    },
    Button: () => undefined,
    Tooltip: () => undefined
}));
vi.mock('@cratis/components/Display', () => ({ Tag: () => undefined }));
vi.mock('../FailedPartitionDetails', () => ({ FailedPartitionDetails: ({ item }: { item: FailedPartitionDetail }) => {
    boundary.details = item;
    return undefined;
} }));
vi.mock('../../../Dashboard/usePolling', () => ({
    usePolling: (read: () => Promise<unknown>, _interval: number, [request]: string[]) => {
        boundary.readPage = read;
        return { value: { request, page: { items: boundary.rows, totalCount: boundary.rows.length } }, failed: false };
    }
}));
vi.mock('@cratis/components/DataTables', () => ({
    DataTableCore: (props: { selection?: FailedPartitionListItem | null; onSelectionChange: typeof boundary.onSelectionChange }) => {
        boundary.selection = props.selection;
        boundary.onSelectionChange = props.onSelectionChange;
        return undefined;
    },
    Column: () => undefined
}));

afterAll(() => {
    vi.doUnmock('@cratis/arc.react.mvvm');
    vi.doUnmock('react-router-dom');
    vi.doUnmock('Components/Common/Page');
    vi.doUnmock('allotment');
    vi.doUnmock('@cratis/components/Common');
    vi.doUnmock('@cratis/components/Display');
    vi.doUnmock('../FailedPartitionDetails');
    vi.doUnmock('../../../Dashboard/usePolling');
    vi.doUnmock('@cratis/components/DataTables');
    vi.resetModules();
});

const failedPartition = (id: string, suffix: string) => ({ id, observerId: `observer-${suffix}`, partition: `partition-${suffix}` });
const partitionA = failedPartition('aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa', 'a');
const partitionB = failedPartition('bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb', 'b');
const summary = (partition: typeof partitionA) => JsonSerializer.deserialize(FailedPartitionListItem, JSON.stringify(partition));
const detail = (partition: typeof partitionA) => JsonSerializer.deserialize(FailedPartitionDetail, JSON.stringify({ ...partition, attempts: [], found: true }));
const rowA = summary(partitionA);
const rowB = summary(partitionB);
const origin = detail(partitionA);
const other = detail(partitionB);
const scope = { eventStore: 'store', namespace: 'namespace' };

const render = () => {
    boundary.details = undefined;
    return renderToStaticMarkup(createElement(FailedPartitions));
};

beforeEach(() => {
    boundary.rows = [rowA, rowB];
    boundary.search = '';
    boundary.setSearchParams.mockClear();
});
afterEach(() => sinon.restore());

for (const choice of [rowB, null]) {
    describe(`when returning from an event and the user ${choice ? 'selects B' : 'deselects'}`, () => {
        it('should restore the origin and keep the users later selection and Retry target', async () => {
            const query = sinon.createStubInstance(GetFailedPartitionDetail);
            const retry = sinon.stub(RetryPartition.prototype, 'execute').resolves({} as never);
            boundary.vm = new FailedPartitionsViewModel(scope, query);
            query.perform.onFirstCall().resolves({ isSuccess: true, data: origin } as never);
            let finish!: () => void;
            query.perform.onSecondCall().returns(new Promise(resolve => { finish = () => resolve({ isSuccess: true, data: origin } as never); }));
            query.perform.onThirdCall().resolves({ isSuccess: true, data: other } as never);

            await boundary.vm.handleQueryParams({ failedPartitionId: origin.id.toString() });
            render();
            expect(boundary.selection).toBe(rowA);
            expect(boundary.details).toBe(origin);
            await boundary.vm.handleQueryParams({});
            const pending = boundary.vm.handleQueryParams({ failedPartitionId: origin.id.toString() });
            render();
            await boundary.onSelectionChange!({ value: choice });
            finish();
            await pending;
            render();

            expect(boundary.selection).toBe(choice);
            expect(boundary.details).toBe(choice ? other : undefined);
            expect(boundary.retry?.disabled).toBe(!choice);
            if (!boundary.retry?.disabled) await boundary.retry?.command();
            expect(retry.callCount).toBe(choice ? 1 : 0);
            if (choice) expect((retry.firstCall.thisValue as RetryPartition).observerId).toBe('observer-b');
        });
    });
}

for (const observerId of [undefined, 'My.Observer/1']) {
    it(`should scope the summary page to ${observerId ?? 'all observers'}`, async () => {
        const query = sinon.stub(GetFailedPartitionSummaries.prototype, 'perform').resolves({ isSuccess: true } as never);
        boundary.vm = new FailedPartitionsViewModel(scope, sinon.createStubInstance(GetFailedPartitionDetail));
        boundary.search = observerId ? `?observerId=${encodeURIComponent(observerId)}&other=1` : '';

        const markup = render();
        await boundary.readPage!();

        expect(query.firstCall.args[0]).toEqual({ ...scope, observerId, after: undefined, limit: 100 });
        if (observerId) {
            expect(markup).toContain(observerId);
            boundary.clearObserver!();
            expect(boundary.setSearchParams.mock.calls[0][0].toString()).toBe('other=1');
        } else {
            expect(boundary.clearObserver).toBeUndefined();
        }
    });
}

it('should not render or retry missing details when the selected row disappeared', async () => {
    const query = sinon.createStubInstance(GetFailedPartitionDetail);
    const missing = JsonSerializer.deserialize(FailedPartitionDetail, JSON.stringify({ found: false }));
    query.perform.resolves({ isSuccess: true, data: missing } as never);
    boundary.vm = new FailedPartitionsViewModel(scope, query);
    render();
    expect(query.perform.called).toBe(false);

    await boundary.onSelectionChange!({ value: rowA });
    render();

    expect(query.perform.firstCall.args[0]?.id).toBeInstanceOf(Guid);
    expect(boundary.vm.detailState).toBe('missing');
    expect(boundary.details).toBeUndefined();
    expect(boundary.retry?.disabled).toBe(true);
});
