// /guide (owner, 25.11.2026: from the Figma page "Guide"). The current text: field defaults in Payload
// (Pages → Guide Page) and the page fallback. Each section's picture is chosen by its `figure` field.
export const GUIDE = {
  seo: {
    title: 'The Norns · Guide: how it works',
    description: 'How The Norns reads the EVE combat log and what it shows: telemetry, Standard and Competition modes, statistics, alarms, settings, Tuning and Carousel.',
  },
  label: 'GUIDE · HOW IT WORKS',
  title: 'From the first log line to the last anom of the session.',
  lead: 'What The Norns reads, what it shows on the hull and where you change it. Written for EDENCOM and smartbomb packs krabbing null-sec havens: a smartbombing anchor, or a frigate runner, with a Thunder pack of Skybreakers, Stormbringers and Thunderchilds.',
  meta: ['~6 MIN READ', 'APP {version}', 'WINDOWS 10 / 11', 'READS LOCAL LOGS ONLY'],
  indexTitle: 'ON THIS PAGE',
  sections: [
    {
      anchor: 'log', figure: 'log', label: '01 · LOG', tag: '', title: 'It reads what EVE already writes.',
      lead: "Every hit, miss and bounty goes into the client's text logs. The Norns tails them, read-only, one file per client. That is the whole input.",
      facts: [
        { key: 'SOURCE', text: 'Documents\\EVE\\logs\\Gamelogs, plus the "EVE - <pilot>" window titles' },
        { key: 'ACCESS', text: 'Read-only. No input to the game, no memory reading, no injection' },
        { key: 'LOG LAMP', text: 'Lit on the hull while a log is tailed' },
        { key: 'NO CLIENT', text: 'The power display shorts out red and the empty graph says so' },
        { key: 'NETWORK', text: 'Updates only (GitHub). A switch in Settings → General turns the check off' },
      ],
      plus: ['Log reading', 'Read-only', 'No-client alarm'],
    },
    {
      anchor: 'telemetry', figure: 'telemetry', label: '02 · TELEMETRY', tag: '', title: 'Log lines become numbers you trust.',
      lead: 'The numbers your FC actually asks for: is the pack applying, are the bombs cycling, what did the site pay.',
      facts: [
        { key: 'VORTON DPS', text: "Each pilot's outgoing DPS, last 60 s, one line each. Fleet total, last 10 s" },
        { key: 'FRIENDLY ARCS', text: 'Arcs that bounce onto your own anchor are filtered out. Only rat damage counts' },
        { key: 'SMARTBOMBS', text: "Each module's cycle against its best cycle in this site" },
        { key: 'ISK GRID', text: "Every client's bounties as a heat grid. This site's ISK and the session's" },
        { key: 'DAMAGE PROFILE', text: 'Rat faction from the log; incoming EM / Thermal / Kinetic / Explosive' },
      ],
      plus: ['Vorton projector', 'Smartbombs module', 'ISK grid', 'Damage profile'],
    },
    {
      anchor: 'modes', figure: 'modes', label: '03 · MODES', tag: '', title: 'Standard or Competition.',
      lead: 'Two ways a pack runs havens. Pick one in Settings → Modes; the hull changes with it.',
      facts: [
        { key: 'STANDARD', text: 'A smartbombing anchor (Nestor, Machariel, Praxis) tanks and clears the frigs; the Thunder pack chains arcs through the spawn' },
        { key: 'COMPETITION', text: 'Several packs share the system. A fast frigate runner pulls aggro and carries the lightning: Thunderchild arcs hit the runner and jump to the rats' },
        { key: 'LIGHTNING ROD', text: 'Replaces Smartbombs: damage put through the runner, its intake against its reps, a live ECG of every hit' },
        { key: 'SETUP', text: 'Runner resists, reps and the Vorton shot damage, in Settings → Modes' },
      ],
      plus: ['Standard mode', 'Competition mode', 'Lightning rod ECG'],
    },
    {
      anchor: 'statistics', figure: 'statistics', label: '04 · STATISTICS', tag: '', title: 'Every anom counted. Every ISK kept.',
      lead: 'No spreadsheet, no forgotten clicks. The fleet warp is the clock.',
      facts: [
        { key: 'TIMER', text: 'Starts on the fleet warp. The clear time (warp to warp) shows while you warp to the next anom' },
        { key: 'RE-WARP', text: 'A warp with no damage since the last one (site taken, bad warp) turns the timer red. Not counted' },
        { key: 'SESSIONS', text: 'Length, anoms, mean time per site, ★ faction spawns, titans, dreads, ISK' },
        { key: 'CALENDAR', text: 'A day or a period. Read logs adds spawns from your old logs' },
        { key: 'STORAGE', text: '%LOCALAPPDATA%\\The Norns, kept across updates' },
      ],
      plus: ['Anomaly timer', 'Re-warp detection', 'Session statistics', 'Calendar', 'Read logs'],
    },
    {
      anchor: 'alarms', figure: 'alarms', label: '05 · ALARMS', tag: '', title: 'Save the ships. Take the loot.',
      lead: 'The hull itself tells you what just landed on grid, within seconds of the first shot.',
      facts: [
        { key: 'TITAN', text: 'The whole hull heats red. Align out and save the fleet' },
        { key: 'DREAD', text: "Angel, Blood, Guristas, Sansha's, Serpentis and their faction versions: the hull heats yellow. Fight or leave" },
        { key: 'FACTION ★', text: 'A commander battleship: a ★ in the counter, so its drop is not left behind' },
        { key: 'SOUND', text: 'Three pulses for titan / dread; faction and dry re-warp sounds; one volume. Off by default' },
        { key: 'TRAY', text: 'The icon flashes red or yellow when the body is hidden' },
      ],
      plus: ['Titan / dread alerts', 'Faction spawn ★', 'Alert sounds', 'Tray alerts'],
    },
    {
      anchor: 'settings', figure: 'settings', label: '06 · SETTINGS', tag: '', title: 'Made to sit next to the game.',
      lead: 'Open Settings from the ノルン badge or the tray menu. Every window follows it live.',
      facts: [
        { key: 'GENERAL', text: 'Language (7), update check, sounds, start and close to tray' },
        { key: 'DISPLAY', text: 'Power display animation (Working, Cube wave, ノルン, Warp) with live previews' },
        { key: 'LOOK', text: 'Eye comfort and hull tone; UI scale 100 / 125 / 150 %' },
        { key: 'COMPACT', text: 'The green key: a short hull for a screen full of clients' },
        { key: 'POTATO', text: '5 fps, no glow: about 3.5 % of one CPU core' },
      ],
      plus: ['Eye comfort', 'UI scale', 'Compact mode', 'Potato mode', '7 languages'],
    },
    {
      anchor: 'tuning', figure: 'tuning', label: '07 · TUNING', tag: 'NEW IN 1.7.0', title: 'The numbers behind the logic.',
      lead: 'For pilots who want to tune how the app reads their fleet. A warning comes first.',
      facts: [
        { key: 'OPEN', text: 'The flask key in the Settings header' },
        { key: 'PAGES', text: 'Log, Vorton projector, Smartbombs, Anomaly timer, ISK grid, Alerts, Lightning rod' },
        { key: 'A VALUE', text: 'Slider (Ctrl + wheel, or type it), its limits, its default, a reset key, one line on what it does' },
        { key: 'TUNED', text: 'Changed values are lit, the band says TUNED, the flask breathes' },
        { key: 'UNDO', text: 'Delete custom tuning puts every value back. The Inspector shows the log lines as The Norns reads them' },
      ],
      plus: ['Tuning', 'Inspector', 'TUNED band'],
    },
    {
      anchor: 'carousel', figure: 'carousel', label: '08 · CAROUSEL', tag: 'OFF BY DEFAULT', title: 'One client in front, the rest in reach.',
      lead: 'For pilots who fly several clients in one pack. Turn it on in Settings → Carousel.',
      facts: [
        { key: 'PREVIEW', text: "The active EVE window's live picture on the power display, with the pilot's name" },
        { key: 'SWITCH', text: 'Next / previous hotkeys, the wheel over the display, or a click on a client square' },
        { key: 'ORDER', text: 'Drag rows in the clients table; the window you leave can be minimized; a pin keeps one open' },
        { key: 'PASSIVE', text: 'It brings the window you pick to the front, as the taskbar does. Nothing is sent to the game' },
      ],
      plus: ['Client preview', 'Switch hotkeys', 'Pilot name on display'],
    },
  ],
  glossaryLabel: 'GLOSSARY',
  glossaryTitle: 'Words the app, and your FC, use.',
  glossary: [
    { term: 'Krab, krabbing', text: 'Farming ISK from rats. Here: running null-sec anoms with a pack.' },
    { term: 'Anom, haven', text: "A combat anomaly. Rock and gas havens are this pack's usual sites." },
    { term: 'Rats', text: 'NPC ships. Their bounties fill the ISK grid.' },
    { term: 'Thunder pack', text: 'EDENCOM gunboats with Vorton projectors: Skybreaker, Stormbringer, Thunderchild.' },
    { term: 'Anchor', text: 'The smartbombing battleship the pack orbits: Nestor, Machariel, Praxis.' },
    { term: 'Runner', text: 'Competition mode: the fast frigate that pulls aggro and carries the lightning.' },
    { term: 'Arc, chain', text: 'A Vorton shot jumping from the first target to the ships around it.' },
    { term: 'Faction spawn ★', text: 'A rare commander battleship with a valuable drop.' },
    { term: 'Dread, titan spawn', text: 'A pirate capital landing in the site: time to decide, or to align out.' },
    { term: 'Re-warp', text: 'A warp with no damage since the last one: not a cleared site.' },
  ],
  cta: {
    title: 'Ready for your next anom?',
    primaryLabel: 'Download {version}',
    secondaryLabel: 'Questions? FAQ',
    secondaryUrl: '/#faq',
    meta: 'Windows 10 / 11 · free · MIT · reads local logs only',
  },
}

export const GUIDE_FIGURES = ['log', 'telemetry', 'modes', 'statistics', 'alarms', 'settings', 'tuning', 'carousel'] as const
