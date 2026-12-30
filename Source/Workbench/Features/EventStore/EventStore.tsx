// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { DefaultLayout } from "../../Layout/Default/DefaultLayout";
import { Navigate, Route, Routes } from "react-router-dom";
import { IMenuItemGroup } from "../../Layout/Default/Sidebar/MenuItem/MenuItem";
import * as mdIcons from 'react-icons/md';
// import * as devIcons from 'react-icons/di';
// import * as gameIcons from 'react-icons/gi';
import { EventTypes } from "./General/EventTypes/EventTypes";
import { EventSources } from './General/EventSources/EventSources';
import { Observers } from "./Namespaces/Observers/Observers";
import { Projections } from "./General/Projections/Projections";
import { FailedPartitions } from "./Namespaces/FailedPartitions/FailedPartitions";
import { FailedPartitionGroups } from "./Namespaces/FailedPartitionGroups/FailedPartitionGroups";
import { Recommendations } from "./Namespaces/Recommendations/Recommendations";
import { Jobs } from './Namespaces/Jobs/Jobs';
import { Branches } from './Namespaces/Branches/Branches';
import { Identities } from './Namespaces/Identities/Identities';
import { ClosedStreams } from './Namespaces/ClosedStreams/ClosedStreams';
import { Constraints } from './Namespaces/Constraints/Constraints';
import { Sequences as GeneralSequences } from './General/Sequences/Sequences';
import { Sinks } from './General/Sinks/Sinks';
import { Reducers } from './General/Reducers/Reducers';
import { Reactors } from './General/Reactors/Reactors';
import { ReadModelTypes } from './General/ReadModelTypes/ReadModelTypes';
import { Webhooks } from './General/Webhooks/Webhooks';
import { ExternalServices } from './General/ExternalServices/ExternalServices';
import { Secrets } from './General/Secrets/Secrets';
import { ReadModels } from './Namespaces/ReadModels/ReadModels';
import { Pivot } from './Namespaces/Pivot/Pivot';
import { Patterns } from './Namespaces/Patterns/Patterns';
import { PatternHeatmap } from './Namespaces/Patterns/PatternHeatmap';
import strings from 'Strings';
import { Namespaces } from './General/Namespaces/Namespaces';
import { Sequences } from './Namespaces/Sequences/Sequences';
import { SequenceEventDetails } from './Namespaces/Sequences/SequenceEventDetails';
import { useRelativePath } from '../../Utils/useRelativePath';
import { Users } from './System/Users/Users';
import { Applications } from './System/Applications/Applications';
import { Federation } from './System/Federation/Federation';
import { ConnectedClients } from './System/ConnectedClients/ConnectedClients';
import { Servers } from './System/Servers/Servers';
import { DevelopmentTools } from './System/DevelopmentTools/DevelopmentTools';
import { AreDevelopmentToolsAvailable } from 'Features/DevelopmentTools';
import { EventsSeeding } from './General/Seeding/EventsSeeding';
import { EventsSeeding as NamespacedEventsSeeding } from './Namespaces/Seeding/EventsSeeding';
import { Captures } from './General/Captures/Captures';
import { Dashboard } from './Dashboard/Dashboard';
import { Dashboard as NamespaceDashboard } from './Namespaces/Dashboard/Dashboard';

export const EventStore = () => {
    // The server decides: development tools are only compiled into development builds, so a
    // production server reports them unavailable and the page is never offered.
    const [developmentTools] = AreDevelopmentToolsAvailable.use();
    const areDevelopmentToolsAvailable = developmentTools.data.isAvailable === true;

    const menuItems: IMenuItemGroup[] = [
        {
            items: [
                { label: strings.mainMenu.dashboard, url: ':namespace/dashboard', icon: mdIcons.MdDashboard },
                { label: strings.mainMenu.recommendations, url: ':namespace/recommendations', icon: mdIcons.MdInfo },
                { label: strings.mainMenu.jobs, url: ':namespace/jobs', icon: mdIcons.MdGroupWork },
                { label: strings.mainMenu.sequences, url: ':namespace/sequences', icon: mdIcons.MdDataArray },
                { label: strings.mainMenu.pivot, url: ':namespace/pivot', icon: mdIcons.MdTimeline },
                { label: strings.mainMenu.patterns, url: ':namespace/patterns', icon: mdIcons.MdInsights },
                { label: strings.mainMenu.patternHeatmap, url: ':namespace/pattern-heatmap', icon: mdIcons.MdGridOn },
                { label: strings.mainMenu.observers, url: ':namespace/observers', icon: mdIcons.MdAirlineStops },
                { label: strings.mainMenu.failedPartitions, url: ':namespace/failed-partitions', icon: mdIcons.MdErrorOutline },
                { label: strings.mainMenu.failedPartitionGroups, url: ':namespace/failed-partition-groups', icon: mdIcons.MdCategory },
                { label: strings.mainMenu.readModels, url: ':namespace/read-models', icon: mdIcons.MdTableView },
                { label: strings.mainMenu.branches, url: ':namespace/branches', icon: mdIcons.MdCallSplit },
                { label: strings.mainMenu.identities, url: ':namespace/identities', icon: mdIcons.MdPeople },
                { label: strings.mainMenu.closedStreams, url: ':namespace/closed-streams', icon: mdIcons.MdLock },
                { label: strings.mainMenu.constraints, url: ':namespace/constraints', icon: mdIcons.MdRule },
                { label: strings.mainMenu.general.seedData, url: ':namespace/seed-data', icon: mdIcons.MdGrain },
            ]
        },
        {
            label: strings.mainMenu.general.groupLabel,
            items: [
                { label: strings.mainMenu.dashboard, url: 'dashboard', icon: mdIcons.MdDashboard },
                { label: strings.mainMenu.general.eventTypes, url: 'event-types', icon: mdIcons.MdDataObject },
                { label: strings.mainMenu.general.eventSources, url: 'event-sources', icon: mdIcons.MdSource },
                { label: strings.mainMenu.general.readModelTypes, url: 'read-model-types', icon: mdIcons.MdTypeSpecimen },
                { label: 'Webhooks', url: 'webhooks', icon: mdIcons.MdWebhook },
                { label: 'External Services', url: 'external-services', icon: mdIcons.MdCloud },
                { label: strings.mainMenu.general.secrets, url: 'secrets', icon: mdIcons.MdKey },
                { label: strings.mainMenu.general.captures, url: 'captures', icon: mdIcons.MdCameraAlt },
                { label: strings.mainMenu.general.projections, url: ':namespace/projections', icon: mdIcons.MdTransform },
                { label: strings.mainMenu.general.namespaces, url: 'namespaces', icon: mdIcons.MdApps },
                { label: strings.mainMenu.general.seedData, url: 'seed-data', icon: mdIcons.MdGrain },
                // { label: strings.mainMenu.general.sequences, url: 'sequences', icon: mdIcons.MdDataArray },
                // { label: strings.mainMenu.general.projections, url: 'projections', icon: mdIcons.MdMediation },
                // { label: strings.mainMenu.general.reducers, url: 'reducers', icon: gameIcons.GiTransform },
                // { label: strings.mainMenu.general.reactors, url: 'reactors', icon: gameIcons.GiReactor },
                // { label: strings.mainMenu.general.sinks, url: 'sinks', icon: devIcons.DiDatabase }
            ]
        },
        {
            label: strings.mainMenu.system.groupLabel,
            items: [
                { label: strings.mainMenu.system.users, url: 'users', icon: mdIcons.MdVerifiedUser },
                { label: strings.mainMenu.system.applications, url: 'applications', icon: mdIcons.MdSecurity },
                { label: strings.mainMenu.system.connectedClients, url: 'connected-clients', icon: mdIcons.MdDevices },
                { label: strings.mainMenu.system.servers, url: 'servers', icon: mdIcons.MdDns },
                { label: strings.mainMenu.system.federation, url: 'federation', icon: mdIcons.MdSyncAlt },
                ...(areDevelopmentToolsAvailable
                    ? [{ label: strings.mainMenu.system.developmentTools, url: 'development-tools', icon: mdIcons.MdConstruction }]
                    : [])
            ]
        }
    ];

    const basePath = useRelativePath('event-store');

    return (<>
        <Routes>
            <Route path=':eventStore'
                element={<DefaultLayout menu={menuItems} basePath={`${basePath}/:eventStore`} />}>

                <Route index element={<Navigate to={'Default/dashboard'} replace />} />

                <Route path={'dashboard'} element={<Dashboard />} />
                <Route path={'event-types'} element={<EventTypes />} />
                <Route path={'event-sources'} element={<EventSources />} />
                <Route path={'read-model-types'} element={<ReadModelTypes />} />
                <Route path={'webhooks'} element={<Webhooks />} />
                <Route path={'external-services'} element={<ExternalServices />} />
                <Route path={'secrets'} element={<Secrets />} />
                <Route path={'captures'} element={<Captures />} />
                <Route path={'namespaces'} element={<Namespaces />} />
                <Route path={'seed-data'} element={<EventsSeeding />} />
                <Route path={'sequences'} element={<GeneralSequences />} />
                <Route path={'projections'} element={<Projections />} />
                <Route path={'reducers'} element={<Reducers />} />
                <Route path={'reactors'} element={<Reactors />} />
                <Route path={'sinks'} element={<Sinks />} />
                <Route path={'users'} element={<Users />} />
                <Route path={'applications'} element={<Applications />} />
                <Route path={'connected-clients'} element={<ConnectedClients />} />
                <Route path={'servers'} element={<Servers />} />
                <Route path={'federation'} element={<Federation />} />
                <Route path={'development-tools'} element={<DevelopmentTools />} />

                <Route path={':namespace'}>
                    <Route path={''} element={<Navigate to={'dashboard'} replace />} />
                    <Route path={'dashboard'} element={<NamespaceDashboard />} />
                    <Route path={'recommendations'} element={<Recommendations />} />
                    <Route path={'jobs'} element={<Jobs />} />
                    <Route path={'sequences'} element={<Sequences />} />
                    <Route path={'sequences/event/:sequenceNumber'} element={<SequenceEventDetails />} />
                    <Route path={'pivot'} element={<Pivot />} />
                    <Route path={'patterns'} element={<Patterns />} />
                    <Route path={'pattern-heatmap'} element={<PatternHeatmap />} />
                    <Route path={'observers'} element={<Observers />} />
                    <Route path={'failed-partitions'} element={<FailedPartitions />} />
                    <Route path={'failed-partition-groups'} element={<FailedPartitionGroups />} />
                    <Route path={'read-models/*'} element={<ReadModels />} />
                    <Route path={'branches'} element={<Branches />} />
                    <Route path={'projections'} element={<Projections />} />
                    <Route path={'identities'} element={<Identities />} />
                    <Route path={'closed-streams'} element={<ClosedStreams />} />
                    <Route path={'constraints'} element={<Constraints />} />
                    <Route path={'seed-data'} element={<NamespacedEventsSeeding />} />
                </Route>
            </Route>
        </Routes>
    </>);
};
