const picker = document.querySelector('#scenario');
const pickerMenu = document.querySelector('#scenario-picker');
const pickerSummary = pickerMenu.querySelector('summary');
const pickerSelection = document.querySelector('#scenario-selection');
const run = document.querySelector('#run');
const stop = document.querySelector('#stop');
const status = document.querySelector('#status');
const shortcut = document.querySelector('#shortcut');
const platform = navigator.userAgentData?.platform || navigator.platform;
const quitHint = /Mac|iPhone|iPad|iPod/.test(platform) ? '⌘W to Quit' : 'Ctrl+W to Quit';
shortcut.textContent = quitHint;

let client;
let terminal;
let imageAddon;

function updatePicker() {
    pickerSelection.textContent = picker.value || 'Choose scenario';
    pickerSummary.setAttribute('aria-disabled', String(picker.disabled));
}

pickerSummary.addEventListener('click', event => {
    if (picker.disabled) event.preventDefault();
});
pickerMenu.addEventListener('toggle', () => {
    if (pickerMenu.open) picker.focus();
});
picker.addEventListener('change', updatePicker);
picker.addEventListener('click', event => {
    if (!(event.target instanceof HTMLOptionElement)) return;
    pickerMenu.open = false;
    pickerSummary.focus();
});
picker.addEventListener('keydown', event => {
    if (event.key !== 'Enter' && event.key !== 'Escape') return;
    event.preventDefault();
    pickerMenu.open = false;
    pickerSummary.focus();
});

document.querySelector('form').addEventListener('submit', event => {
    event.preventDefault();
    if (run.disabled || !picker.value) return;

    client.connect({ params: { scenario: picker.value } });
    pickerMenu.open = false;
    picker.disabled = true;
    updatePicker();
    run.disabled = true;
    stop.disabled = false;
    status.textContent = 'Starting ' + picker.value + '…';
    shortcut.textContent = '';
});

stop.addEventListener('click', () => client.disconnect());

function onClose(event) {
    const returnFocus = document.activeElement === stop || terminal.element.contains(document.activeElement);
    picker.disabled = false;
    updatePicker();
    run.disabled = false;
    stop.disabled = true;
    shortcut.textContent = quitHint;
    status.textContent = event.reason || (event.code === 1000 ? 'Scenario stopped.' : 'Connection closed.');
    if (returnFocus) run.focus();
}

async function loadScenarios() {
    try {
        const { createTerminalGui } = await import('./terminal-gui.js');
        client = createTerminalGui(document.querySelector('#terminal'), {
            onOpen() {
                status.textContent = 'Running ' + picker.value;
                shortcut.textContent = 'Esc to Stop';
            },
            onClose
        });
        ({ terminal, imageAddon } = client);
        const response = await fetch('/scenarios');
        if (!response.ok) throw new Error('HTTP ' + response.status);
        const scenarios = await response.json();
        for (const { name, description } of scenarios) {
            const option = new Option(name, name);
            option.title = description;
            picker.add(option);
        }
        if (picker.length) picker.selectedIndex = 0;
        picker.disabled = !picker.length;
        updatePicker();
        run.disabled = !picker.length;
        status.textContent = picker.length ? 'Ready' : 'No scenarios available.';
    } catch (error) {
        status.textContent = 'Unable to load scenarios (' + error.message + ').';
    }
}

loadScenarios();
