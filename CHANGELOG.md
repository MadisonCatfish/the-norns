# Changelog

## 1.8.4 — 2026-12-01

PvP mode: enemy drones and fighters on you get pods.

- Drone pods: the enemy drones and fighters that hit your ship, one pod per size and damage type. The pod shows the drone's size (LIGHT, MEDIUM, HEAVY, SENTRY, FIGHTER) with our own drone icon of that size, in the colour of its damage type (EM, thermal, kinetic, explosive).
- Mutated drones (Light, Medium, Heavy, Sentry Mutated Drone): their damage type is not known, so they get their own cracked icon in a red-black lava that flows (still when Windows "Show animations" is off, and in Potato mode).
- Mini pods: every pod now has a mini pod beside it with the count: the EWAR modules of that kind on you (scram, point, neut, nos), or the drones of that size. The pod itself shows only the icon and the name. The number of pilots is no longer shown.
- With Carousel on, its client squares are always the first row by the hull and the pods the next one, on the same side; the pods no longer move when the squares come or go.
- Light fighters (Equite, Locust, Satyr, Gram) get their damage type from their missile ability.

## 1.8.3 — 2026-11-30

A new look for Compact mode, and an animated switch between Full and Compact.

- Compact mode (and PvP mode, which uses the compact body): a lower title band, so the body is shorter. The three keys are square. The logo is the text THE NORNS, with the LOG lamp beside it. The NPC damage display is wider and shows only the NPC damage types and their share (NO NPC when no NPC is on grid). Logo, lamp, damage display and keys are on one line.
- Full ↔ Compact is animated (about a quarter of a second): the body grows or shrinks from its top edge, the keys change shape, the logo changes between the Japanese name and THE NORNS, and the power display and the bottom band fade.
- The keys (minimize, mode, close) light up and press with a short animation.
- No animation when Windows "Show animations" is off, and in Potato mode.

## 1.8.2 — 2026-11-29

A hotfix after an external code review of 1.8.1.

- Combat log: when a character relogs or the client restarts, EVE starts a new log file; The Norns now follows the new file (before, that pilot stayed at 0 DPS and its bounties were lost). A log file deleted while the app runs is let go and found again.
- EVE login: the login's local callback listens on this PC only (127.0.0.1 and ::1), not on the network. A wrong or stray request no longer ends the login. One token refresh at a time per character, so the skills read and the killmails read cannot spend the same token.
- Update: the one-click update runs the installer only when its SHA-256 from the release notes matches; with no hash it opens the release page.
- Settings, statistics and tuning files are written whole (a temp file, then one replace): a crash or a power loss can no longer leave half a file. A broken config.json is read from its last good copy (config.json.bak).
- Statistics: sessions are always saved. A session saved while Tuning values were changed shows TUNED; its tooltip lists the changed values. Before, no session was saved while any value was tuned.
- PvP past fights: smartbomb and Vorton fights are kept when the pilot you hit also hits you, or a pilot tackles, neuts or nos you (before, every outgoing area hit was dropped). Neut, nos and tackle lines that name only a ship ("Gnosis [TICK]") keep a fight going.
- PvP recap: the card shows when the fight is over, not before (max of "Recap after" and the fight's own end), so a reload pause no longer shows a card that the next volley takes away.
- Names written by the client as `Pilot &lt;TICK&gt;` are read as `Pilot <TICK>` on damage lines too; numbers with thousands separators ("5,700,000") are read right.
- Carousel, "Minimize the previous client": the EVE clients get their window animations back also when the app exits by a crash or a Windows sign-out.
- Settings: a scrolled page no longer draws the fit hint and the animation tiles over the hull.
- Translations: "NO NPC", "VARIES" and the "Power display" header in all languages.
- Thread safety in the PvP weapon groups and drone cycles.

## 1.8.1 — 2026-11-29

PvP mode, the final release: everything in 1.8.0-beta below, and:

- Past fights from your EVE logs (local logs only, nothing is sent): Settings → Modes → PvP has a "Show last fight recap" key and a calendar. Days with fights have a dot; a click shows that day's last fight. The bottom row shows the recap of the last 1.5 h, 1 h or 30 min, or Today; From / To fields (hh:mm, EVE time) show the recap of any time up to 6 h.
- Fight recap: the timeline scrolls with the mouse wheel and the saved picture holds all of it; keys go to the fight before or after and to the calendar. New timeline rows: fleet warp (with the pilot you followed), gate jump (from → to) and the first hit on the next grid.
- MY SHIP says "Not this fit" when the fit pasted in Settings is not the ship in the log.
- Fight boundaries, the same live and in past fights: a gate jump or a fleet warp ends a fight at once; else a fight ends after max(30 s, 3 × the slowest weapon cycle) with no line. Grid tackle keeps a fight going; remote reps do not start or keep one. Hits on structures and deployables, and smartbomb or Vorton hits on fleet mates, make no fight. Tuning: "New fight after" (30 s, was 60 s) and the new "Or weapon cycles" (3).
- Battles: fights joined by fleet warps within 300 s (Tuning "Battle joins grids within") make one battle with one recap ("· 2 grids"); a gate jump ends it. The live HUD still shows one recap per grid.
- The Compact / Full key is dark and does nothing (tooltip "No compact view on this screen", the tray item greyed) where Compact changes nothing: over Settings, the PvP log pick, a past fight's recap and while the ship database loads.

## 1.8.0-beta — 2026-11-29 (testing; the final release will be 1.8.1)

- PvP mode: the third mode in Settings → Modes, beside Standard and Competition. The body becomes a compact PvP HUD built from your own combat log: one EVE window, one log, the character picked when the mode starts. It reads the log only and sends nothing into the game.
- Your ship from a pasted fit (EFT text, any client language): resists, HP, EHP (also with the Assault Damage Control on) and capacitor as the Fitting window shows them. One database from CCP's static data covers every ship, weapon, charge, drone and module, Fractured Skies included.
- The HUD: CAP (the enemy neut pressure against your peak recharge, and a clear "capacitor empty"), DPS by each weapon's own cycle, reps and spool-up; TARGET with its weak damage type and SHOOT; APPLICATION, the hit quality of each weapon over the last 20 s; an optional drones bar for your drones and the enemy's; EWAR pods beside the body for disruptors, scramblers, neuts and nosferatu on you, with the pilots. MY SHIP, the fight lines and the drones bar can be turned off. After 30 s with no combat line the modules go back to their placeholders.
- Fight recap after a fight: the outcome (from EVE killmails only), damage dealt, peak DPS, hit quality for weapons and drones apart, a timeline from the enemy's landing, a table per weapon and the neuts on you. Copy it as text or save a picture to Pictures\The Norns. Every value has a tooltip.
- Applied % and the target's resists: with a fit, the app works out each weapon's full damage (ship bonuses, damage modules, skills, implants) and compares it with your log. The recap shows how much of it reached the target, and TARGET shows the resists your hits point to (≈).
- Log in with EVE (Modes → PvP → Skills) to use your real skills and implants, and to see your kills in the recap from your killmails (the game log has no kill line, so without a login the kill is unknown): read only, the token stays on your PC, encrypted for your Windows user. Without a login: all skills at V, no implants.
- The recap also shows your own ship destroyed, from your own killmail (red, with its time in the timeline).
- Tuning has three new pages for PvP mode: PvP HUD, PvP damage and EVE login. The Inspector shows the PvP fight and each EVE character.
- A running EVE client's log can be picked even after more than 30 minutes without a line.

## 1.7.0 — 2026-11-24

- Tuning: the numbers behind the logic, open to the player. The key with the flask in the Settings header opens it, after a warning; Open Tuning keeps tuning on after a restart. One page per module (Log, Vorton projector, Smartbombs, Anomaly timer, ISK grid, Alerts, Lightning rod): every value with a slider, Ctrl + wheel or a typed number, its limits, its default, a reset key and a line on what it does. Delete custom tuning puts every value back and turns tuning off. The Inspector shows the log lines as The Norns reads them.
- While a value differs from its default: the value and its page are lit, the band says TUNED, and the flask on the Settings key breathes grey and yellow (the key itself stays as it is).
- The Tuning window is built as the body: the same hull, glass, keys and mouse, and it follows the app's language, Potato mode, Eye comfort, hull colours, accent, window size and Remember window position at once.
- Power display: Warp, in place of Flow field. Stars fly at you; when the fleet warps, they stretch into streaks and the view rolls, until the first shot on the next site (or after the Tuning value "Warp effect lasts", 20 s). A saved Flow field choice opens as Warp.
- Fix: a double click on the hull maximized the window; it now does nothing.
- Fix: a sound key sometimes had to be pressed twice; it now cuts the sound that plays and starts its own at once.

## 1.6.1 — 2026-11-12

- Fix: About → What's new had no scroll bar, so the longer notes ran past the box with nothing telling that they scroll. It now has one, which the mouse can pull too.
- Fix: in the installer, the privacy text on the folder page was cut off under the "Check for updates at start" switch when Windows shows text larger; the switch now goes below the whole text.

## 1.6.0 — 2026-11-12

- Settings → Display → Colours: Eye comfort, a muted scheme for long sessions. The body's accent and lamps go softer, the glow goes and the white text dims a little, so the game stays in front and the numbers still read. Carousel's squares beside the body keep their colours.
- Hull saturation and Hull brightness: two sliders from −50 to +50 with 0 in the middle, the steel hull of 1.5.3. Brightness goes down to near-black graphite and up to light steel, the texture always visible. A double click puts a slider back to 0.
- The settings pages scroll with the wheel instead of squeezing their rows.
- Settings → General → Alerts: two optional sounds, both off by default, each with a play key — "Sound on a faction spawn" (a toggle switch snapping over, then a short digital rise) for a faction NPC or commander, and "Sound on a re-warp with no damage" (a breaker thrown) when the red count-down comes up.
- The titan and pirate dreadnought alert starts with the thud of a lever, and all three sounds are at one loudness (the alert was much louder than the rest).
- Volume: one slider in the Alerts row sets the loudness of every sound of the app.
- Carousel without the live picture: a switch to another client blurs the power display's animation and shows that character's name for 5 s, in the same size and place as over the live picture; then the animation is sharp again. Switching several times in a row keeps the blur and changes only the name.

## 1.5.3 — 2026-11-06

- Fix: Settings → Display froze for about half a second the first time it opened (the ノルン animation worked out its dots the slow way); it now opens at once.
- Lighter on the CPU: the glass light is not worked out again while the mouse rests on it, and the window reuses one frame buffer instead of a new one 25 times a second.
- Statistics → Read logs reads the combat logs faster.
- Leaner code: the 1.0 look's unused parts removed (about 1 300 lines). Nothing changes on screen.

## 1.5.2 — 2026-11-06

- Statistics: columns with headings — Session, Length (the session's length), Per site (the mean clear time of its sites), Anom, the rare spawns and ISK. A zero count stays blank in the rows; the totals keep all three.
- With no EVE client the empty Vorton graph says so ("No EVE client running"). After 5 s without a client the anomaly timer fades out and the lines sink; the site it belonged to is not shown again when a client comes back.
- The body's three keys carry a mark each (remove, unfold, close); the minimize key's tip says Hide. The bottom band lost the warning triangle and "MOD 1.0".
- The session ISK badge is outlined like the two next to it.
- One red (the Lightning rod's) and one dread tone for the hull's heat, the grid dot, the tray and the minimize key; every colour is a token.
- Settings: the off lamps have a rim; one row step for lamps and choices; the Carousel bar sits 8 px off the fields; the hotkey field's "none" is in the keys' font.
- Settings → Data: a warning triangle when no combat logs are found; the reset key says what it clears ("Reset anomalies, ISK and grid") and shows a check once done.
- What's new scrolls by whole points, with no line cut at the bottom.

## 1.5.1 — 2026-11-05

- Tray: The Norns lives in the notification area instead of the taskbar. A click on the icon hides or shows the body; its menu has Show / Hide, Settings, Statistics, Compact and Potato mode, Check for updates and Exit. A dot on the icon tells the state (a log followed, no EVE client, a newer version), and a titan or a pirate dreadnought on grid makes the icon flash red or yellow. The tip shows the fleet's DPS and the anomaly's ISK. Settings → General → Tray: "Close to tray" and "Start in the tray" (both off by default). While hidden the body keeps reading the logs and is not drawn.
- Two keys left of Close, as large: minimize (yellow under the mouse) hides the body to the tray; the mode key (green) switches compact and full mode.
- Update in one click: when a newer release is out, About shows "Update to <version>". Pressed, the app downloads that release's installer from GitHub, checks its SHA-256 against the release notes, starts it and closes itself; if the download fails, the key opens the release page.
- The update check no longer fails behind a busy address: it reads the latest release page instead of the GitHub API, which allows 60 requests an hour per IP and then refuses.
- Statistics → Read logs: reads the game's combat logs (read-only) for faction NPCs and commanders, titans and pirate dreadnoughts and adds them to the saved sessions they fall in. No session is created, a spawn seen by several clients counts once, and counts only go up.
- Power display animation, chosen in Settings → Display with live previews: Working (the sphere, default), Cube wave, ノルン (the dots form the name, burst and gather again) and Flow field.
- Anomaly timer: a false re-warp (no hit between two warps) shows in red a random time under a minute and rushes it down to 00:00; with no hit for more than 2 minutes between the warps the pack was idle and nothing is shown. Two re-warps in a row each count again.

## 1.5.0 — 2026-11-02

- Carousel (Settings → Carousel, off by default): the active EVE window's live picture on the power display with its character's name, next / previous hotkeys (set by pressing them; a key the EVE client already uses gets a warning with its action), the wheel over the power display, and client squares beside the body (left, top or right) to click. The clients' order is set by dragging rows in a table; the window left behind can be minimized, and a pin keeps one open. It brings windows to the front as Windows itself does and sends nothing into the game.
- Settings in five tabs (General, Display, Modes, Carousel, Data); Statistics and About are keys in the header, with tips. The version is no longer printed in the settings — it is on the plate on the body, now in the accent colour, glowing in it when a newer version is out.
- Statistics: the list scrolls and keeps every session; a calendar card marks the days with a session and picks one day or a period, or in one click today, the quarter or the year (All sessions brings back the whole list). Titans (a skull) and pirate dreadnoughts (swords) are counted per session in red, each icon with its name as a tip, the totals at the bottom. Every scroll bar can be pulled with the mouse.
- Typography: Noto Sans for the text in every language (Noto Sans SC for Chinese), the settings' sizes on one type scale, larger captions and card text.
- The cursor lights the scratches and the streaks of a badly washed cloth on the display glass, and on the formula cards' glass, instead of a plain glow.
- Rare spawns on the ISK grid at once: a faction NPC or commander (Shadow Serpentis Rear Admiral and the like), a titan or a pirate dreadnought shows on the grid as soon as it is first hit, before its bounty, drawn over the grid in its colour (faction blue, titan red, dreadnought orange); its bounty tick then takes its place, also without fading in.
- Chinese (Simplified): the seventh language, drawn in the embedded Noto Sans SC. Settings → General shows the languages in four columns.
- Formula cards slide in smoothly: a frame of the tilted card now takes about 4 ms instead of 32 ms (the perspective is copied pixel by pixel, the shadow drawn once).

## 1.4.0 — 2026-10-30

- Competition mode (Settings → Modes): for several fleet packs in one system. The anchor is a frigate runner that the Thunderchilds' Vorton projectors hit, and the lightning arcs on to the NPCs. The runner's resists, repair and one Vorton shot's damage (EM and Kinetic, per ship on average) are entered in a small window; a "?" card explains the formula and every field.
- Lightning rod module in place of Smartbombs in Competition mode: the damage the group puts through the runner per second (its Vorton hits in 10 s × one shot), what the runner takes against its repair, and an ECG of the runner — a bright blood-red line kicked by every hit on a damped spring, the NPCs' hits as a thin white line.
- Formula cards can scroll with the mouse wheel.
- ★ spawns count only commanders and faction NPCs: titans and dreadnoughts are no longer in the count (they still sound the alert and heat the hull).
- Installer: a Privacy section on the folder page (no account, no telemetry; the update check is the only network request) with the switch for the update check at start, the same as in Settings → General.

## 1.3.0 — 2026-10-28

- Update check at start: on by default, can be turned off in Settings → General (the only network request; it still runs when you press it in About). A newer release makes the version plate on the bottom band blink in the accent; a click opens About → Download.
- No client found: the small power display flickers red like a short circuit, with a vertical line of broken pixels.
- Dreadnoughts: a pirate faction dreadnought on grid (Angel / Domination, Blood / Dark Blood, Guristas / Dread Guristas, Sansha's / True Sansha's, Serpentis / Shadow Serpentis Dreadnought) heats the hull like a titan, in a rich yellow; a titan's red goes over it. Dreadnoughts count as ★ spawns.
- Alert sound: three short pulses when a titan or a dreadnought spawns (once per spawn). Off by default; Settings → General, with a ▶ key to hear it.
- Re-warp: when the fleet warps out of a site without hitting an NPC, the anomaly timer shows in red the time since the warp before and counts down to 00:00.
- Compact mode (Settings → General): no power display or printed band, a narrower damage display, and the ISK grid folded into one row of column averages; a commander's or titan's column is drawn over its neighbours in its own colour.
- Potato mode (Settings → General): for rigs with many clients — 5 fps, no glow, halo, glass light or shimmer, a plain hull, the formula window without animation.
- Settings: the tabs scroll (◀ ▶ on the left, four shown, the open one in the accent), the languages in three columns, the switch rows a little tighter.

## 1.2.0 — 2026-10-27

- Anomaly clear time: after the fleet warp the Vorton lines sink and the time of the site just left (warp to warp) counts up from 00:00 in the middle of the graph; the first hit on an NPC fades it out and the lines come back.
- Faction spawns: a ★ count of this session's rare spawns (commanders, faction NPCs, titans) next to the anomaly counter; a click opens Statistics, where every session shows its ★ count and the total. One spawn per NPC name; the same name after 10 minutes is a new spawn.
- The anchor's smartbombs as a dotted line in the Vorton graph.
- Smartbomb columns clear at the fleet warp instead of showing the last cycle of the site just left.
- Over keys the pointer shows a pulsing ring; the app's own pointer now shows over the whole body, the screen too, and the screen drags the window like the hull.
- Tooltips appear after a short rest on a key.
- The ノルン name turns accent under the mouse (no bar under it); the NPC faction on the small display is 1 px larger and 2 px lower.

## 1.1.0 — 2026-10-27

First public release of The Norns.
- A passive DPS meter for EVE Online, built from the game's own combat logs (`Documents\EVE\logs\Gamelogs`).
- Hardware body design in Mordu's Legion steel-blue with recessed OLED screen.
- Eff. DPS for Vorton Projector fleets and per-module Smartbomb damage tracking.
- ISK bounty heat grid with anomaly counter, session totals, and rare spawn detection (commanders and titans).
- NPC faction detection with incoming damage profile breakdown.
- Multi-client automatic pilot discovery from open EVE windows (Pilot-1...8).
- Full offline operation: no accounts, no telemetry, no game memory reading, no input injection.
- Six languages: English, Ukrainian, Spanish, German, Italian, French.
- Setup installer and standalone portable zip.

## 1.1.0-beta.14 — 2026-10-27

- Rare spawns on the ISK grid: the bounty tick of a commander or a faction spawn (Commander in the name, or Shadow Serpentis, Dread Guristas, Dark Blood, True Sansha, Domination) is drawn in our blue, a titan's in alarm red. Only the spawn's own tick counts: at least 4x the site's median tick, within 4 s of a hit on it.
- A titan on grid (a hit to or from it in the last 20 s): the hull heats up to bright red in about a second and cools down in about 10 s once it is gone.

## 1.1.0-beta.13 — 2026-10-27

- The settings have tabs: General, Game logs, Storage, Statistics, About.
- General: language; window size 100 / 125 / 150 % (applied at once); remember the window position (on by default).
- Game logs: the combat log folder with a found / not found mark, Select (pick a folder) and Detect (Documents\EVE\logs\Gamelogs, also in OneDrive); kept in `config.json`. The open-folder and reset keys moved here.
- Storage: the app's data folder, its size per kind, and a key that opens it.
- Statistics: every session is kept on this PC (`%LOCALAPPDATA%\The Norns\sessions`): sites done, their time and ISK. The tab shows the totals, this session and the earlier ones.
- About: version, What's new (this changelog, scrolled with the wheel), Credits, Legal & info, and Check for updates, which goes to the network only when pressed (it says "No release page yet" until the project is published).
- Installer: the progress page is the bar alone, and the bar takes at least 1.3 s to fill, so a fast install no longer looks like a glitch.

## 1.1.0-beta.12 — 2026-10-27

- Settings on the body's screen: a click on ノルン opens them in place of the meter, another click (or their Close key) closes them. Language (the six, applied at once and kept in `config.json`), Game logs (open the combat log folder, reset the anomaly counter) and a Statistics section that comes later.
- The LOG / RST keys are gone from the strip; their actions are in the settings.
- A damage display on the strip, level with the power display and right-aligned to the dot: the detected NPC faction and the damage types it deals with their share (EVE University wiki), Material icons for EM, Thermal, Kinetic and Explosive; omni for Sleepers, Drifters and CONCORD. The faction badge left the ISK row.
- The function badge opens a formula window instead of a tooltip: a small OLED display in a rim of the hull slides up with its perspective flattening and floats over the body's bottom right corner; the text says in plain words how the number and the graph are computed (all six languages). Close key or Esc.
- Smartbomb columns glide to each new cycle instead of jumping.
- Close sits in the strip's right corner, as tall as the power display.
- No EVE client found: the lamp flashes red in bursts of six, from very fast to one last slow flash.

## 1.1.0-beta.11 — 2026-10-26

The program is now called **The Norns** everywhere: window, `TheNorns.exe`, `TheNorns-Setup-<version>.exe`, shortcuts, the Apps entry and `%LOCALAPPDATA%\The Norns`.

- The installer replaces an earlier build of the app (its files, shortcuts and Apps entry); the app moves the earlier build's settings over on its first start.
- A new app icon: ノ, the first letter of ノルン, in Zarame Gothic on the steel-blue body with the accent lamp (`tools\make_icon.ps1`).
- The installer is a piece of the body too: steel-blue hull, ノルン and the lamp on the top strip, the pages on the black OLED screen in Orbitron and Space Grotesk, hardware keys with an accent LED, lamp switches, the "working" animation while it installs.
- A legal note in the installer, `README.md` and `LICENSE`: a free, independent fan-made tool, not affiliated with CCP hf.; the trademark line; what the app does not do (no game memory, network traffic or cache files, no changes to the client).
- Fixed: the first font size the body asked for was drawn in Segoe UI instead of Orbitron / Space Grotesk (the LOG / RST markings and the smallest screen labels).
- Clean-up: unused code that held EVE window handles is gone.

## 1.1.0-beta.10 — 2026-10-26

- The body name ノルン in Zarame Gothic by _mokuzai_ (SIL OFL 1.1); only its outlines are embedded, the license is in licenses\.

## 1.1.0-beta.9 — 2026-10-26

- The formula badges are square.

## 1.1.0-beta.8 — 2026-10-26

- Screen titles: EFF. DPS · VORTON PROJECTOR (the graph and the number now count Vorton damage only) and EFF. DPS · SMARTBOMBS.
- A badge with the Material "function" symbol next to each title; hovering it explains how the number is computed (in every UI language).
- The markings on the bottom edge 10 % larger.

## 1.1.0-beta.7 — 2026-10-26

- The NPC faction badge is back, after the session total, in the faction's colour (from their ships and emblems: Guristas yellow, Blood Raiders crimson, Serpentis green, Sleepers cold blue, ...).
- Badges and their text larger (16 px at 150 %); the session total's badge darker.
- ノルン one size larger and bold; the LOG lamp's halo smaller.
- The ISK grid's halos 70 % fainter; the wipe texture on the power display 50 % fainter.

## 1.1.0-beta.6 — 2026-10-26

- The power display's animation slows down smoothly while the fleet warps between sites (a fleet warp, and no damage on NPCs for more than 8 s since it) and picks up again with the first hit in the next site.
- Soft blurred halos around the LOG lamp and the ISK grid's dots.

## 1.1.0-beta.5 — 2026-10-26

- Smartbombs: the number of modules is the first value two complete cycles after the warp agree on; a cycle cut by NPCs dying mid-volley no longer decides it (it showed 3 instead of 7).
- Smartbomb columns: light when a module deals little, deep blue at full damage.

## 1.1.0-beta.4 — 2026-10-26

- The body's name is printed in Japanese, ノルン, in white and 25 % larger; the LOG lamp sits right of it without its caption, more saturated, 5 % larger, with a fainter rim.
- Close is pale grey and turns saturated red under the mouse; it now sits before the LOG / RST keys, and all the keys are aligned to the right.
- The ISK badges use the font of the bottom markings and read clearly.

## 1.1.0-beta.3 — 2026-10-26

- Power display: the animation 40 % larger (cut at the glass edge), colour #E1FF00.
- LOG / RST keys and their plate with smaller corners.
- Screen titles as large as the numbers next to them.
- ISK grid: every dot fades in and out at its own pace and shimmers slightly, so new ticks and a reset show smoothly, not all at once.

## 1.1.0-beta.2 — 2026-10-26

Fixes after the first live run of the Norns body.

- The window is 25 % larger, and the text is drawn without hinting and with more contrast, so it reads as in the sketch.
- Smaller corners everywhere, as in the sketch.
- Smartbombs are counted once per site, from the first complete cycle after the fleet warp; NPCs of the same name no longer double the count (a ship has at most 8 high slots).

## 1.1.0-beta — 2026-10-26

The Norns body, first build.

- A new window: a steel-blue hardware body (Mordu's Legion), dragged by any part of it, with a recessed OLED screen; clicks on the screen still pass through to the game.
- Top strip: LOG lamp (lit while a combat log is read, blinking while waiting), LOG and RST keys, a power display with the "working" animation (indicator only), a blue Close key.
- Screen: DPS OUT · TOTAL (pilot lines white to grey), SMARTBOMBS · DPS (one column per module, found from the log), the ISK heat grid of every bounty tick of every client, the anomaly counter, the session total and the current anomaly's ISK.
- Thundpack filtering is always on; Hits on target, DPS in and the faction badge are gone.
- An electric-blue pointer on the body; the screen glass lights up under the mouse.
- Embedded fonts Orbitron and Space Grotesk (OFL); third-party licenses in `licenses\`.

## 1.0.0 — 2026-10-26

First release.

- DPS window: DPS out per pilot and in total, hits on target, DPS in. Pilots are found from the open EVE windows.
- Thundpack mode for a Thunderchild fleet with a Nestor anchor:
  - friendly fire is left out;
  - Total ISK/per anomaly from the bounties of all your clients, with the number of sites done and a matrix of bounty ticks;
  - a new site starts on every fleet warp.
- NPC faction badge.
- Bounties and warps from before the start are not counted; warps from every client; decimal bounty amounts; Cyrillic names; NPCs with brackets in the name.
- Its own installer and portable zip.
- Six languages: English, Ukrainian, Spanish, German, Italian, French.
