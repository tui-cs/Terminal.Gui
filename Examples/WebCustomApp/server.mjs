import { fileURLToPath } from 'node:url';
import { startTerminalHost } from '../../Terminal.Gui.Web/host.mjs';

const dll = fileURLToPath(new URL('bin/Debug/net10.0/WebCustomApp.dll', import.meta.url));
startTerminalHost({
    entry: import.meta.url,
    applications: new Map([['', [dll]]]),
    port: Number(process.env.PORT ?? 5177)
});
