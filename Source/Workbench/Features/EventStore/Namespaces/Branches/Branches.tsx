// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import strings from 'Strings';
import { useParams } from 'react-router-dom';
import { Column, DataPage } from '@cratis/components/DataPage';
import { AllBranches, AllBranchesParameters, BranchInformation } from 'Features/Branches';
import { type EventStoreAndNamespaceParams } from 'Shared';
import { Page } from 'Components/Common/Page';
import { BranchDetails } from './BranchDetails';
import { getBranchKindLabel, getBranchStatusLabel, getForkPointLabel, getLeaseLabel, getOriginLabel } from './branchLabels';

const kind = (branch: BranchInformation) => getBranchKindLabel(branch.kind);
const origin = (branch: BranchInformation) => getOriginLabel(branch);
const forkPoint = (branch: BranchInformation) => getForkPointLabel(branch);
const lease = (branch: BranchInformation) => getLeaseLabel(branch);
const status = (branch: BranchInformation) => getBranchStatusLabel(branch.status);

export const Branches = () => {
    const params = useParams<EventStoreAndNamespaceParams>();
    const branchStrings = strings.eventStore.namespaces.branches;

    const queryArgs: AllBranchesParameters = {
        eventStore: params.eventStore!,
        namespace: params.namespace!
    };

    return (
        <Page title={branchStrings.title}>
            <DataPage
                title={branchStrings.title}
                query={AllBranches}
                queryArguments={queryArgs}
                dataKey='namespace'
                detailsComponent={BranchDetails}
                emptyMessage={branchStrings.empty}>

                <DataPage.Columns>
                    <Column field='name' header={branchStrings.columns.name} sortable />
                    <Column field='id' header={branchStrings.columns.id} sortable />
                    <Column field='kind' header={branchStrings.columns.kind} sortable body={kind} />
                    <Column field='origin' header={branchStrings.columns.origin} sortable body={origin} />
                    <Column field='forkPoint' header={branchStrings.columns.forkPoint} sortable body={forkPoint} />
                    <Column field='leaseExpires' header={branchStrings.columns.lease} sortable body={lease} />
                    <Column field='status' header={branchStrings.columns.status} sortable body={status} />
                </DataPage.Columns>
            </DataPage>
        </Page>
    );
};
