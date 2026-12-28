// cratis-ai-managed: harnesses/copilot/hooks.mjs
// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { statSync } from 'node:fs';
import { dirname, isAbsolute, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import { patchTargets, readHookInput, runShellGuards, runWriteGuard } from '../../hooks/scripts/cratis-shell-guards.mjs';

const scripts = resolve(dirname(fileURLToPath(import.meta.url)), '../../hooks/scripts');
const inputLimit = 16 * 1024 * 1024;
const inputDeadlineMs = 2_000;

function deny(reason) {
    return { code: 2, output: { permissionDecision: 'deny', permissionDecisionReason: reason }, reason };
}

function checkOtherTool(tool) {
    if (tool === 'powershell' || tool === 'pwsh') return deny('PowerShell commands are not covered by the Cratis shell guards.');
    if (tool === 'write_bash' || tool === 'write_powershell') return deny('Interactive shell input cannot be checked reliably by the Cratis shell guards.');
    if (tool === 'read_bash' || tool === 'list_bash' || tool === 'stop_bash') return { code: 0 };
    if (['sh', 'zsh', 'cmd', 'run_task', 'create_and_run_task'].includes(tool) || /bash|shell|pwsh|terminal|exec|command/i.test(tool)) return deny('This shell-like tool is not covered by the Cratis shell guards.');
    return { code: 0 };
}

function toolArguments(payload) {
    const args = payload.toolArgs ?? payload.tool_input;
    return (typeof args === 'string' ? JSON.parse(args) : args) ?? {};
}

function canonicalPayload(payload, tool_name, tool_input) {
    const { cwd } = payload;
    if (typeof cwd !== 'string' || !isAbsolute(cwd) || !statSync(cwd).isDirectory()) throw new Error('Invalid working directory.');
    return {
        hook_event_name: 'PreToolUse', tool_name, tool_input, cwd,
        session_id: payload.sessionId ?? payload.session_id ?? 'copilot',
    };
}

const fileTools = ['create', 'edit', 'apply_patch'];

function editTargets(payload, tool) {
    if (tool === 'apply_patch') {
        // Copilot CLI sends the patch as a bare string, not as encoded arguments.
        const args = payload.toolArgs ?? payload.tool_input;
        return patchTargets(typeof args === 'string' ? args : args.input);
    }
    const { path } = toolArguments(payload);
    return typeof path === 'string' && path.trim() && !/\p{Cc}/u.test(path) ? [path] : [];
}

async function guardFileTool(payload, tool, options) {
    const paths = editTargets(payload, tool);
    if (!paths.length) return { denied: 'This Copilot file-tool call names no file that the write guard can check.' };
    return runWriteGuard(canonicalPayload(payload, 'Edit', {}), paths, options);
}

async function guardShellTool(payload, options) {
    const canonical = normalizeShellPayload(payload);
    return canonical ? runShellGuards(canonical, options) : { denied: 'Malformed Copilot shell-hook payload.' };
}

function normalizeShellPayload(payload) {
    try {
        const { command } = toolArguments(payload);
        if (typeof command !== 'string' || !command.trim() || command.includes('\0')) return;
        return canonicalPayload(payload, 'Bash', { command });
    } catch {
        // An invalid argument string or an inaccessible directory cannot be guarded.
        return;
    }
}

/** Options are for isolated tests; the native entrypoint uses the managed scripts and deadlines. */
export async function copilotGuard(input, { scriptsDirectory = scripts, executable = 'bash', timeoutMs = 10_000, totalBudgetMs = 20_000 } = {}) {
    try {
        const payload = JSON.parse(input);
        const name = payload?.toolName ?? payload?.tool_name;
        if (typeof name !== 'string' || !name.trim()) return deny('Malformed Copilot tool-hook payload.');
        const tool = name.toLowerCase();
        const isFileTool = fileTools.includes(tool);
        if (!isFileTool && tool !== 'bash' && tool !== 'run_in_terminal') return checkOtherTool(tool);
        const options = { scriptsDirectory, executable, timeoutMs, totalBudgetMs };
        const { denied, context } = await (isFileTool ? guardFileTool(payload, tool, options) : guardShellTool(payload, options));
        if (typeof denied === 'string') return deny(denied);
        if (!context) return deny('Copilot guard received an invalid denial reason.');
        return { code: 0, context };
    } catch {
        return deny('Copilot guard could not validate its input or run the managed guards.');
    }
}

if (process.argv[1] && resolve(process.argv[1]) === fileURLToPath(import.meta.url)) {
    const result = await readHookInput({ limit: inputLimit, deadlineMs: inputDeadlineMs }).then(input => copilotGuard(input), () => deny('Malformed or incomplete Copilot hook input.'));
    if (result.output) process.stdout.write(`${JSON.stringify(result.output)}\n`);
    if (result.reason) process.stderr.write(`${result.reason}\n`);
    else if (result.context?.length) process.stderr.write(`${result.context.join('\n')}\n`);
    process.exitCode = result.code;
}
