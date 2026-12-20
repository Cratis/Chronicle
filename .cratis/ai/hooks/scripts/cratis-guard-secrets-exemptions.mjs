// cratis-ai-managed: hooks/scripts/cratis-guard-secrets-exemptions.mjs
// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { spawnSync } from 'node:child_process';
import { lstatSync, readdirSync, readFileSync, realpathSync } from 'node:fs';
import { basename, isAbsolute, join } from 'node:path';

// This parser recognizes a small grammar, not arbitrary shell. Every deviation leaves the original denial intact.
const decline = () => { throw new Error('Not a supported read'); };
const literalPath = /^(?:\.?\.?\/|\/)?[a-zA-Z0-9._/-]+\/?$/;
const glob = /[*?\[\]]/;
const word = /'([^'\n]*)'|"([^"`!\\\n]*)"|([a-zA-Z0-9_./:=,+!%$@~*?\[\]{}\-]+)|([;|<\n])/y;
const sourceGlob = /^\*\.(?:cs|fs|ts|tsx|js|md|mdx|json|xml|yml|yaml|csproj|props)$/i;
// These stores are outside the baseline's literal matcher. Never clear a denial for them.
const opaqueStore = /(?:^|\/)(?:\.config\/(?:gh|gcloud|op|hub)|\.microsoft\/usersecrets|\.nuget\/nuget|\.m2)(?:\/|$)/i;
const destinations = new Set();
let remaining = 4096;
let recognizedPattern = false;

function tokenize(text) {
    const tokens = [];
    for (let at = 0; at < text.length;) {
        if (/[ \t]/.test(text[at])) { at++; continue; }
        word.lastIndex = at;
        const match = word.exec(text);
        if (!match) decline();
        const [, single, double, plain, operator] = match;
        at = word.lastIndex;
        // An attached descriptor (e.g. 2<file) does not necessarily redirect stdin.
        if (!operator && text[at] === '<') decline();
        if (!operator && at < text.length && !/[ \t;|<\n]/.test(text[at])) {
            if (/^(--(?:glob|include|exclude|regexp|file)=|-g)$/.test(plain ?? '') && /['"]/.test(text[at])) {
                tokens.push({ value: plain.replace(/=$/, ''), quote: '', operator: undefined });
                continue;
            }
            decline();
        }
        if (double?.includes('$') && !/^\$(?:\{[a-zA-Z_]\w*\}|[a-zA-Z_]\w*)(?:\/[a-zA-Z0-9._/-]+)?$/.test(double)) decline();
        tokens.push({ value: single ?? double ?? plain ?? operator, quote: single !== undefined ? "'" : double !== undefined ? '"' : '', operator });
    }
    return tokens;
}

function data(token) {
    if (!token || token.operator) decline();
    const { value, quote } = token;
    if (quote !== "'" && /[$`]/.test(value)) decline();
    if (!quote && (glob.test(value) || /[{}~]/.test(value))) decline();
    return value;
}

function path(token, bindings) {
    if (!token || token.operator) decline();
    let { value } = token;
    if (token.quote !== "'") {
        const variable = /^\$(?:\{([a-zA-Z_]\w*)\}|([a-zA-Z_]\w*))(?=\/|$)/.exec(value);
        if (variable) {
            const name = variable[1] ?? variable[2];
            const bound = bindings.get(name) ?? (name === 'HOME' ? process.env.HOME : undefined);
            if (!bound) decline();
            value = bound + value.slice(variable[0].length);
        } else if (!token.quote && value.startsWith('~/')) {
            if (!process.env.HOME) decline();
            value = process.env.HOME + value.slice(1);
        }
    }
    if (!literalPath.test(value) || value.startsWith('-') || value.split('/').includes('..')) decline();
    return value;
}

function checkEntry(value) {
    // Refuse links in the operand, even when the name it exposes is innocuous. Inspect names only.
    if (--remaining < 0 || !literalPath.test(value)) decline();
    if (/^\/proc(?:\/|$)/.test(value) || opaqueStore.test(value)) decline();
    destinations.add(value);
    const stat = lstatSync(value, { throwIfNoEntry: false });
    if (stat && !stat.isDirectory() && (!stat.isFile() || stat.nlink !== 1)) decline();
    return stat;
}

function checkPath(value, cwd, { directory = false, recurse = false, suffixes = [] } = {}) {
    let name = isAbsolute(value) ? '/' : cwd;
    for (const part of value.split('/').filter(part => part && part !== '.')) {
        name = join(name, part);
        checkEntry(name);
    }
    const stat = checkEntry(name);
    if (!stat?.isDirectory()) return name;
    if (!directory && !recurse) decline();
    if (recurse) walk(name, suffixes);
    return name;
}

function walk(root, suffixes) {
    for (const entry of readdirSync(root, { withFileTypes: true })) {
        if (--remaining < 0) decline();
        const name = join(root, entry.name);
        if (entry.isSymbolicLink()) decline();
        if (entry.isDirectory()) { checkEntry(name); walk(name, suffixes); }
        else if (!suffixes.length || suffixes.some(suffix => basename(name).toLowerCase().endsWith(suffix))) checkEntry(name);
    }
}

function filterText(token) {
    const value = data(token);
    recognizedPattern ||= /secret|password|credential/i.test(value) || glob.test(value);
    return value;
}

function checkSearchFiles(files, { recurse, exclude, suffixes }, validatePath, piped) {
    // Recursion can use the current directory even when stdin is piped or redirected.
    if (!files.length && (recurse || !piped)) decline();
    // An initial grep exclusion can leave unmatched files in scope even with later includes.
    for (const file of files) {
        const name = validatePath(file, { recurse, suffixes: exclude ? [] : suffixes }, piped);
        if (!name || !suffixes.length || lstatSync(name, { throwIfNoEntry: false })?.isDirectory()) continue;
        // Explicit files can override search filters. Do not exempt an out-of-filter operand.
        if (!suffixes.some(suffix => basename(name).toLowerCase().endsWith(suffix))) decline();
    }
}

function search(args, verb, validatePath, piped) {
    if ((verb === 'rg' && process.env.RIPGREP_CONFIG_PATH) || (verb === 'grep' && (process.env.GREP_OPTIONS || process.env.POSIXLY_CORRECT !== undefined))) decline();
    const suffixes = [], files = [];
    let explicitPattern = false, options = true, recurse = verb === 'rg', exclude = false;
    const shortFlags = verb === 'grep' ? /^-[inFwvEchrR]+$/ : /^-[inFwvch]+$/;
    const filterOption = verb === 'grep' ? /^--(?:include|exclude)$/ : /^(?:-g|--glob)$/;
    for (let i = 0; i < args.length; i++) {
        const token = args[i];
        const arg = token.value;
        if (options && arg === '--') { options = false; continue; }
        if (!options || !arg.startsWith('-') || arg === '-') { files.push(token); continue; }
        const equal = arg.startsWith('--') ? arg.indexOf('=') : -1;
        const option = equal < 0 ? arg : arg.slice(0, equal);
        const argument = () => equal < 0 ? args[++i] : { ...token, value: arg.slice(equal + 1) };
        if (filterOption.test(option)) {
            const filter = data(argument());
            // No negative or complex filters: the walk must cover every file the filter can select.
            if (!sourceGlob.test(filter)) decline();
            recognizedPattern = true;
            if (option === '--exclude') exclude = true;
            else suffixes.push(filter.slice(1).toLowerCase());
        } else if (/^(?:-e|--regexp)$/.test(option)) {
            explicitPattern = true;
            filterText(argument());
        } else if (/^(?:-f|--file)$/.test(option)) {
            explicitPattern = true;
            validatePath(argument(), {}, piped);
        } else if (verb === 'grep' && /^(?:--recursive|--dereference-recursive)$/.test(data(token))) recurse = true;
        else if (shortFlags.test(data(token))) recurse ||= /[rR]/.test(arg);
        else decline();
    }
    if (!explicitPattern) filterText(files.shift());
    checkSearchFiles(files, { recurse, exclude, suffixes }, validatePath, piped);
}

function git(args, validatePath) {
    let cwd;
    if (args[0]?.value === '-C') { cwd = validatePath(args[1], { directory: true }); args = args.slice(2); }
    const [verb, ...rest] = args.map(data);
    if (verb === 'tag' && ['-l', '--list'].includes(rest[0]) && rest.length > 1 && rest.slice(1).every(safePathspec)) {
        recognizedPattern = true;
        return;
    }
    if (verb === 'log' && rest.every(option => /^(-[0-9]+|--oneline|--no-patch)$/.test(option))) return;
    if (verb === 'status' && rest.every(option => /^(-s|--short|--porcelain)$/.test(option))) return;
    if (verb === 'show' && rest.length === 1 && rest[0] === '--no-patch') return;
    if (verb === 'ls-tree' && rest.join(' ') === '--name-only HEAD') return;
    if (verb === 'ls-files' || (verb === 'diff' && rest[0] === '--name-only')) {
        if (verb === 'diff') rest.shift();
        if (rest.length === 0) return;
        if (rest.shift() === '--' && rest.every(safePathspec)) { recognizedPattern = true; return; }
        decline();
    }
    if (verb !== 'grep') decline();
    if (rest[0] === '-n') rest.shift();
    if (rest[0] === '-e') rest.shift();
    else if (rest[0]?.startsWith('-')) decline();
    if (rest.shift() === undefined || rest.shift() !== '--' || !rest.length || !rest.every(safePathspec)) decline();
    recognizedPattern = true;
    // `git grep` without a revision, --untracked or --no-index reads tracked working-tree paths.
    // Enumerate submodule paths too: submodule.recurse can widen grep but not ls-files by default.
    const result = spawnSync('git', ['ls-files', '--recurse-submodules', '-z', '--', ...rest], { cwd: cwd ?? process.cwd(), encoding: 'utf8', timeout: 500, maxBuffer: 48000 });
    if (result.status !== 0 || (result.stdout && !result.stdout.endsWith('\0'))) decline();
    for (const file of result.stdout.split('\0').filter(Boolean)) {
        if (file.startsWith('/') || file.split('/').includes('..')) decline();
        const full = validatePath({ value: file, quote: "'" }, {}, false, cwd);
        if (lstatSync(full, { throwIfNoEntry: false })?.isDirectory()) decline();
    }
}

const safePathspec = pattern => /^[a-zA-Z0-9_./*?\[\]-]+$/.test(pattern) && !pattern.startsWith('-');
const awkProgram = /^(?:\s*\{\s*print(?:\s+\$[0-9]+)?\s*;?\s*\}\s*|\s*(?:tolower\(\$0\)|\$0)\s*!?~\s*\/[a-zA-Z0-9_| .^-]+\/\s*)$/;
const jsonProgram = /^\.(?:[a-zA-Z_]\w*(?:\.[a-zA-Z_]\w*)*)?$/;
const simpleOptions = { cat: /^-[nbs]+$/, ls: /^-[la1hFd]+$/, wc: /^-[lwc]+$/, sort: /^-[nruf]+$/, uniq: /^-[cdu]+$/ };

function findNames(args, validatePath) {
    let count = 0;
    while (args.length && !args[0].value.startsWith('-')) {
        validatePath(args.shift(), { directory: true });
        count++;
    }
    if (!count) decline();
    while (args.length) {
        switch (data(args.shift())) {
            case '-name': case '-iname': case '-path': case '-ipath': filterText(args.shift()); break;
            case '-maxdepth': if (!/^\d+$/.test(data(args.shift()))) decline(); break;
            case '-type': if (!/^[fdl]$/.test(data(args.shift()))) decline(); break;
            case '-print': break;
            default: decline();
        }
    }
}

function readerOptions(verb, args) {
    switch (verb) {
        case 'awk': if (!awkProgram.test(filterText(args.shift()))) decline(); return;
        case 'sed': if (data(args.shift()) !== '-n' || !/^\d+(?:,\d+)?p$/.test(data(args.shift()))) decline(); return;
        case 'jq': if (!jsonProgram.test(data(args.shift()))) decline(); return;
        case 'head': case 'tail':
            if (args[0]?.value === '-n') {
                args.shift();
                if (!/^\d+$/.test(data(args.shift()))) decline();
            }
            return;
        case 'cut':
            if (!/^-(?:[bcf][0-9,-]+|d[^$`])$/.test(data(args.shift()))) decline();
            if (args[0]?.value.startsWith('-f') && !/^-f[0-9,-]+$/.test(data(args.shift()))) decline();
            return;
        default:
            if (!Object.hasOwn(simpleOptions, verb)) decline();
            while (args.length && simpleOptions[verb].test(args[0].value)) data(args.shift());
    }
}

function reads(tokens, validatePath, piped) {
    const args = [];
    let stdin = piped;
    for (let i = 0; i < tokens.length; i++) {
        if (tokens[i].operator !== '<') { args.push(tokens[i]); continue; }
        if (stdin) decline();
        validatePath(tokens[++i]);
        stdin = true;
    }
    return { args, stdin };
}

function simpleCommand(tokens, cwd, bindings, piped) {
    const validatePath = (token, options, stdin, base = cwd) => stdin && token?.value === '-' ? undefined : checkPath(path(token, bindings), base, options);
    const { args, stdin } = reads(tokens, validatePath, piped);
    const verb = data(args.shift());
    if (verb === 'git') return git(args, validatePath);
    if (verb === 'rg' || verb === 'grep') return search(args, verb, validatePath, stdin);
    if (verb === 'find') return findNames(args, validatePath);
    if (verb === 'tr') {
        if (args.length !== 2 || !args.map(data).every(value => /^[a-zA-Z0-9[:\]\-]+$/.test(value))) decline();
        return;
    }
    readerOptions(verb, args);
    if (args[0]?.value === '--') args.shift();
    if (verb === 'uniq' && args.length > 1) decline(); // The second operand is an output file.
    const directory = verb === 'ls';
    if (!args.length && !stdin && !directory) decline();
    if (!args.length && directory) validatePath({ value: '.' }, { directory });
    for (const arg of args) validatePath(arg, { directory }, stdin);
}

function sequence(tokens, cwd, bindings = new Map()) {
    let piped = false;
    while (tokens.length) {
        const end = tokens.findIndex(token => token.operator && token.operator !== '<');
        const command = end < 0 ? tokens : tokens.slice(0, end);
        if (!command.length) decline();
        simpleCommand(command, cwd, bindings, piped);
        if (end < 0) return;
        piped = tokens[end].operator === '|';
        tokens = tokens.slice(end + 1);
        if (!tokens.length && piped) decline();
    }
}

function classify(tokens, cwd) {
    if (!tokens.length) decline();
    if (tokens[0].quote || tokens[0].value !== 'for') return sequence(tokens, cwd);
    const [ , variable, keyword] = tokens;
    // Avoid shell/tool configuration variables (including zsh's tied variables).
    if (variable?.quote || !/^(f|file)$/.test(variable?.value ?? '') || keyword?.quote || keyword?.value !== 'in') decline();
    const end = tokens.findIndex(token => token.operator === ';' || token.operator === '\n');
    const body = tokens.slice(end + 2, -2);
    if (end < 4 || tokens[end + 1]?.quote || tokens[end + 1]?.value !== 'do' || !/[;\n]/.test(tokens.at(-2)?.operator ?? '') ||
        tokens.at(-1)?.quote || tokens.at(-1)?.value !== 'done' || !body.length) decline();
    recognizedPattern = true;
    for (const token of tokens.slice(3, end)) {
        const value = path(token, new Map());
        checkPath(value, cwd, { directory: true });
        sequence(body, cwd, new Map([[variable.value, value]]));
    }
}

try {
    const cwd = process.argv[2];
    if (!cwd || !isAbsolute(cwd) || !literalPath.test(cwd) || !lstatSync(cwd).isDirectory()) decline();
    process.chdir(cwd);
    const text = readFileSync(0, 'utf8').trim();
    if (text.length > 8192) decline();
    classify(tokenize(text), realpathSync(cwd));
    if (!recognizedPattern) decline();
    destinations.add(cwd);
    const manifest = [...destinations].join('\n');
    if (manifest.length > 48000) decline();
    process.stdout.write(manifest + '\n');
} catch {
    process.exitCode = 1;
}
