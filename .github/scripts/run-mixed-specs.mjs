// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

// Ordinary dispatch and the shared executable invocation used by SQL/integration shards.
// Source contracts are mocks, NOT collector acceptance: Linux production hits and real
// negative/deadline/process-tree proof remain required in the coherent owner candidate.
import { readFile, readdir, mkdir, mkdtemp, access, writeFile, unlink } from 'node:fs/promises';
import path from 'node:path';
import { pathToFileURL } from 'node:url';
import { runProcess } from './mixed-specs-process.mjs';
import { decode, validateTrx, validateCoverage, coverageFiles } from './mixed-specs-results.mjs';
import { ordinaryProjects, ordinaryFilter, inventory } from './mixed-specs-selection.mjs';
import { ORDINARY_SHARDS, ordinaryShardIds, parseShardArgs, sourcePlan, sameProjects, receiptFor } from './spec-shards.mjs';
import { CORE_PROJECT, coreUnitId, checkPartition, loadPartition, partFilter } from './core-spec-partition.mjs';

// Preserve the existing import surface for contract consumers.
export { runProcess } from './mixed-specs-process.mjs';
export { parseXml, validateTrx, validateCoverage } from './mixed-specs-results.mjs';
export { v3Projects, shippingProjects, shippingRunners, ordinaryFilter, validateSelection, inventory } from './mixed-specs-selection.mjs';
const fail = message => { throw new Error(message); };

// dotnet-coverage documents ONE child command string. Quote each argument for
// .NET command-line parsing, never for a shell; reject control characters.
// dotnet-coverage takes the first token of the child command literally, quotes included, so the
// executable stays unquoted and must be a plain path. Every argument is quoted.
export function childCommand(executable, args) {
    if (!/^[\w./+-]+$/.test(executable)) fail(`Child executable must be a plain path without spaces or quotes: ${executable}`);
    return [executable, ...args.map(value => {
        if (/[\x00-\x1f\x7f]/.test(value)) fail('Control character in child argument');
        return `"${value.replace(/(\\*)"/g, '$1$1\\"').replace(/(\\+)$/g, '$1$1')}"`;
    })].join(' ');
}
export function invocation(info, { directory, filter, timeout, coverage = true, classWatchdog = false }) {
    if (info.runner !== 'v3') fail(`${info.project}: executable v3 runner required`);
    const args = [info.dll, ...(filter ? ['-filterVSTest', filter] : []), '-result-trx', path.join(directory, 'results.trx')];
    // Only ordinary mixed dispatch opts in. Other callers keep their reporters
    // and whole-session deadline. Disable ANSI colors to keep xUnit's JSON parseable.
    if (classWatchdog) args.push('-noAutoReporters', '-noColor', '-reporter', 'json', '-diagnostics', '-longRunning', '120');
    if (!coverage) return { command: 'dotnet', args, timeout };
    return { command: 'dotnet', args: ['tool', 'run', 'dotnet-coverage', '--', 'collect', '-f', 'cobertura', '-o', path.join(directory, 'coverage.cobertura.xml'), childCommand('dotnet', args)], timeout };
}
export async function runProject(info, options, execute = runProcess) {
    const started = performance.now();
    let exitCode = 1;
    console.log(`[specs] start project=${info.project} elapsed=0ms exit=pending`);
    try {
        const result = await collectProject(info, options, execute);
        exitCode = 0;
        return result;
    } catch (error) {
        exitCode = error.exitCode ?? 1;
        throw error;
    } finally {
        console.log(`[specs] finish project=${info.project} elapsed=${Math.round(performance.now() - started)}ms exit=${exitCode}`);
    }
}

async function collectProject(info, options, execute) {
    const call = invocation(info, options);
    await access(path.resolve(options.root, info.dll));
    if ((await readdir(options.directory)).length) fail(`${info.project}: results directory must be fresh and empty`);
    const execution = { cwd: options.root, timeout: call.timeout };
    if (options.classWatchdog) execution.specProgress = { directory: options.directory };
    const child = await execute(call.command, call.args, execution);
    if (child.code !== 0) throw Object.assign(new Error(`${info.project}: child exited ${child.code}`), { exitCode: child.code });
    const identities = validateTrx(await readFile(path.join(options.directory, 'results.trx'), 'utf8'));
    if (options.coverage === false) {
        console.log(`${info.project}: ${identities.length} results`);
        return;
    }
    const files = await coverageFiles(options.directory);
    if (files.length !== 1) fail(`${info.project}: expected one fresh Cobertura file`);
    const production = await validateCoverage(await readFile(files[0], 'utf8'), options.root, info.coverageRoots);
    console.log(`${info.project}: ${identities.length} results; production hit ${production}`);
}
function positiveId(value) { return Number.isSafeInteger(value) && value > 0; }
function apiPageRecords(page, key) {
    if (!Array.isArray(page?.[key])) fail(`Malformed producer API page: ${key}`);
    return page[key];
}
const MAX_OFFENDERS = 10;
function printable(value) {
    if (value === null || ['string', 'number', 'boolean', 'bigint', 'undefined'].includes(typeof value)) return String(value);
    try { return JSON.stringify(value) ?? '<unprintable>'; } catch { return '<unprintable>'; }
}
function describeRecord(record) {
    return `${printable(record?.name ?? 'unnamed')} attempt ${printable(record?.run_attempt ?? 'n/a')}`;
}
function identityOffenders(records) {
    const byId = new Map();
    for (const record of records) {
        const id = record?.id;
        byId.set(id, [...(byId.get(id) ?? []), record]);
    }
    const offenders = [];
    for (const [id, group] of byId) {
        if (!positiveId(id)) offenders.push(`invalid id ${printable(id)} (${group.map(describeRecord).join(', ')})`);
        else if (group.length > 1) offenders.push(`duplicate id ${printable(id)} (${group.map(describeRecord).join(', ')})`);
    }
    const shown = offenders.slice(0, MAX_OFFENDERS).join('; ');
    return offenders.length > MAX_OFFENDERS ? `${shown}; +${offenders.length - MAX_OFFENDERS} more` : shown;
}
function apiRecords(pages, key) {
    if (!Array.isArray(pages) || !pages.length) fail(`Missing producer API pages: ${key}`);
    const records = pages.flatMap(page => apiPageRecords(page, key));
    if (pages.some(page => page.total_count !== records.length)) fail(`Incomplete producer API pagination: ${key}`);
    const ids = records.map(record => record?.id);
    const validIds = [ids.every(positiveId), new Set(ids).size === ids.length].every(Boolean);
    if (!validIds) fail(`Invalid/duplicate producer API identities: ${key} — ${identityOffenders(records)}`);
    return records;
}
function producerCandidates(jobs, shard) {
    const base = `specs-other (${shard})`;
    const candidates = jobs.filter(job => typeof job.name === 'string' && (job.name === base || job.name.endsWith(` / ${base}`)));
    // With the same base suffix, distinct full names identify distinct caller prefixes.
    if (new Set(candidates.map(job => job.name)).size > 1) fail(`Ambiguous producer caller: shard ${shard}`);
    return candidates;
}
function producerJob(jobs, shard, context) {
    const candidates = producerCandidates(jobs, shard);
    for (const job of candidates) {
        const valid = [job.run_id === Number(context.runId), positiveId(job.run_attempt),
            job.run_attempt <= Number(context.runAttempt), typeof job.head_sha === 'string', Boolean(job.head_sha)].every(Boolean);
        if (!valid) fail(`Invalid producer job context: shard ${shard}`);
    }
    const attempts = candidates.map(job => job.run_attempt);
    if (new Set(attempts).size !== attempts.length) fail(`Duplicate producer attempts: shard ${shard}`);
    const latest = candidates.find(job => job.run_attempt === Math.max(...attempts));
    if (latest?.status !== 'completed' || latest.conclusion !== 'success') fail(`Missing successful latest producer: shard ${shard}`);
    return latest;
}
function producerArtifact(artifacts, job, shard, context) {
    const artifactName = `coverage-results-specs-other-${shard}`;
    const matches = artifacts.filter(artifact => artifact.name === artifactName);
    // Preserve the rerun rule: multiple same-name artifacts are ambiguous, even if one is newer or expired.
    if (matches.length !== 1) fail(`Missing/duplicate producer artifact: ${artifactName}`);
    const artifact = matches[0];
    const created = Date.parse(artifact.created_at);
    const valid = [artifact.expired === false, artifact.workflow_run?.id === Number(context.runId),
        artifact.workflow_run?.head_sha === job.head_sha, Number.isFinite(created),
        created >= Date.parse(job.started_at), created <= Date.parse(job.completed_at)].every(Boolean);
    if (!valid) fail(`Stale or invalid producer artifact: ${artifactName}`);
    return { shard, runAttempt: String(job.run_attempt), artifactId: artifact.id, artifactName };
}
export function selectProducerArtifacts(jobPages, artifactPages, context) {
    const jobs = apiRecords(jobPages, 'jobs');
    const artifacts = apiRecords(artifactPages, 'artifacts');
    const ordinaryArtifacts = artifacts.filter(artifact => artifact.name?.startsWith('coverage-results-specs-other-'));
    if (ordinaryArtifacts.length !== ORDINARY_SHARDS) fail(`Expected exactly ${ORDINARY_SHARDS} producer artifacts`);
    return { context, producers: ordinaryShardIds().map(shard => producerArtifact(ordinaryArtifacts, producerJob(jobs, shard, context), shard, context)) };
}
// Large pages of a run with reruns can make the jobs listing return 5xx, and the reason is only in gh's stderr (#5871).
const PRODUCER_PAGE_SIZE = 30;
const PRODUCER_API_ATTEMPTS = 3;
const JOB_LISTING_ATTEMPTS = 5;
// One budget for all listings keeps retries inside the aggregate job's five-minute limit.
const PRODUCER_API_BUDGET = 150000;
const pause = milliseconds => new Promise(resolve => setTimeout(resolve, milliseconds));
async function producerApiPages(endpoint, context, { env, execute, wait, now, deadline }) {
    const args = ['api', '--paginate', '--slurp', `repos/${env.GITHUB_REPOSITORY}/actions/runs/${context.runId}/${endpoint}`];
    for (let attempt = 1; ; attempt++) {
        if (now() >= deadline) fail('Producer evidence API budget exhausted before producing attempt could be determined');
        const result = await execute('gh', args, { capture: true, timeout: Math.max(1000, Math.min(60000, deadline - now())) });
        if (result.code === 0) return JSON.parse(result.stdout);
        const response = (result.stderr ?? '').trim();
        const retryable = /HTTP 5\d\d/.test(response) && attempt < PRODUCER_API_ATTEMPTS && now() + attempt * 5000 + 1000 < deadline;
        if (!retryable) {
            fail(`Producer evidence API failed (${result.code}): ${response.slice(-2000) || 'no output'}`);
        }
        await wait(attempt * 5000);
    }
}
const consistentPages = (pages, key) => Array.isArray(pages) &&
    pages.every(page => page?.total_count === pages.reduce((count, entry) => count + (entry?.[key]?.length ?? 0), 0));
// Matrix jobs that expand while the run's jobs are listed change the total between pages, so the listing is read
// again. A listing that never settles is returned as it is and rejected by apiRecords.
async function settledJobPages(context, api) {
    for (let attempt = 1; ; attempt++) {
        // filter=latest returns each job's latest attempt only; filter=all grows by the whole matrix per rerun and outran the call deadline (#5967).
        const pages = await producerApiPages(`jobs?filter=latest&per_page=${PRODUCER_PAGE_SIZE}`, context, api);
        const delay = attempt * 5000;
        if (consistentPages(pages, 'jobs') || attempt >= JOB_LISTING_ATTEMPTS || api.now() + delay + 1000 >= api.deadline) return pages;
        await api.wait(delay);
    }
}
const sameJobContext = (earlier, job, attempt) => [earlier.name === job.name, earlier.run_id === job.run_id,
    earlier.run_attempt === attempt, earlier.head_sha === job.head_sha].every(Boolean);
const sameExecution = (earlier, job) => earlier.started_at === job.started_at && earlier.completed_at === job.completed_at;
const succeeded = job => job.status === 'completed' && job.conclusion === 'success';
function earlierProducer(job, jobs, shard, attempt) {
    const unresolved = reason => fail(`Cannot determine producing attempt: shard ${shard}, attempt ${attempt}: ${reason}`);
    const candidates = producerCandidates(jobs, shard);
    if (candidates.length > 1) unresolved('duplicate job');
    if (!candidates.length) return null;
    const earlier = candidates[0];
    if (!sameJobContext(earlier, job, attempt)) unresolved('invalid job context');
    if (!sameExecution(earlier, job)) return null;
    if (!succeeded(earlier)) unresolved('inconsistent execution');
    return earlier;
}
async function producingJobs(jobPages, context, api) {
    const jobs = apiRecords(jobPages, 'jobs');
    let producers = ordinaryShardIds().map(shard => producerJob(jobs, shard, context));
    const pending = new Set(ordinaryShardIds());
    // Failed-jobs reruns copy successful jobs with NEW ids/run_attempt but ORIGINAL execution
    // timestamps. Stop each shard's walk at a missing job or a different execution.
    for (let attempt = Number(context.runAttempt) - 1; attempt >= 1 && pending.size; attempt--) {
        const pages = await producerApiPages(`attempts/${attempt}/jobs?per_page=${PRODUCER_PAGE_SIZE}`, context, api);
        const earlier = apiRecords(pages, 'jobs');
        producers = producers.map((job, index) => {
            const shard = index + 1;
            if (!pending.has(shard)) return job;
            const carried = earlierProducer(job, earlier, shard, attempt);
            if (carried) return carried;
            pending.delete(shard);
            return job;
        });
    }
    return [{ jobs: producers, total_count: producers.length }];
}
export async function loadProducerEvidence(context, { env = process.env, execute = runProcess, wait = pause, now = Date.now } = {}) {
    if (!/^[\w.-]+\/[\w.-]+$/.test(env.GITHUB_REPOSITORY ?? '')) fail('Missing/invalid producer repository');
    if (!/^[1-9]\d*$/.test(context.runId) || !/^[1-9]\d*$/.test(context.runAttempt)) fail('Invalid producer run/attempt');
    const api = { env, execute, wait, now, deadline: now() + PRODUCER_API_BUDGET };
    const latest = await settledJobPages(context, api);
    const artifacts = [];
    // Exact-name queries exclude concurrent uploads that shift pagination of the whole run's artifacts (#6022).
    for (const shard of ordinaryShardIds()) {
        const name = encodeURIComponent(`coverage-results-specs-other-${shard}`);
        const pages = await producerApiPages(`artifacts?name=${name}&per_page=${PRODUCER_PAGE_SIZE}`, context, api);
        artifacts.push(...apiRecords(pages, 'artifacts'));
    }
    const jobs = await producingJobs(latest, context, api);
    return selectProducerArtifacts(jobs, [{ artifacts, total_count: artifacts.length }], context);
}
export function unitInfos(ids, ordinary, parts) {
    return ids.map(id => {
        const project = ordinary.find(info => info.project === id);
        if (project) return project;
        const part = parts.find(candidate => coreUnitId(candidate.part) === id);
        const core = ordinary.find(info => info.project === CORE_PROJECT);
        if (!part || !core) fail(`Unknown ordinary spec unit ${id}`);
        return { ...core, unitId: id, corePart: part.part, partFilter: partFilter(part.units.map(unit => unit.prefix)) };
    });
}
export async function main(args = process.argv.slice(2), { root = process.cwd(), execute = runProcess } = {}) {
    const shardId = parseShardArgs(args);
    const receiptPath = path.join(root, 'coverage-results', 'shard-receipt.json');
    if (shardId) await unlink(receiptPath).catch(error => { if (error.code !== 'ENOENT') throw error; });
    const settings = await readFile(path.join(root, 'specs.runsettings'), 'utf8');
    const timeouts = [...settings.matchAll(/<TestSessionTimeout>(\d+)<\/TestSessionTimeout>/g)];
    const filters = [...settings.matchAll(/<TestCaseFilter>([^<]+)<\/TestCaseFilter>/g)];
    if (timeouts.length !== 1 || filters.length !== 1 || Number(timeouts[0][1]) <= 0) fail('Unsupported runsettings: expected one deadline and filter');
    const filter = `(${ordinaryFilter})&(${decode(filters[0][1])})`;
    const infos = await inventory(root, execute); // All 31 spec projects + 3 shipping packages, before launching any test.
    await mkdir(path.join(root, 'coverage-results'), { recursive: true });
    const output = await mkdtemp(path.join(root, 'coverage-results', 'mixed-'));
    const ordinary = ordinaryProjects(infos);
    const shard = shardId ? (await sourcePlan(root)).find(s => s.shard === shardId) : null;
    const parts = shard ? await checkPartition(root, await loadPartition()) : [];
    const selected = shard ? unitInfos(shard.projects, ordinary, parts) : ordinary;
    if (shard) sameProjects(selected.map(info => info.unitId ?? info.project), shard.projects, 'Evaluated shard');
    const completed = [];
    for (const info of selected) {
        const suffix = info.corePart ? `-core-part-${info.corePart}` : '';
        const directory = path.join(output, `${info.assemblyName}-${info.tfm}${suffix}`);
        await mkdir(directory); // No reuse, caching or duplicate output assembly identities.
        const started = performance.now();
        const unitFilter = info.partFilter ? `${filter}&${info.partFilter}` : filter;
        await runProject(info, { root, directory, filter: unitFilter, timeout: Number(timeouts[0][1]), classWatchdog: true }, execute);
        const id = info.unitId ?? info.project;
        completed.push(id);
        console.log(`Spec project completed: ${id}; ${((performance.now() - started) / 1000).toFixed(3)} seconds including validation`);
    }
    if (shard) await writeFile(receiptPath, JSON.stringify(receiptFor(shard, completed), null, 2) + '\n', { flag: 'wx' });
}
if (process.argv[1] && import.meta.url === pathToFileURL(path.resolve(process.argv[1])).href) {
    main().catch(error => { console.error(error.message); process.exitCode = error.exitCode ?? 1; });
}
