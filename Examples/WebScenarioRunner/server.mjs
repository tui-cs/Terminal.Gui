import { execFileSync } from 'node:child_process';
import { fileURLToPath } from 'node:url';
import { dotnet, startTerminalHost } from '../../Terminal.Gui.Web/host.mjs';

const cwd = fileURLToPath(new URL('../../', import.meta.url));
const runner = process.env.SCENARIO_RUNNER_DLL ??
    fileURLToPath(new URL('../ScenarioRunner/bin/Debug/net10.0/ScenarioRunner.dll', import.meta.url));
const scenarios = JSON.parse(execFileSync(dotnet, [runner, 'list', '--json'], {
    cwd, encoding: 'utf8', timeout: 15000
}).replace(/^\uFEFF/, ''));
const applications = new Map(scenarios.map(({ name }) => [name, [runner, 'run', name, '--driver', 'ansi']]));
startTerminalHost({
    entry: import.meta.url,
    cwd,
    applications,
    selector: 'scenario',
    json: new Map([['/scenarios', scenarios]]),
    stopHeader: 'x-scenario-runner-stop'
});
