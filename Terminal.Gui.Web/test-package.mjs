// Codex - GPT-6
import { execFileSync } from 'node:child_process';
import { cpSync, mkdtempSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { fileURLToPath } from 'node:url';

const root = fileURLToPath(new URL('./', import.meta.url));
const example = fileURLToPath(new URL('../Examples/WebCustomApp/', import.meta.url));
const project = mkdtempSync(join(tmpdir(), 'terminal-gui-web-'));

try {
    // Run npm through Node so the same command works on Windows without a shell.
    function npm(cwd, ...args) {
        return execFileSync(process.execPath, [process.env.npm_execpath, ...args], { cwd, encoding: 'utf8' });
    }

    const archive = npm(root, 'pack', '--silent', '--pack-destination', project).trim();
    const { devDependencies } = JSON.parse(readFileSync(join(example, 'package.json'), 'utf8'));
    writeFileSync(join(project, 'package.json'), JSON.stringify({
        private: true, type: 'module', dependencies: { '@terminal-gui/web': 'file:' + archive }, devDependencies
    }));
    for (const path of ['server.mjs', 'index.html', 'app.js', 'test', 'bin/Debug/net10.0']) {
        cpSync(join(example, path), join(project, path), { recursive: true });
    }

    cpSync(join(root, 'test'), join(project, 'test'), { recursive: true });

    // No example postinstall hook or top-level xterm/PTY dependencies to mask packaging errors.
    npm(project, 'install', '--install-strategy=nested', '--no-audit', '--no-fund');
    execFileSync(process.execPath, ['--test', '--test-concurrency=1'], { cwd: project, stdio: 'inherit' });
} finally {
    rmSync(project, { recursive: true, force: true });
}
