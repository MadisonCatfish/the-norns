// The site's current text. Used two ways: as the defaultValue of each Payload field (a new
// document starts with what the site shows) and as the page fallback when a field is empty or
// the DB cannot be read. Edit the text in the admin; change it here only for a new default.
// Placeholders: {version} = latest release version, {installer} / {portable} = its download URLs.

export const HOME = {
  seo: {
    title: 'The Norns · Passive DPS meter for EVE Online',
    description: "Dedicated telemetry companion for EVE Online EDENCOM & Smartbomb ratting fleets. Real-time Vorton bounce DPS, warp-to-warp anomaly timer, instant dread/titan alarms, and a PvP HUD with a fight recap from your own combat log. Passive: it reads the game's logs and sends no input.",
  },
  hero: {
    label: 'PASSIVE DPS METER & FLEET TELEMETRY HUD · EVE ONLINE',
    title: 'The combat log, turned into telemetry.',
    titleAccent: 'See how hard your pack hits, what each site paid and what just landed on grid.',
    primaryLabel: 'Download {version}',
    secondaryLabel: 'Source on GitHub',
    secondaryUrl: 'https://github.com/MadisonCatfish/the-norns',
    meta: 'Windows 10 / 11 · free · MIT · reads local logs, sends no input',
    showcase: [
      { kind: 'live', label: 'STANDARD', accent: false, caption: 'A smartbombing anchor with its gunboats: Vorton DPS, smartbomb cycles, the ISK grid.' },
      { kind: 'competition', label: 'COMPETITION', accent: false, caption: 'A frigate runner carries the lightning: the Smartbombs module becomes Lightning rod.' },
      { kind: 'pvp', label: 'PVP · NEW IN 1.8.1', accent: true, caption: "Your own fight from your own log: capacitor, the target's weak resist, hit quality and the EWAR on you." },
    ],
  },
  telemetry: {
    label: '01 · TELEMETRY',
    title: 'From log lines to a number you trust',
    body: "Every hit in the combat log becomes clean data: each pilot's DPS, each smartbomb's cycle, the damage you take. One look tells you how well your Smartbomb pack or Thunder pack is working.",
    linkLabel: 'How it works →',
    linkUrl: '/guide#log',
  },
  modes: {
    label: '02 · MODES',
    title: 'One app for the way you fly',
    body: 'Havens are run by different packs. Standard reads a smartbombing anchor with its gunboats. Competition reads a fast frigate runner that carries the lightning, and turns the Smartbombs module into Lightning rod. PvP turns the hull into a compact HUD for your own fight.',
    linkLabel: 'Settings → Modes →',
    linkUrl: '/guide#modes',
    standardTitle: 'STANDARD',
    standardModule: 'SMARTBOMBS · CYCLE',
    competitionTitle: 'COMPETITION',
    competitionModule: 'LIGHTNING ROD · RUNNER',
    pvpTitle: 'PVP · NEW IN 1.8.1',
    pvpText: "One EVE window, one log: yours. Paste your fit and the HUD shows your capacitor against the enemy's neuts, the target's weakest resist, how well each weapon applies, the drones, and the disruptors, scramblers and neuts on you. When the fight ends, a recap card tells you what happened, and a calendar opens the recap of any past fight from your logs.",
    pvpLimits: "Not in the game log, so not on the HUD: webs, ECM, dampeners, tracking disruptors, target painters, and the damage you take. No data from other pilots' clients.",
    pvpModule: 'FIGHT RECAP · AFTER THE FIGHT',
    pvpLinkLabel: 'PvP in the guide →',
    pvpLinkUrl: '/guide#pvp',
    plusTitle: 'In this module',
    plus: ['Standard mode', 'Smartbombs module', 'Competition mode', 'Lightning rod ECG', 'PvP HUD', 'EWAR pods', 'Fight recap', 'Past fights', 'Log in with EVE'],
  },
  statistics: {
    label: '03 · STATISTICS',
    title: 'Every site counted. Every ISK kept.',
    titleAccent: 'Anomalies, clear times and bounties add up on their own, and every session stays on your PC.',
    steps: [
      { title: 'Warp in', text: "The timer starts at the fleet's warp. Bounties begin to fill this site's ISK." },
      { title: 'Clear', text: "Every client's bounties light the ISK grid; a faction spawn adds ★." },
      { title: 'Warp out', text: '+1 anomaly, its clear time and its ISK go into the session. A warp with no damage is not counted.' },
    ],
    plusTitle: 'In this module',
    plus: ['Anomaly timer', 'Re-warp detection', 'ISK grid', 'Session statistics', 'Calendar', 'Read logs'],
  },
  alarms: {
    label: '04 · ALARMS',
    title: 'Save the fleet. Take the loot.',
    titleAccent: 'The hull itself tells you what just landed on grid, within seconds of the first shot.',
    cards: [
      { title: 'Titan on grid', text: 'The whole hull heats red. Time to align out and save the ships.' },
      { title: 'Pirate dreadnought', text: 'The hull heats yellow. You decide: fight or leave.' },
      { title: 'Faction commander', text: "A ★ in the counter, so the battleship's loot is not left behind." },
    ],
  },
  passive: {
    label: '05 · PASSIVE BY DESIGN',
    title: 'It only reads.',
    titleAccent: 'The Norns reads the text logs EVE already writes on your PC. Nothing else.',
    cards: [
      { title: 'Reads local logs only', text: 'The combat and game logs in your Documents folder. Read-only.' },
      { title: 'Sends no input', text: 'No keystrokes, no clicks, nothing goes into the game client.' },
      { title: 'No injection, no memory reading', text: "No DLL injection, no memory scraping. Nothing about you goes to us. The optional EVE login in PvP mode reads only your skills, implants and killmails, from EVE's own servers." },
    ],
  },
  more: {
    label: '06 · MORE',
    title: 'Made to sit next to the game.',
    titleAccent: 'Small, quiet, and yours to adjust.',
    tabs: [
      { name: 'Tuning', label: 'SINCE 1.7.0', accent: true, text: 'The numbers behind the logic, open to you. One page per module, every value with a slider, its limits, its default and a reset key. Changed values are lit and the band says TUNED.' },
      { name: 'Power display', label: 'FOUR ANIMATIONS', accent: false, text: "Warp, Cube wave, ノルン and Working on the small display. Warp runs in step with the fleet's warp, read from the combat log." },
      { name: 'Carousel', label: 'OFF BY DEFAULT', accent: false, text: "A square per client beside the hull, the active one lit. Pick one and that client comes to the front; its pilot's name shows on the display." },
      { name: 'Compact & Potato', label: 'FOR BIG FLEETS', accent: false, text: 'Compact keeps the key numbers on a short hull. Potato mode drops frames, glow and animation: about 3.5 % CPU with 10+ clients.' },
    ],
    plusTitle: 'Also in the app',
    plus: ['Tray icon with DPS and ISK', 'One-click update, SHA-256 checked', 'Eye comfort and hull colours', 'Alert sounds, one volume', 'No-client alarm', 'UI scale 100 / 125 / 150 %', '7 languages', 'Potato mode: ~3.5 % CPU'],
  },
  changelog: {
    title: 'Changelog',
    linkLabel: 'All releases →',
    linkUrl: '/releases',
    items: [
      { title: '1.8.1 · PvP mode', text: 'A compact PvP HUD from your own log, a fight recap for this fight and past ones, and your real skills and kills with Log in with EVE.', date: '29.11.2026' },
      { title: '1.7.0 · Tuning and Warp', text: "The logic's numbers open to the player; the power display warps with the fleet.", date: '24.11.2026' },
      { title: "1.6.1 · What's new scrolls", text: 'A scroll bar in About; the installer text fits larger Windows text.', date: '12.11.2026' },
      { title: '1.6.0 · Eye comfort, carousel focus', text: "Hull tone and Eye comfort; the pilot's name when you switch clients; alert sounds.", date: '12.11.2026' },
    ],
  },
  faq: {
    label: 'FAQ',
    title: 'Questions, answered.',
    intro: 'Still missing something?',
    linkLabel: 'Ask or suggest a feature →',
    linkUrl: '/roadmap#suggest',
  },
  cta: {
    title: 'Your next site, read at a glance.',
    primaryLabel: 'Download {version}',
    secondaryLabel: 'Portable .zip',
    meta: 'Windows 10 / 11 · free · MIT · SHA-256 in the release notes',
  },
}

export const ROADMAP_PAGE = {
  seo: {
    title: 'The Norns · Roadmap',
    description: 'What is released, what is planned and what was cancelled in The Norns. Suggest the next feature.',
  },
  label: 'ROADMAP',
  title: "What's shipped. What's next.",
  lead: 'Every feature of The Norns in one list. Ideas for the next ones are welcome, see the form below.',
  suggestLabel: 'SUGGEST A FEATURE',
  suggestTitle: 'Missing something in your fleet?',
  suggestText: 'Tell us what The Norns should show or count next. Every message is read; good ideas go onto this roadmap.',
  email: 'thenorns.support@proton.me',
}

export const SOURCE_EXTRA = {
  seo: {
    title: 'The Norns · Source & Build',
    description: 'What The Norns does and does not do, its C# source, how to build it yourself and check a download, and its MIT License.',
  },
  requirements: ['Windows 10 or 11', '.NET Framework 4.8', 'Visual Studio Build Tools (Roslyn csc.exe)', 'PowerShell 5.1 or later', 'No Node.js, Python or package manager'],
  checkTitle: 'CHECK A DOWNLOAD',
  checkComment: '# Compare the hash with the SHA-256 in the release notes',
  checkCommand: 'Get-FileHash .\\TheNorns-Setup-{version}.exe -Algorithm SHA256',
}

export const HEADER = {
  brandName: 'THE NORNS',
  brandKatakana: 'ノルン',
  logoUrl: '/assets/logo-64.webp',
  links: [
    { label: 'Telemetry', url: '/#telemetry', newTab: false },
    { label: 'Modes', url: '/#modes', newTab: false },
    { label: 'Statistics', url: '/#statistics', newTab: false },
    { label: 'Alarms', url: '/#alarms', newTab: false },
    { label: 'FAQ', url: '/#faq', newTab: false },
    { label: 'Guide', url: '/guide', newTab: false },
    { label: 'Roadmap', url: '/roadmap', newTab: false },
    { label: 'Source', url: '/source', newTab: false },
  ],
  githubLabel: 'GitHub',
  githubUrl: 'https://github.com/MadisonCatfish/the-norns',
  showCta: true,
  ctaLabel: 'Download {version}',
}

export const FOOTER = {
  tagline: 'Dedicated telemetry companion for EVE Online EDENCOM & Smartbomb ratting fleets. Passive, read-only, zero injection.',
  columns: [
    { title: 'PRODUCT', links: [{ label: 'Telemetry', url: '/#telemetry', newTab: false }, { label: 'Modes', url: '/#modes', newTab: false }, { label: 'Statistics', url: '/#statistics', newTab: false }, { label: 'Alarms', url: '/#alarms', newTab: false }, { label: 'FAQ', url: '/#faq', newTab: false }, { label: 'Guide', url: '/guide', newTab: false }] },
    { title: 'ENGINEERING', links: [{ label: 'Source & Build', url: '/source', newTab: false }, { label: 'Roadmap', url: '/roadmap', newTab: false }, { label: 'Releases', url: '/releases', newTab: false }] },
    { title: 'DISTRIBUTION', links: [{ label: 'Installer (.exe)', url: '{installer}', newTab: false }, { label: 'Portable (.zip)', url: '{portable}', newTab: false }, { label: 'GitHub', url: 'https://github.com/MadisonCatfish/the-norns', newTab: false }] },
    { title: 'LEGAL', links: [{ label: 'EULA', url: '/eula.txt', newTab: false }, { label: 'MIT License', url: '/source#license', newTab: false }] },
  ],
  copyrightNotice: '© 2026 The Norns (ノルン). Independent open-source companion under the MIT License.',
  ccpDisclaimer: 'The Norns is an independent fan-made tool, not affiliated with or endorsed by CCP hf. EVE, EVE Online and CCP are trademarks or registered trademarks of CCP hf.',
}
