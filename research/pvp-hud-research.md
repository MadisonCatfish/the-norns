# PvP overlay / HUD для The Norns: исследование (small gang и solo PvP)

Дата: 27.11.2026. Статус: исследование, не план релиза. Код не изменён.

Язык: prose на русском, все термины EVE и технические термины на английском. UI будущих функций: только English.

---

## 0. Источники и ограничения

**Что сделано.**

1. Skill `last30days` (v4.8.0, engine на Python 3.13 через uv), 2 прогона, окно 28.10.2026 – 27.11.2026:
   - "EVE Online small gang and solo PvP" (subqueries: small gang, solo, meta, tools);
   - "EVE Online new HUD and PvP tools" (subqueries: HUD, intel tools, FW, balance).
   - Raw-файлы: `C:\Users\nzxt\Documents\Last30Days\eve-online-small-gang-and-solo-pvp-raw-v3.md`, `...\eve-online-new-hud-and-pvp-tools-raw-v3.md`.
2. Web research: EVE University wiki, CCP dev blogs и expansion notes (eveonline.com), форум CCP, MassivelyOP, Shacknews.
3. Локальный Pyfa (`pyfa_src/`, v2.69.3, только чтение): формулы и static data.
4. Код The Norns (`native/`) и реальные combat logs владельца (`Documents\EVE\logs\Gamelogs`, 444 файла, только чтение, grep).

**Ограничения (важно).**

- Reddit site search вернул HTTP 403 для этой сети. В engine работал только lane arctic-shift (~20 threads).
  - **Доработка (27.11.2026):** отдельный keyless harvest через Arctic Shift search API (`/api/posts/search`, `/api/comments/search`). Параметры: r/Eve, r/eveonline, r/evenewbies; 18 terms (small gang, solo, roam, doctrine, HUD, overview, tackle, kite, brawl, dscan, pyfa, zkill, fractured skies, overlay, tool, killmail, fleet, faction warfare); окно с 28.10.2026.
  - Результат: **226 posts и 1293 comments** (210 posts / 1276 comments из r/Eve). Из 108 запросов 15 не удались даже после retry (rate limit). r/eveonline и r/evenewbies почти пустые в этом окне.
  - Ограничения: score в Arctic Shift — снимок на момент индексации, не live. Login и cookies не использовались.
- YouTube не работал: нет `yt-dlp`. X, TikTok, Instagram не работали: нужны ключи или cookies. По задаче ключи не добавлены, cookies не читались.
- Polymarket: 0 результатов. HN и GitHub: шум, полезного нет.
- Вывод: раздел "что хотят игроки" — это **сигналы**, не консенсус. Общие знания о small gang (роли, размеры) взяты из EVE University wiki и опыта сообщества, не из 30-дневной выборки.
- Ship data из Pyfa **старше** Fractured Skies (10.11.2026). Доказательство: Vengeance в Pyfa имеет shield 664 / armor 816, а expansion notes меняют это на 464 / 1016. Новых Navy Issue battlecruisers (например, "Oracle Navy Issue") в данных Pyfa нет (grep по types.*.json).

---

## 1. Small-scale / small gang / solo PvP

### 1.1 Размеры и форматы

| Формат | Пилотов | Где | Типичные корабли |
|---|---|---|---|
| Solo | 1 | lowsec FW plexes, nullsec roams, abyssal Proving Grounds | T1/faction frigates (Comet, Daredevil, Garmur, Cruor, Dramiel), Assault Frigates, T1/Navy cruisers, T3D (Svipul, Jackdaw, Hecate, Confessor) |
| Micro gang | 2–5 | lowsec, wormholes, nullsec | frigate + dictor/inty, kiting cruisers, T3D |
| Small gang | 5–15 | FW, NPC null, wormholes | HAC (Vagabond, Cerberus, Deimos, Zealot), T3C (Loki, Legion), Navy cruisers + logi (Scimitar, Guardian, Basilisk, Oneiros) |
| Medium gang | 15–40 | FW warzone, null roams | BC/HAC doctrines + logi wing + EWAR |
| Blob / fleet | 40+ | sov null | doctrine battleships, capitals; вне фокуса этого отчёта |

Пример небольшого состава с форума CCP: 1 cloaky heavy tackle + 2 DPS + 2 по выбору (DPS, EWAR или logi) ([forum archive](https://forums-archive.eveonline.com/topic/446677); пост старый, принцип живой). Wiki о типах gang: [Fleet and Gang Types](https://wiki.eveuniversity.org/Fleet_and_Gang_Types), [Solo PvP](https://wiki.eveuniversity.org/Solo_PvP).

### 1.2 Роли

- **Scout** — идёт впереди, читает D-scan и local, даёт intel. Часто covert ops или inty.
- **Tackle.** First tackle (warp disruptor 20–24 km, быстрый inty/frig) держит цель. Second / heavy tackle (warp scrambler + stasis webifier, ≤ 10 km) держит и замедляет. Scrambler выключает MWD и MJD. Hictor/dictor ставят bubble ([The way of the tackler](https://wiki.eveuniversity.org/The_way_of_the_tackler)).
- **DPS** — основной урон. Brawl (short range, blasters, autocannons, pulse) или kiting (long range, falloff, missiles).
- **Logi** — remote repairs (armor или shield). В small gang 1–3 logi часто решают бой.
- **EWAR** — ECM (Caldari), sensor damps (Gallente), tracking/guidance disruptors (Amarr), target painters и webs (Minmatar), energy neutralizers (Amarr, Blood, Triglavian).
- **FC** — один пилот выбирает primary, broadcasts, решает engage / disengage.

### 1.3 Сигналы последних 30 дней (Reddit, arctic-shift lane)

- **Новый HUD (opt-in Feature Preview) — главная тема UI.** Thread [UX problems with the new HUD](https://www.reddit.com/r/Eve/comments/1y17g0p/ux_problems_with_the_new_hud/) (129 pts): speed readout вынесен из колеса, потерял тёмный фон, плохо читается; просьба о high-contrast mode. Цитата: "should really consider contrast and readability alongside functionality" (u/Cthulhu__).
- **Минимализм и кастомизация.** Thread [What could go wrong if CCP Fenris allows players to design their own UI HUD with LUA?](https://www.reddit.com/r/Eve/comments/1y57wfc/what_could_go_wrong_if_ccp_fenris_allows_players/) (212 pts). Top comment: "i don't think people realize how minimalist most eve players want their game to be" (u/Concentrati0n, 126 upvotes). Для нас: overlay должен быть **маленьким и тихим**, а не ещё одной панелью.
- **Fair fights и blob.** Thread [The community makes this the least accessible game](https://www.reddit.com/r/Eve/comments/1y43ecd/the_community_makes_this_the_least_accessible/) (298 comments): игроки говорят о blobbing, ganking и неприязни к Proving Grounds. Small gang и solo пилотам нужно быстро решать "брать бой или нет".
- **Neutral reps в FW.** Thread [Devs, GMs - Why don't you care about the health of your game? (PLA rant)](https://www.reddit.com/r/Eve/comments/1xth44k/devs_gms_why_dont_you_care_about_the_health_of/) (205 pts, 211 comments): жалоба на remote repairs от "нейтралов" / вражеской faction. Для нас: видеть, **кто чинит цель**, полезно.
- **Lowsec freeport fights.** Threads [End of The First Freeport War](https://www.reddit.com/r/Eve/comments/1xstkzy/end_of_the_first_freeport_war/) и [The Hornburg Holds](https://www.reddit.com/r/Eve/comments/1xmzs6v/the_hornburg_holds_hydra_freeport_network_kind_of/): много lowsec small/medium gang контента; solo-пилоты спрашивают, как присоединиться.
- **Культура потерь.** Thread [EVE teaches you how to fit a ship but not how to lose one](https://www.reddit.com/r/Eve/comments/1y4jlyr/eve_teaches_you_how_to_fit_a_ship_but_not_how_to/) (197 pts): новички боятся потерять doctrine ship. Разбор боя после потери (что меня убило, почему) — нужен.
- **Solo FW видео**: [Eve Online solo pvp - Prophecy - Faction Warfare](https://www.reddit.com/r/eveonline/comments/1xyya7o/eve_online_solo_pvp_prophecy_faction_warfare/), [Zarzakh Days: Part 2](https://www.reddit.com/r/eveonline/comments/1xk125g/zarzakh_days_part_2/) (Angel FW, lowsec plexes).

### 1.3a Расширенная выборка Reddit (Arctic Shift harvest, 226 posts / 1293 comments)

**Сигнал 1 — новый HUD: читаемость "at a glance" — самая большая тема месяца.**

- [Did I take armor damage?](https://www.reddit.com/r/Eve/comments/1xv9bp2/did_i_take_armor_damage/) (760 pts, 409 comments, самый популярный post окна). Проблема: stacked proportional HP bars не дают быстро увидеть, есть ли armor damage. Comment: "You don't have 5 seconds in PvP just for hovering over your HUD".
- [New HUD good in concept, but way too big](https://www.reddit.com/r/Eve/comments/1xswlc6/new_hud_good_in_concept_but_way_too_big/) (220 pts): HUD слишком большой, нет sensor overlay. Игроки хотят старую tracking info в rad/s. Один comment прямо описывает желаемое: PvP HUD с данными о **speed и transversal цели** на экране, не в overview.
- [Me trying to read my ship's velocity with the new HUD](https://www.reddit.com/r/Eve/comments/1y1ur6y/me_trying_to_read_my_ships_velocity_with_the_new_hud/) (209 pts): speed читается плохо. Это критично для manual piloting.
- [I'm sure he didn't notice heat damage because of the new HUD](https://www.reddit.com/r/Eve/comments/1y3mcr5/im_sure_he_didnt_notice_heat_damage_because_of/) (68 pts): overheat damage почти не виден. Old HUD тоже плох: fixed segments, нужен hover, чтобы увидеть точный %.
- Список проблем в comment к [New HUD is actually pretty good...](https://www.reddit.com/r/Eve/comments/1xv8h20/) (12 pts): большой footprint, меньше information density, нет static datums для HP, overheat перекрывает module cycle, UI sounds нельзя выключить отдельно, transparency options не работают.
- Community mockups: [Interactive HUD Mockup](https://www.reddit.com/r/Eve/comments/1y2un4i/interactive_hud_mockup_for_those_that_dont_log_in/) (256 pts, сайт sven.tools/ui) с выбором Stacked / Sequential Relative / Sequential Fixed; [HP bars mockup](https://www.reddit.com/r/Eve/comments/1y2nvjn/mockup_of_how_to_add_relative_health_capacity_to/) (93 pts) с "cells" по 250 HP.
- **Вывод для нас:** игроки ценят **fixed, readable, glanceable** числа (speed, HP layer, heat), а не красивую графику. Наш overlay **не** должен повторять HUD клиента. Он должен давать то, чего в клиенте нет: кто держит, кто neut-ит, чем бить, application.

**Сигнал 2 — EULA и DWM previews: прямое правило для модуля Fleet preview.**

- В thread [EVE MultiPreview now runs natively on Linux](https://www.reddit.com/r/Eve/comments/1xp7g4q/) (15 pts) top comment (14 pts) цитирует CCP Grimmi. Смысл цитаты: overlay, который показывает **full, unchanged** EVE client в view-only mode, разрешён (пример — EVE-O Preview). **Cropped client previews** (часть окна, например local или overview, как отдельное окно) нарушают EULA guidance, за это можно получить ban.
- **Вывод для нас:** DWM fleet preview должен показывать **окно клиента целиком**, без crop частей и без interaction через preview. Я сверил это с кодом:
  - `native/Fleet.cs` → `LivePreview.Fit()` показывает окно клиента целиком. Rounded lid закрывает только углы. `Crop()` (строки 351–362) отрезает полосы по краям, только если aspect ratio клиента отличается от glass (ultrawide или окно нестандартного размера). Это не вырезка отдельной панели (local, overview), о которой говорит CCP Grimmi. Владелец считает это не критичным (27.11.2026).
  - Interaction: glass не активируется (`NOACTIVATE`, `HTTRANSPARENT`), а `WM_MOUSEWHEEL` уходит в наш handler `Wheel` (`Fleet.cs:598`). Этот handler только выбирает следующий или предыдущий client и выводит его на передний план (как hotkey). В EVE client wheel не передаётся. Это совпадает с правилом "bring the client to the front to interact".
  - В этой доработке код не менялся.

**Сигнал 3 — solo и small gang живы; zKill — главный источник обучения.**

- [This is a Top Tier PvP MMO](https://www.reddit.com/r/Eve/comments/1xx7ygr/) (65 pts, 100 comments). Top comment (24): "Small gang nano is where PvP shine the most", группа 4–5 пилотов может драться с fleet. Другой comment: EVE PvP лучше всего при 3–30 пилотах с каждой стороны.
- [Solo and Small Gang Faction Warfare Analysis 6mo & 1mo](https://www.reddit.com/r/Eve/comments/1xx8tlb/) (42 pts): анализ public killmails с порогом ≤ 20 attackers (автор думал о 15 и 25). Это рабочее определение "small gang" у сообщества.
- Советы новичкам в [PvP Fitting: DPS vs Tank](https://www.reddit.com/r/Eve/comments/1xv03y8/) и [Need help with PvP fits](https://www.reddit.com/r/Eve/comments/1xwmzx6/): "find pilots on zkill who get kills with it and try their fits", "lossmails will tell you how they do it". В FW frigate: scram + web с AB или disruptor с MWD.
- [SOLO KILL RAIJU](https://www.reddit.com/r/Eve/comments/1xt8rri/) (157 pts): comment "basically everything in eve relies on 3rd party applications". Третьи инструменты — норма, не исключение.
- Lowsec brawls с большим ISK ([Amamake brawl](https://www.reddit.com/r/Eve/comments/1xoypbs/), 322 pts; [Goons Will Never Take My Home Away Without a BRAWL](https://www.reddit.com/r/Eve/comments/1xm42kd/), 278 pts) — lowsec сейчас самая активная PvP зона.

**Сигнал 4 — balance темы, которые влияют на application hints.**

- [Can we revert the railgun nerf already?](https://www.reddit.com/r/Eve/comments/1xi3waz/) (111 pts): medium/large beams превосходят rails по range, tracking и DPS. Comment: игроки проверяют это в Pyfa, но спорят о реальном usage.
- Sync Rigs (Fractured Skies): [Sync Rigs on the Golem](https://www.reddit.com/r/Eve/comments/1xsmr0g/) (94 pts), [review of Empire Synchronizer Modules](https://www.reddit.com/r/Eve/comments/1xing83/) (35 pts). Comment: бонусы additive, а не multiplicative. Наш расчёт damage multiplier должен учитывать эти rigs, когда SDE получит их данные.

**Сигнал 5 — multiboxing.** [Multiboxers, I know I know](https://www.reddit.com/r/Eve/comments/1xhwcj9/) (36 pts, 178 comments): тема спорная. Comment описывает PvP multibox: pre-cycle guns, click в overview, переход к следующему client. Для нас: быстрое переключение clients полезно, но любой "one click → many clients" broadcast запрещён EULA, и мы его не делаем.

Чего в выборке **нет**: просьб о combat log overlay или о "threat list" прямо. Это пробел рынка или отсутствие сигнала — данные этого не различают.

### 1.4 Fractured Skies (10.11.2026), что важно для small gang

Первоисточник: [Fractured Skies Expansion Notes 24.02](https://www.eveonline.com/news/view/fractured-skies-expansion-notes) (06.11.2026).

- **FW:** NPC в FW complexes — максимум 5 waves (раньше бесконечный respawn); больше tags; SKINR-компоненты и boosters с NPC.
- **Новые battlecruisers (LP store):** Oracle Navy Issue (large energy turrets), Naga Navy Issue (cruise / torpedo), Talos Navy Issue (large hybrids, falloff, plate mass), Tornado Fleet Issue (large projectiles, falloff, MWD sig penalty reduction). MassivelyOP и Shacknews называют их "Attack Battlecruisers".
- **Balance:** Loki (notes называют его самым используемым PvP ship) — Projectile Scoping Array PG +30; Vengeance armor 816 → 1016, shield 664 → 464, cap recharge быстрее; Hawk — 10% kinetic bonus; Cerberus kinetic bonus 2.5% → 5%; Sacrilege missile RoF bonus 7.5% → 5%; Catalyst 265 → 275 m/s; Defender Missiles дешевле; Void Bomb медленнее.
- **UI:** Broadcast "Heal Target"; Fleet Watchlist auto-open; overview header sorting; новые overview groups (FW Rally Points). Изменений combat log нет.

---

## 2. Классы кораблей и resist profiles

### 2.1 Классы и роли в PvP

| Класс | T1 | T2 / T3 / faction варианты | Роль в small gang |
|---|---|---|---|
| Frigate | Rifter, Merlin, Punisher, Incursus, Atron, Slasher... | Assault Frigate (Wolf, Hawk, Retribution, Enyo, Vengeance, Harpy, Jaguar, Ishkur), Interceptor (Malediction, Crow, Ares, Stiletto), Covert Ops, Stealth Bomber, EAF (Keres, Kitsune, Sentinel, Hyena), Logi frig (Deacon, Kirin, Thalia, Scalpel); faction: Garmur, Cruor, Daredevil, Dramiel, Succubus, Worm, Comet | tackle, scout, solo, EWAR |
| Destroyer | Thrasher, Coercer, Corax, Algos, Catalyst | T3D (Svipul, Jackdaw, Hecate, Confessor), Interdictor (Sabre, Heretic, Flycatcher, Eris), Command Destroyer | DPS, bubble, solo |
| Cruiser | Rupture, Caracal, Vexor, Omen, Thorax, Stabber, Maller, Moa | HAC (Vagabond, Cerberus, Deimos, Zealot...), Recon (Huginn, Rapier, Arazu, Lachesis, Curse, Pilgrim, Falcon, Rook), HIC (Broadsword, Devoter, Phobos, Onyx), Logi (Scimitar, Guardian, Basilisk, Oneiros), T3C (Loki, Tengu, Legion, Proteus); faction: Vigilant, Orthrus, Cynabal, Ashimmu, Gila; Triglavian Vedmak, Ikitursa | основа small gang |
| Battlecruiser | Hurricane, Drake, Brutix, Harbinger | Command Ships (Sleipnir, Nighthawk, Astarte, Absolution...), Navy BC, Attack BC (Tornado, Naga, Talos, Oracle + новые Navy Issue) | DPS, boosts |
| Battleship | Tempest, Raven, Megathron, Apocalypse | Marauders, Black Ops (Panther, Widow, Sin, Redeemer), pirate (Machariel, Barghest, Leshak) | drops, anchors |
| Capital | Revelation, Phoenix, Moros, Naglfar (dread); Archon, Chimera, Thanatos, Nidhoggur (carrier); FAX (Apostle, Minokawa, Ninazu, Lif) | Supercarrier (Aeon, Wyvern, Nyx, Hel), Titan (Avatar, Leviathan, Erebus, Ragnarok) | вне small gang; "drop" на small gang |

EDENCOM (Skybreaker, Stormbringer, Thunderchild) и Triglavian (Damavik, Kikimora, Vedmak, Drekavac, Leshak) — отдельные линии со своими weapon systems (Vorton projectors, entropic disintegrators).

### 2.2 Resist profiles (base, без skills и modules)

Источник: Pyfa static data (`pyfa_src/staticdata/fsd_built`, данные **до** Fractured Skies). Значения resists в %. Порядок: EM / Thermal / Kinetic / Explosive.

**T1 (и faction, у которых base = T1 своей расы):**

| Раса | Shield | Armor | Hull | Акцент armor | Пример (S/A/H HP, sig, v) |
|---|---|---|---|---|---|
| Amarr | 0 / 20 / 40 / 50 | 50 / 35 / 25 / **20** | 33 все | Explosive +10 | Punisher 350/500/450, 37 m, 355 m/s |
| Caldari | 0 / 20 / 40 / 50 | 50 / **45** / 25 / 10 | 33 все | Thermal +10 | Merlin 500/350/400, 39 m, 320 m/s |
| Gallente | 0 / 20 / 40 / 50 | 50 / 35 / **35** / 10 | 33 все | Kinetic +10 | Incursus 400/450/500, 42 m, 340 m/s |
| Minmatar | 0 / 20 / 40 / 50 | **60** / 35 / 25 / 10 | 33 все | EM +10 | Rifter 450/450/350, 35 m, 365 m/s |

Правила:
- Shield T1 одинаков у всех рас: дыра в **EM**, сильный Explosive.
- Armor T1 одинаков (50/35/25/10) + 10% к одному типу расы. Дыра у всех — **Explosive** (кроме Amarr — частично).
- Hull: 33% ко всем типам у всех кораблей.
- Pirate faction корабли берут base одной из рас (пример: Cruor/Succubus = Amarr, Daredevil/Vigilant = Gallente, Dramiel/Cynabal/Machariel = Minmatar, Garmur/Orthrus/Worm/Gila = Caldari).

**T2 (Assault Frigate, HAC, Logi, Recon, Interceptor, HIC, Command, Interdictor, T3D):**

| Раса (линия) | Shield | Armor | Примеры |
|---|---|---|---|
| Amarr (AF, HAC, Logi, HIC, Command) | 0 / 20 / 70 / 88 | 50 / 35 / 62 / 80 | Retribution, Vengeance, Zealot, Guardian, Devoter, Absolution |
| Amarr Recon (Curse, Pilgrim) | 0 / 20 / 62 / 81 | 50 / 35 / 53 / 70 | |
| Amarr Interdictor, T3D, EAF | 0 / 20 / 55 / 75 | 50 / 35 / 44 / 60 | Heretic, Confessor, Sentinel, Legion (base) |
| Caldari (AF, HAC, Logi, Command) | 0 / 80 / 70 / 50 | 50 / 86 / 62 / 10 | Hawk, Harpy, Cerberus, Basilisk, Onyx, Nighthawk |
| Caldari Recon | 0 / 70 / 62 / 50 | 50 / 79 / 53 / 10 | Falcon, Rook |
| Caldari Dictor, T3D, EAF | 0 / 60 / 55 / 50 | 50 / 72 / 44 / 10 | Flycatcher, Jackdaw, Kitsune, Tengu (base) |
| Gallente (AF, HAC, Logi, HIC, Command) | 0 / 60 / 85 / 50 | 50 / 68 / 84 / 10 | Enyo, Ishkur, Deimos, Oneiros, Phobos, Astarte |
| Gallente Recon | 0 / 50 / 78 / 50 | 50 / 59 / 76 / 10 | Arazu, Lachesis |
| Gallente Dictor, T3D, EAF | 0 / 40 / 70 / 50 | 50 / 51 / 68 / 10 | Eris, Hecate, Keres, Proteus (base) |
| Minmatar (AF, HAC, Logi, HIC, Command) | 75 / 60 / 40 / 50 | 90 / 68 / 25 / 10 | Wolf, Jaguar, Vagabond, Scimitar, Broadsword, Sleipnir |
| Minmatar Recon | 62 / 50 / 40 / 50 | 85 / 59 / 25 / 10 | Huginn, Rapier |
| Minmatar Dictor, T3D, EAF | 50 / 40 / 40 / 50 | 80 / 51 / 25 / 10 | Sabre, Svipul, Hyena, Loki (base) |

Особые линии:
- Interceptors: мягкий бонус к одному типу (Malediction 0/20/40/60 shield, 50/35/25/30 armor; Crow thermal; Ares kinetic; Stiletto EM).
- Black Ops: Panther 36/37/40/50 – 74/49/25/10, Sin 0/35/64/50 – 50/47/60/10 и т.д.
- EDENCOM: shield 20 / 20 / 50 / 50, armor 50 / 45 / 25 / 10 (Skybreaker, Stormbringer, Thunderchild).
- Triglavian T1 (Damavik, Vedmak, Leshak): как Amarr T1. Triglavian T2 (Ikitursa, Draugur): shield 0/50/40/85, armor 50/75/25/65.
- Concord (Pacifier, Enforcer): 33% все слои, все типы.
- T3C (Loki, Tengu, Legion, Proteus): таблица выше — base hull; реальный профиль зависит от subsystems и skills.
- Capitals T1: как T1 своей расы.

Практика: T2 корабль "закрывает" дыры своего слоя tank. Minmatar T2 — дыра Kinetic/Explosive; Caldari T2 — EM (shield) и Explosive (armor); Gallente T2 — EM и Explosive; Amarr T2 — EM и Thermal. Это ядро будущей подсказки "чем стрелять".

Wiki: [Natural resistances](https://wiki.eveuniversity.org/Natural_resistances), [Damage types](https://wiki.eveuniversity.org/Damage_types).

---

## 3. Механики (формулы)

Формулы взяты из кода Pyfa и сверены с EVE University wiki. **Pyfa — GPL-3.** The Norns уже не берёт GPL-код (см. заметку про EVE-O Preview в `native/Fleet.cs`). Значит: формулы реализовать заново по математике, ship data брать из CCP SDE / ESI, а не из файлов Pyfa.

### 3.1 Damage types

Четыре типа: EM, Thermal, Kinetic, Explosive. Урон по слою = Σ(урон_типа × (1 − resist_типа)). Порядок слоёв: shield → armor → hull.

Типовые профили оружия:
- Lasers (Amarr): EM + Thermal (фиксировано линзой/crystal).
- Hybrids (Gallente/Caldari): Kinetic + Thermal.
- Projectiles (Minmatar): выбор ammo — любой тип (EMP = EM, Phased Plasma = Thermal, Fusion = Explosive).
- Missiles (Caldari): один тип на выбор (Mjolnir EM, Inferno Thermal, Scourge Kinetic, Nova Explosive).
- Drones: по типу дрона (Amarr EM, Caldari Kinetic, Gallente Thermal, Minmatar Explosive).
- Vorton (EDENCOM): тип урона задаёт condenser pack (charge); точное распределение — сверить по SDE. Entropic (Triglavian): Explosive + Thermal.

### 3.2 Resist stacking penalty

Pyfa (`eos/calc.py`):

```
val *= 1 + (bonus - 1) * exp(-(i^2) / 7.1289)     # i = 0, 1, 2, ... модули по убыванию силы
```

Эквивалент EVE Uni: `S(n) = 0.5 ^ (((n-1) / 2.22292081) ^ 2)` ([Stacking penalties](https://wiki.eveuniversity.org/Stacking_penalties)). Эффективность модулей: 1-й 100%, 2-й 86.9%, 3-й 57.1%, 4-й 28.3%, 5-й 10.6%.

Resist как множитель: resonance = 1 − resist. Каждый модуль умножает resonance на (1 − bonus × S(n)). Не penalized: Damage Control, ship hull bonuses, skills. Pyfa считает две отдельные цепочки: положительные модификаторы (бонусы) и отрицательные (штрафы); каждая сортируется по силе и получает penalty отдельно.

Пример: armor Explosive 10% + 2× Reactive/EANM (по ~20% exp каждый у II): (0.9) × (1 − 0.2) × (1 − 0.2×0.869) ≈ 0.595 → 40.5% resist.

### 3.3 Turret application

Pyfa (`graphs/data/fitDamageStats/calc/application.py`, `eos/calc.py`):

```
rangeFactor    = 0.5 ^ ((max(0, distance - optimal) / falloff) ^ 2)
trackingFactor = 0.5 ^ (((angularSpeed * optimalSigRadius) / (tracking * targetSig)) ^ 2)
chanceToHit    = rangeFactor * trackingFactor
```

- `angularSpeed` (rad/s) = transversal / distance. Orbit близко → высокая angular → промахи.
- `optimalSigRadius` (40 m small, 125 m medium, 400 m large): маленький sig цели против большой пушки → промахи.
- На дистанции optimal + 1×falloff: rangeFactor = 50%; optimal + 2×falloff: ~6%.
- Damage multiplier (`turret.py`): 1% шанс Wrecking (×3); иначе средний множитель `(0.01 + chanceToHit)/2 + 0.49`. Hit qualities в логе: Wrecks, Smashes, Penetrates, Hits, Glances Off, Grazes, misses completely.

### 3.4 Missile application

```
factor = min(1, targetSig / explosionRadius, ((explosionVelocity * targetSig) / (explosionRadius * targetSpeed)) ^ DRF)
```

- Большой explosion radius против маленького sig → урон падает линейно.
- Быстрая цель → урон падает со степенью DRF.
- Target painter увеличивает sig цели; stasis web снижает speed. Оба улучшают application.
- MWD увеличивает sig (обычно +500%) → по MWD-цели missiles и turrets попадают лучше. Afterburner sig не меняет.

### 3.5 Signature radius и lock time

```
lockTime = min(40000 / scanResolution / asinh(targetSig)^2, 1800)   # секунды
```

Малый sig = долгий lock и плохое application по цели. Sensor Dampener снижает scan resolution и lock range.

### 3.6 Capacitor и neuts

- Cap regen (Pyfa `capSim.py`): `dC/dt` пик при 25% cap; формула `C(t) = Cmax × (1 + (sqrt(C0/Cmax) − 1) × exp(−Δt/τ))^2`, τ = rechargeTime / 5.
- Energy Neutralizer снимает GJ у цели (и у себя). Nosferatu переливает cap от цели к себе, только если у цели % cap выше.
- Neut pressure отключает active tank (repairers, boosters), MWD, scram, guns с cap use (lasers, hybrids).
- Новый HUD добавляет gauge скорости gain/drain cap ([EVE Evolved: A New Horizon for the HUD](https://www.eveonline.com/news/view/eve-evolved-a-new-horizon-for-the-hud)).

### 3.7 Tackle

- **Warp Disruptor**: ~20–24 km, 1 point warp strength. MWD работает.
- **Warp Scrambler**: ~7.5–10 km, 2 points, выключает MWD и MJD.
- **Stasis Webifier**: −50…−60% speed, ~10–14 km (faction/officer дальше). Range factor = формула optimal/falloff выше.
- **Warp Disruption Field Generator / bubbles** (HIC, dictor): точки не нужны; stabs не помогают.
- Warp Core Stabilizer +1 strength; многие PvP-пилоты не ставят их (penalty на lock и range).

### 3.8 EWAR

- **ECM**: шанс jam = jammer strength / target sensor strength (за цикл). ECCM и сенсоры T2 снижают шанс.
- **Sensor Dampener**: −lock range или −scan resolution (scripts).
- **Tracking Disruptor**: −optimal/falloff или −tracking turrets. **Guidance Disruptor**: то же для missiles (explosion radius/velocity, range).
- **Target Painter**: +sig цели → лучше application.
- Все EWAR — stacking penalized против одной цели, у многих range = optimal + falloff.

### 3.9 Overheat

- Overload: +damage/RoF для guns, +strength для scram/web/point (scram на overload ~+20% range), +speed MWD/AB, +repair amount.
- Каждый цикл даёт heat damage модулю и соседним слотам в rack. Thermodynamics skill снижает heat. Модуль "burns out" при 100% damage. Ремонт: Nanite Repair Paste.
- Новый HUD: rack heat indicators у medallion, overload per-module и per-rack ([Evolution, not revolution](https://www.eveonline.com/news/view/evolution-not-revolution)).

### 3.10 Как modules меняют tank и speed (кратко)

- Armor: Plates (+HP, +mass → −agility, −speed), Energized/Reactive Hardeners и EANM (resists), Armor Repairers (active), Damage Control (+resists all layers, no penalty).
- Shield: Extenders (+HP, +sig), Hardeners/Amplifiers (resists), Boosters (active), Shield Power Relays/Rigs.
- Speed: MWD (+500% speed, +sig, cap use), Afterburner (+speed, sig без изменений), Nanofiber/Overdrive (+speed, −HP или −cargo), Inertia Stabilizers (+agility, +sig).
- Тип tank противника виден частично по ship type (shield vs armor бонусы расы) — это ключ для overlay без чтения памяти.

---

## 4. Существующие инструменты и их пробелы

| Инструмент | Что делает | Источник данных | Пробел для small gang |
|---|---|---|---|
| In-game overview packs (например, Z-S / SaraBe и др.) | цвета/фильтры overview | client settings | нет оценки угрозы, нет resists, нет истории боя |
| Новый HUD (opt-in) | medallion, cap gauge, overheat | client | customisation "not part of the first iteration"; жалобы на читаемость speed |
| zKillboard | killmails, история пилота | ESI / killmails | только **после** боя; на гриде вручную не смотрят |
| Pyfa | fitting, DPS/EHP, графики application | SDE + ESI fits | вне боя; не знает, что происходит сейчас |
| EVE-O Preview / EVE Preview Manager | DWM thumbnails, переключение окон | Windows DWM | только картинка окна; нет боевых данных |
| EVE MultiPreview (v3.1.0, Windows + Linux) | thumbnails, hotkeys, layouts, alerts, crop windows | DWM / X11 | crop частей client — по comment с цитатой CCP Grimmi это против EULA guidance (см. 1.3a) |
| sven.tools/ui (community mockup) | интерактивное сравнение old / new / rework HUD | web | только mockup, не работает с игрой |
| PySpy, HARUSPEX, Fly Safe, EVE Omni, Capsuleers.app, KillSync | paste local / D-scan → threat (по zKill) | clipboard + ESI + zKill | нужен paste; не связаны с боем; часть — cloud/accounts |
| D-scan tools (dscan.info, DSCAN ICU, Nimos dscantool) | разбор D-scan | clipboard / web | ручной paste, web |
| Telescope, Eveeye, Dotlan | карта, kills рядом | ESI + zKill | intel карты, не grid |
| Smarterbombing, eve-log-parser (crates.io) | парсинг combat log | gamelogs | PvE / статистика, нет PvP-специфики |

Источники: [EVE Uni Third-party tools](https://wiki.eveuniversity.org/Third-party_tools), [CCP developers: community tools](https://developers.eveonline.com/docs/community/), [HARUSPEX](https://forums.eveonline.com/t/haruspex-terminal-d-scan-and-local-intel-tool-macos-linux-windows/508318), [Telescope](https://forums.eveonline.com/t/telescope-1-1-2-open-source-intel-tool-multiplatform/519696), [Fly Safe](https://forums.eveonline.com/t/tool-fly-safe-free-fully-unlocked-eve-online-desktop-intel-companion/517582), [PySpy](https://github.com/Eve-PySpy/PySpy).

**Главный пробел:** нет инструмента, который в реальном времени из combat log показывает **бой** small gang: кто меня держит (scram/point), кто neut-ит, кто чинит цель, какой ship type атакует и чем по нему стрелять, и что я сделал не так после потери. Intel-инструменты работают **до** боя, zKill и Pyfa — **после** или **вне** боя.

---

## 5. Что The Norns уже имеет и какие данные доступны

### 5.1 Модули сейчас

- **Vorton projector** — per-pilot и fleet DPS из combat log.
- **Smartbombs / Lightning rod** (Competition mode) — per-module DPS, ECG-график runner.
- **ISK grid** — bounties heat matrix.
- **Fleet preview / Carousel** (`Fleet.cs`, `EveO.cs`) — DWM thumbnail одного клиента, переключение окон, off by default. Без инъекции.
- Alerts: titan / dread / commander на гриде, Tuning (`Tune.cs`), Statistics, Read logs.
- Парсер (`DpsGraph.cs`): `(combat)` hits/misses, `(bounty)`, `(notify)` warp follow. **Neut, reps, scramble строки сейчас отбрасываются** (`DpsGraph.cs:167`).

### 5.2 Обещания проекта (README) — граница для proposals

README: The Norns только **читает** combat logs и titles окон `EVE - <character>`; не шлёт ввод в игру; **нет screen capture / OCR**; не читает память, сеть, cache; в сеть ходит **только для updates**.

Значит, три уровня для любой функции:
- **Tier A — в рамках текущих обещаний:** только gamelogs, titles окон, DWM thumbnails, локальные статические данные.
- **Tier B — новый источник, нужно решение владельца:** clipboard paste (local / D-scan), ESI SSO (свои fits/skills), zKillboard / ESI public lookups (сеть). EULA-safe, но меняют текст README.
- **Tier C — не рекомендую:** OCR/screen reading overview, чтение памяти, инъекция, input broadcasting. Ломают обещание README и/или EULA.

CCP о overlays: CCP не одобряет software, которое "modifies the client or otherwise confers an unfair benefit"; comfort overlays (chat, Steam, браузер) допустимы ([Overlays, ISK Buyer Amnesty and Account Security](https://www.eveonline.com/news/view/overlays-isk-buyer-amnesty-and-account-security), 2016 — старый пост, перед релизом проверить актуальную Third-Party Policy). Окно поверх клиента, которое показывает данные из логов, по смыслу ближе к comfort overlay, но DWM-клиенты должны оставаться "as shipped", ввод — только от пользователя.

### 5.3 Реальные форматы строк (из логов владельца, имена анонимизированы)

Проверено grep по 444 файлам. HTML-теги убраны, `&lt;`/`&gt;` показаны как `<`/`>`.

```
[ 2026.10.27 18:53:06 ] (combat) 2874 to PilotA[TICK](Nestor) - Large Vorton Projector II - Hits
[ 2026.10.28 22:40:10 ] (combat) 1576 from PilotB[TICK](Thunderchild) - Large Vorton Projector II - Hits
[ ... ] (combat) N to PilotC[TICK](Tempest) - Large EMP Smartbomb II - Hits
[ ... ] (combat) Warp scramble attempt from Coreli Guardian Spy to you!
[ ... ] (combat) Warp scramble attempt from Coreli Guardian Agent to PilotD <TICK>(Thunderchild)
[ ... ] (combat) Warp disruption attempt from Siren I <TICK>(Siren I) to PilotE <TICK>(Zirnitra)
[ 2026.11.05 19:14:23 ] (combat) 550 GJ energy neutralized PilotF <TICK>(Typhoon) - Heavy Infectious Scoped Energy Neutralizer
[ ... ] (combat) 234 remote shield boosted to Structure - Name [TICK](Metenox Moon Drill) - Medium Remote Shield Booster II
[ ... ] (combat) N remote shield boosted by PilotG <TICK>(Basilisk) - Large Remote Shield Booster II
[ ... ] (notify) Medium Remote Shield Booster II deactivates because its target, ..., is not locked.
```

Выводы:
- **Hit lines несут ship type атакующего/цели**: `Name[TICK](Ship)`. Это главный data hook: ship type → base resists, sig, speed, race → рекомендация damage type.
- Tackle lines есть и для NPC, и для игроков (`Warp scramble attempt`, `Warp disruption attempt`), со стороной (`to you!` или третий пилот) и ship type.
- Neut и remote rep lines есть, с ship type и модулем.
- Weapon name в hit line есть (проверено для Vorton и smartbombs). Damage type в логе нет. Предположение (не проверено, missile lines в логах владельца нет): для missiles лог даёт имя missile (тогда тип урона виден), для turrets — имя пушки без ammo.
- **Не найдено в логах владельца** (формат не проверен, нужен PvP sample): stasis webifier, ECM jam, sensor damp, tracking disruptor, target painter, incoming neut "from", remote armor repair, nosferatu. Логи в основном PvE (EDENCOM ratting) с эпизодами PvP (Zirnitra/Revelation Navy Issue drop).
  - Update 27.11: incoming neut и remote armor repair проверены в тестовом бою (см. 5.4). Web, ECM, damp, TD, TP, nos — по-прежнему не проверены.

### 5.4 Тестовый бой 27.11.2026: три log одного боя

Владелец сделал тестовый бой. У него было три персонажа, и в одной системе были три log за один и тот же бой (19:46–19:51 EVE time). Имена заменены на роли.

| Роль | Ship | Ship name в `(notify)` | Сторона |
|---|---|---|---|
| **Dictor** | Sabre (interdictor) | `NameD` | флот 1 |
| **Logi** | Oneiros (armor logistics) | — | флот 1 |
| **Solo** | Kikimora (Triglavian destroyer) | `NameS` | solo |

**Ход боя (из трёх log):**

1. 19:46:31 — Logi чинит Dictor (2× Medium + 1× Large Remote Armor Repairer II) ещё до первого выстрела. Все reps = `0`: armor у Dictor полный.
2. 19:47:09 — Dictor стреляет по Solo (125mm Gatling AutoCannon II).
3. 19:47:15 — Solo стреляет по Dictor (Light Entropic Disintegrator II) и neut-ит его: 50 GJ каждые 6 s (Small Gremlin Compact Energy Neutralizer).
4. 19:47:44 — Logi переводит Large RR и один Medium RR на **Solo**, то есть на противника. В тесте это нормально. В реальном бою overlay должен сразу показать это как аномалию ("neutral reps").
5. 19:47:50–57 — на Dictor впервые приходят ненулевые reps: 256 + 256 + 256 + 45 = 813 HP armor. Значит, shield у Dictor закончился.
6. 19:47:49 — Solo перестал стрелять. 19:47:59 — Dictor перестал стрелять.
7. 19:48:02 — Dictor ставит warp scramble на Solo.
8. 19:48:34 — neut дал 5 GJ вместо 50: **capacitor Dictor пуст**.
9. 19:48:40 — neut Solo не работает: "too far away … closer than 10000 meters" (Dictor дальше 10 km). 19:49:01 — Logi теряет lock на Dictor: "must be within 88 km".
10. 19:49:56 — Logi теряет lock на Solo, RR выключаются ("deactivates because its target, NameS, is not locked").
11. 19:50:11 — второй заход: Dictor снова ближе 10 km. Neut 50 GJ каждые 6 s, 19:50:16 — снова scram, около 19:50:14 — Interdiction Sphere Launcher (bubble; в log есть только `(notify)` о том, что модуль нельзя выключить во время цикла).
12. 19:50:38–50 — Logi снова чинит Dictor тремя RR (все `0`), потом теряет lock.
13. 19:51:09 — последний выстрел Dictor (92, Grazes). 19:51:11 — neut дал 2 GJ: capacitor Dictor снова пуст. Строк о гибели корабля нет.

**Цифры:**

| | Damage | Время | DPS | Примечание |
|---|---|---|---|---|
| Solo → Dictor | 4 431 (16 выстрелов) | 34 s | ~130 | spool-up Entropic Disintegrator: volley 144 → 542 |
| Dictor → Solo | 3 533 (23 выстрела) | 50 s | ~71 | много Glances Off / Grazes: у Kikimora маленький signature |
| Neut Solo → Dictor | ~700 GJ + ~550 GJ | 2 захода | ~8,3 GJ/s | cap пуст в конце обоих заходов |
| RR Logi | 813 HP на Dictor, 0 на Solo | | | весь урон по Solo пришёл на shield |

**Форматы, которые этот бой подтвердил:**

```
(combat) <color=0xff7fffff>50 GJ energy neutralized NameX <TICK>(Ship) - Small Gremlin Compact Energy Neutralizer   ← мой neut
(combat) <color=0xffe57f7f>50 GJ energy neutralized NameX <TICK>(Ship) - Small Gremlin Compact Energy Neutralizer   ← neut на меня
(combat) 256 remote armor repaired by NameX <TICK>(Oneiros) - Medium Remote Armor Repairer II   ← reps на меня
(combat) 256 remote armor repaired to NameX <TICK>(Sabre) - Medium Remote Armor Repairer II     ← мои reps
(combat) Warp scramble attempt from NameX <TICK>(Sabre) to you!
(combat) Warp scramble attempt from you to NameX <TICK>(Kikimora)
(notify) NameD is too far away to use your Small Gremlin Compact Energy Neutralizer on, it needs to be closer than 10000 meters.
(notify) The target NameD is too far away. It must be within 88 km.
(notify) You have lost your target lock on NameD. All modules being used on their vessel will be deactivated.
```

**Выводы для parser и overlay:**

- **Направление neut определяет только цвет.** Текст одинаковый в обоих направлениях, и имя в строке — это всегда другая сторона. `0xff7fffff` = мой neut, `0xffe57f7f` = neut на меня. Если color tags убраны (текст скопирован из окна log в клиенте), направление узнать нельзя.
- **RR:** `by` = reps на меня, `to` = мои reps. Значение `0` = armor цели полный. Это бесплатный индикатор "armor не тронут".
- **Spool-up Triglavian виден по росту volley.** Overlay может показать: "Triglavian разогнался, урон растёт".
- **Пустой capacitor цели виден по neut:** amount меньше номинала (5 GJ, 2 GJ вместо 50).
- **Пороги range из `(notify)`:** "closer than 10000 meters", "within 88 km", "lost your target lock". Точной дистанции в log нет.
- **Ship name ↔ pilot:** в `(notify)` есть ship name, а не pilot. Их можно связать по совпадению времени событий в нескольких log.
- **Три log вместе дают полную картину боя.** The Norns и так видит всех своих клиентов (Fleet preview), поэтому может читать log всех персонажей одновременно (A7, A8).
- Нет в log: HP и resists, speed, transversal, точная дистанция, момент, когда закончился shield у Kikimora (armor-reps = 0, значит урон шёл только по shield).

### 5.5 Тестовые бои 28.11.2026: nosferatu, свой capacitor, kill

Два боя, два log (у каждой стороны свой). Роли: **Wolf** (assault frigate) и **Gnosis**. Во втором бою пилот Wolf пересел в Ibis (rookie ship), и Gnosis уничтожил Ibis.

**Бой 1 (07:39:56–07:41:46): Wolf против Gnosis**

| | Damage | DPS | Примечание |
|---|---|---|---|
| Wolf → Gnosis | 10 374 (41 выстрел, 89 s) | ~117 | 200mm AutoCannon II |
| Gnosis → Wolf | 805 (27 выстрелов, 85 s) | ~9,5 | 150mm Light AutoCannon I, много Grazes / Glances Off |
| Neut Gnosis → Wolf | 581 GJ (12 циклов) | | Small Gremlin + Medium Infectious Scoped |
| Nos Wolf ← Gnosis | 396 GJ (44 цикла по 9 GJ) | | Small Ghoul Compact Energy Nosferatu |

Capacitor у Wolf два раза падал до 0,0 (07:40:29 и 07:40:52). В эти моменты Ancillary Armor Repairer и Warp Scrambler не включились.

**Бой 2 (07:44:52–07:45:49): Gnosis уничтожил Ibis**

1. 07:43:42 — пилот Wolf пересел в rookie ship (`board a Corvette?`).
2. 07:44:37–45 — пять раз `Target is invulnerable` у Gnosis: защита после смены корабля (session change).
3. 07:44:52 — Gnosis стреляет по Ibis, 07:44:53 — warp disruptor, 07:44:57 — два neut (50 + 114 GJ).
4. 07:45:22 — последнее попадание по Ibis. Всего 637 damage за 10 попаданий (~21 DPS).
5. 07:45:27 — имя цели в hit line стало `Wreck of: Ibis - …`: **Ibis уничтожен**.
6. 07:45:27–49 — Gnosis ещё 8 раз стрелял по wreck (~700 damage впустую): guns продолжают цикл.

**Новые форматы:**

```
(combat) <color=0xff7fffff>+9 GJ energy drained from NameX <TICK>(Gnosis) - Small Ghoul Compact Energy Nosferatu   ← мой nos
(combat) <color=0xffe57f7f>-9 GJ energy drained to NameX <TICK>(Wolf) - Small Ghoul Compact Energy Nosferatu        ← nos на меня
(notify) Small Ancillary Armor Repairer requires 40,0 units of charge. The capacitor has only 0,0 units.
(notify) Warp Scrambler II requires 4,5 units of charge. The capacitor has only 1,8 units.
(hint) Small Gremlin Compact Energy Neutralizer is already active
(notify) Target is invulnerable.
(question) Are you sure you wish to leave your active ship and board a Corvette?
(combat) 123 to Wreck of: Ibis - NameX[TICK](Caldari Rookie ship Wreck) - 150mm Light AutoCannon I - Smashes
```

**Выводы:**

- **Nos:** направление видно по знаку и предлогу (`+ … from` = мой, `- … to` = на меня). Для nos цвет не нужен, для neut нужен.
- **Свой capacitor:** точное значение есть только в момент, когда модуль не включился. Это готовый сигнал `CAP EMPTY` + «модуль X не работает».
- **Свой fit частично:** названия своих модулей есть в outgoing lines и в notify (оружие, nos, neut, scram, repairer). Это не даёт ship type, но даёт класс и часть fit.
- **Kill:** строки "destroyed" нет. Признак kill — имя цели меняется на `Wreck of: <Ship> - <Pilot>[TICK](… Wreck)`. Момент kill = между последним hit по кораблю и первым hit по wreck. Overlay может показать `TARGET DESTROYED` и "you are shooting a wreck".
- **Смена своего корабля:** `board a Corvette?` и подобные `(question)` — trigger, чтобы сбросить данные о своём корабле и определить его снова. Точного ship type в этой строке нет (только "Corvette").
- **Invulnerable:** повторы `Target is invulnerable` = цель в session change.
- **Числа в notify в локальном формате:** запятая (`40,0`), пробел в тысячах (`1 578%`).
- **Проблема:** в log жертвы (Ibis) после 07:44:57 нет ни одной строки: ни incoming damage, ни гибели. Проверено ещё раз 28.11 после боя — файл не изменился. Значит, свою гибель в своём log, вероятно, не видно. Гибель видно по log другой стороны, по вопросу о self-destruct капсулы или по ссылке на zKill. Нужна ещё одна проверка после перезапуска клиента.
- **По-прежнему нет:** точный тип своего корабля, damage type и ammo, web, ECM, damp, TD, TP, guidance disruptor, bubble, HP, range, speed.

---

## 6. Proposals: PvP overlay / HUD для The Norns

Оценки: Value (V) и Feasibility (F) от 1 до 5. Ранг = по V×F, затем по tier. Все UI-строки будут на English; каждое новое окно проходит checklist главного окна (тот же UI, живые настройки).

### Tier A — только gamelogs / DWM (в рамках README)

| # | Функция | Что показывает | Данные | V | F | Статус формата |
|---|---|---|---|---|---|---|
| A1 | **Tackle alarm** | Крупный индикатор "SCRAMMED / POINTED by <ship> (<pilot>)", таймер с последней попытки; разные цвета scram vs point; звук (opt-in). Для solo: "MWD off — scram" | `Warp scramble/disruption attempt ... to you!` | 5 | 5 | проверен для NPC (Coreli) и источника `Siren I` (вероятно, не корабль); для player ship формат предположен таким же |
| A2 | **Threat list on grid** | Список врагов, кто бьёт меня / флот: ship type, incoming DPS за 10 s, weapon, hit quality; сортировка по DPS. Primary candidate = кто бьёт сильнее | hit lines `from Name[TICK](Ship)` | 5 | 4 | проверен |
| A3 | **"Shoot this" resist hint** | Для цели (последний `to`): race + класс (T1/T2) из ship type → слабый damage type на shield и armor ("Vagabond: shoot KIN/EXP"). Таблица resists из CCP SDE (локальный файл в release) | ship type из hit lines + локальная таблица | 5 | 4 | проверен (ship type); таблица — работа |
| A4 | **Neut pressure meter** | GJ/s neut на меня и флот, кто neut-ит (ship, module); предупреждение "cap tank at risk" | `energy neutralized` lines | 4 | 4 | проверен (5.4): направление только по цвету (`0xff7fffff` мой, `0xffe57f7f` на меня) |
| A5 | **Logi watch / "who reps the target"** | Кто чинит мою цель (remote shield/armor), HP/s; подсветка "neutral reps" (сигнал PLA thread) | `remote ... boosted/repaired by/to` | 4 | 4 | shield и armor проверены (5.4); reps на цель врага видны только в log того, кто чинит, или того, кого чинят |
| A6 | **Application meter (PvP)** | Hit quality распределение (Wrecks…Grazes, misses) по цели за бой; "you are out of falloff / tracking" подсказка, если доля Grazes/Glances растёт | hit lines (уже парсятся) | 4 | 5 | проверен |
| A7 | **Fight recap после боя / потери** | Таймлайн: кто первым поставил point, когда пришёл neut, кто давал DPS, сколько DPS я дал и кому. Отвечает на "почему я умер" (сигнал thread про потери) | все строки выше + Statistics | 4 | 4 | проверен для hits/tackle |
| A8 | **Fleet tackle board (multibox)** | Для 2–5 своих клиентов: кто из моих держит кого, кто под scram; через уже существующий Carousel — клик = переход к клиенту под угрозой | логи всех клиентов + DWM | 4 | 4 | проверен |
| A9 | **Grid alert для PvP** | Расширение titan/dread alerts: capital / Black Ops / HIC (`Warp disruption attempt from <HIC>`) на гриде → hull heat | hit/tackle lines + список ship types | 4 | 5 | проверен для hit lines; bubbles (dictor/HIC) скорее всего не пишут combat log line — HIC виден только по focused point или по hits |
| A10 | **Overheat / module log helper** | По `(notify)` строкам: модуль "burnt out", "deactivates because target not locked" → короткие уведомления | `(notify)` lines | 2 | 3 | частично |

### Tier B — новый источник данных, нужно решение владельца

| # | Функция | Источник | V | F | Риск / цена |
|---|---|---|---|---|---|
| B1 | **Local / D-scan paste analyzer** | clipboard (пользователь копирует сам) → ship types, классы, угроза, состав врага; связка с A3 | 4 | 4 | новый input; README нужно дополнить |
| B2 | **Own fit awareness** | ESI SSO (свои fits, skills) или экспорт из Pyfa (EFT text) → мои resists, DPS по типам → "my weak layer vs their weapons" | 4 | 3 | аккаунт/SSO, сеть; без GPL-кода Pyfa |
| B3 | **Pilot threat lookup** | zKillboard / ESI public для пилотов из логов/paste: kills, любимые ships, solo % | 3 | 4 | сеть к третьей стороне; README "only updates" |
| B4 | **Engage / disengage estimator** | A2 + A3 + B2: грубая оценка "time to kill vs time to die" | 4 | 2 | нужны B2 и SDE; точность ограничена |

### Tier C — не рекомендую

- OCR overview / брекетов, чтение памяти клиента, инъекция, автоклики, input broadcasting через Carousel. Ломают README ("no screen capture / OCR", "never sends anything to the game") и рискуют EULA.

### 6.1 Ранжированный итог (top 6)

1. **A1 Tackle alarm** — максимальная ценность для solo и tackle-пилота; формат проверен; маленький виджет (минимализм, сигнал LUA thread).
2. **A2 Threat list** — ship type уже есть в hit lines; переиспользует парсер DpsGraph.
3. **A6 Application meter** — почти бесплатно: hit quality уже парсится.
4. **A3 Resist hint** — уникальная функция; нужна локальная таблица resists из SDE (данные раздела 2.2 — образец, но из CCP SDE, не из Pyfa).
5. **A9 PvP grid alert** — расширение существующего механизма hull heat.
6. **A7 Fight recap** — сильная ценность для обучения; опирается на Statistics.

Затем A8, A4, A5 (после получения PvP log samples), затем Tier B по решению владельца.

### 6.2 Как это ложится на модули

- Новый режим (по аналогии с Competition mode): **PvP mode**. Три зоны экрана = три модуля (по naming-правилу проекта): например, **Threat** (A2 + A3) вместо Vorton projector, **Tackle** (A1 + A4) вместо Smartbombs, **Recap / Application** (A6 + A7) вместо ISK grid.
- Hull heat (уже есть) → tackled / capital on grid.
- Carousel (Fleet.cs) → A8 переход к клиенту под scram.
- Tune.cs → все пороги (окна 10 s, цвета, таймеры) как tunable параметры.

### 6.3 Решения владельца (28.11.2026)

Low-fi прототип: Figma "The Norn", страница Screens, секция `10 · PvP mode · low fidelity` (7 экранов на compact корпусе).

| Тема | Решение |
|---|---|
| Источник данных | **Один log, одно окно.** PvP mode всегда читает один gamelog персонажа, который игрок выбрал при включении. Fleet board (multibox, A8) — не сейчас. |
| Свой корабль | Вместо ESI ship: **игрок вставляет fit своего корабля** (EFT text) в Settings → вкладка **PvP mode**. По fit приложение знает ship type, modules и resists. |
| ESI SSO | Запланировать **ESI login на уровне всего приложения** (не только PvP) для более точных данных. Это отдельная задача; README и privacy нужно изменить. |
| Корабль врага | Только ship type из hit line + **base hull resists** и описание корабля. Fit врага неизвестен — это нормально. |
| Damage type | Выводится по названию оружия через **свою базу данных** (из SDE). |
| Drones | **Отдельная шкала**, включается опционально в Settings. |
| Bubble | **Игнорировать**: в log жертвы нет строки. |
| База данных | Создать **свою базу** оружия, ammo, drones, EWAR modules и кораблей с типами урона и характеристиками EVE. Обращаться к ней при каждом обнаруженном входящем уроне или EWAR. Источник: локальные данные SDE (`pyfa_src/staticdata/fsd_built`: types, groups, typedogma, dogmaattributes — это данные CCP; код Pyfa не берём). |
| Главный показатель | **Hit quality.** |
| Важные данные | **Cap pressure** (GJ/s neut на меня, "target cap empty" при amount меньше номинала), **Spool-up meter** (Triglavian), **Logi watch** (кто чинит меня и цель, "armor intact" при reps = 0, "neutral reps"). |
| DPS in/out ratio | **Да.** Окно расчёта — **5 s** (не 15). Ratio = incoming / outgoing; долго высокий ratio → сигнал "fight goes against you". Это подсказка: HP сторон неизвестны. |
| Fight recap | **Да.** Карточка после боя (нет combat lines N s или цель стала wreck): таймлайн (начало, первый scram/point, neut, пустой cap, kill) + итоги (урон in/out всего, по врагу, по оружию, hit quality). |

---

### 6.4 База данных PvP (`native/res/pvp_db.json`)

Собрана 28.11.2026 скриптом `tools/pvpdb/build_pvpdb.py` из данных SDE (CCP). Проверка: `tools/pvpdb/check_pvpdb.py`.

```
python -I tools/pvpdb/build_pvpdb.py <sde_dir> native/res/pvp_db.json
python -I tools/pvpdb/check_pvpdb.py native/res/pvp_db.json <gamelogs_dir>
```

- **Источник сейчас:** локальная копия `pyfa_src/staticdata` (client build 3624425, dump 17.10.2026 — **до** Fractured Skies). Берутся только данные CCP (fsd_built JSON), код Pyfa не используется. Перед release базу нужно собрать заново на свежих данных.
- **Формат входа:** скрипт читает Phobos-style FSD JSON dump (`fsd_built/*.json`, `typeName['en-us']`). Официальный SDE от CCP имеет другую структуру файлов, поэтому для него нужен адаптер входа. Не проверено, это следующая работа.
- **Совпадения имён:** 18 имён принадлежат двум typeID (все — переводы на других языках и `Velator`). Правило выбора: ships > weapons > drones > ewar > reps > charges > tank, потом меньший typeID. Две сборки подряд дают одинаковый файл (одинаковый MD5).
- **Размер:** ~1,7 MB JSON, без отступов. Приложение должно загружать файл только при включении PvP mode.
- **Ключ записи — typeID.** Таблица `names` даёт typeID по имени **на всех 8 языках SDE**: log и EFT fit пишутся на языке клиента.

| Таблица | Записей | Что в записи |
|---|---|---|
| ships | 424 | group (класс), race, sig, speed, cap, HP [shield, armor, hull], resists по слоям `[em, th, ki, ex]` в % (hull base); `resBonus` — hull bonus к resists слоя из traits (90 кораблей); `hpBonus` — bonus к HP plates / extenders (55 кораблей, в основном battleships) |
| weapons | 947 | kind (turret, launcher, smartbomb, vorton, doomsday, breacher), optimal, falloff, tracking, rof, damage multiplier, charge groups и size, **возможные damage types** (из совместимых charges), **spool** (Triglavian: perCycle, max) |
| charges | 824 | dmg `[em, th, ki, ex]`, множители range / falloff / tracking, данные missile (velocity, flight time, explosion radius / velocity, DRF) |
| drones | 248 | dmg, multiplier, optimal, falloff, tracking, rof, speed, sig; fighters (dmg двух abilities); EWAR drones (neut, web) |
| ewar | 292 | kind (scram, point, web, grapple, neut, nos, ecm, burst_jammer, damp, weapon_disruptor, painter, bubble, shield_disruptor), range, falloff, cycle, сила эффекта |
| reps | 151 | kind (remote_shield, remote_armor, remote_hull, remote_cap), amount, range, cycle |
| tank | 985 | модули и rigs, которые меняют resists или HP (для fit paste): resist bonus, resonance (DC, RAH), HP bonus (plates, extenders, bulkheads, rigs в %) |
| fallback | 22 правила | ключевое слово в имени → kind, для имён не из базы (mutated, NPC, `Wreck`) |

**Проверка (28.11.2026):** все 88 имён ship / weapon / module из gamelogs владельца найдены в базе (unresolved: 0). Примеры:
- Light Entropic Disintegrator II → turret, types `th, ex`, spool `0.07 / 2.125`;
- Heavy Electron Blaster II → `th, ki`; 200mm AutoCannon II → `em, th, ki, ex` (ammo в log нет, поэтому это набор возможных типов);
- Vespa II → **Kinetic** (Caldari drone), Infiltrator II → EM, Hobgoblin II → Thermal;
- Small Gremlin neut → 50 GJ, Medium Infectious Scoped neut → 165 GJ (в бою было 114 и 11 — falloff и пустой cap), Small Ghoul nos → 9 GJ;
- "Caldari Rookie ship Wreck" → fallback `wreck`.

**Ограничения (записаны в `meta.limits`):**
- значения базовые: без skills, implants, heat и fit bonuses;
- resists кораблей — hull base; hull bonus к resists — отдельно в `resBonus` (skills V), mode bonuses не учтены;
- у turrets — набор возможных damage types, не один тип;
- amount из базы **нельзя** считать номиналом для "cap empty": сравнивать с самым большим amount этого модуля в текущем бою;
- resists своего корабля из fit считает `native/PvpFit.cs` (см. 6.5).

### 6.5 Resists и HP своего корабля из fit (`native/PvpFit.cs`)

Сделано 28.11.2026. Вход — EFT text, который игрок вставляет в Settings → PvP mode. Выход — resists по слоям `[em, th, ki, ex]`, HP и EHP (uniform damage). Это наш упрощённый расчёт, не полный dogma engine.

**Разбор EFT:** первая строка `[Ship, Fit name]`; одна строка — один module (`Name, Charge`, суффикс `/OFFLINE`); `[Empty X slot]` пропускается; строка `Name xN` — это drones, cargo или implants, она **никогда** не даёт tank (запасной membrane в cargo не считается); суффикс ` [N]` у mutated module из Pyfa убирается, считается base module. Имена ищутся в `names` (8 языков клиента). Строка не из базы попадает в список `unknown` (например, MWD: у него нет эффекта на tank).

**Формула (resonance r = 1 − resist):**
1. r = hull base × (1 − `resBonus`). Hull bonus — без stacking penalty.
2. × resonance Damage Control — без stacking penalty.
3. × все resist modules и rigs слоя, со stacking penalty отдельно для каждого слоя и damage type: сначала самый сильный, i-й даёт `exp(−(i / 2.67)²)` от своего эффекта.
4. Слой берётся из group: Shield Hardener, Shield Resistance Amplifier, Flex Shield Hardener, Rig Shield → shield; Armor Hardener, Armor Coating, Energized Armor Membrane, Flex Armor Hardener, Rig Armor → armor. RAH — через свои resonance attributes (penalty есть, профиль 15 % на все типы).
5. Compensation skills V: bonus × 1.25 только для Shield Resistance Amplifier, Armor Coating, Energized Armor Membrane (так в описании skill в SDE). Hardeners и rigs — без skill.
6. HP: shield = (hull + extenders × `hpBonus.ext`) × 1.25 (Shield Management V) × rigs; armor = (hull + plates × `hpBonus.plate`) × 1.25 (Hull Upgrades V) × rigs; hull = hull × 1.25 (Mechanics V) × rigs × Reinforced Bulkheads (со stacking penalty). HP rigs (Trimark, Core Defense Field Extender, Transverse Bulkhead) — без penalty.
7. EHP слоя = **точное** HP / среднее r слоя (uniform damage). Клиент считает так же.
8. **Assault Damage Control active:** attribute `resistanceMultiplier` (0.25) **заменяет** passive bonus ADC на всех слоях и типах. `Calc(fit, true)` даёт это состояние. В базе у ADC есть `active_ms` (ADC II — 10.125 s) и `cooldown_ms` (150 s).
9. **Как показывает клиент:** resist = 100 − floor(r × 100), поэтому 53.1 % показан как 54 %; HP и общий EHP округлены вниз. Это поля `ResistShown`, floor(`Hp`) и `EhpShown`.

**Проверка:** `TheNorns.exe --selftest-pvpfit <db|-> <fits.txt> <out.txt>` (`-` = embedded база). 6 fits (Wolf bare / armor / armor + запасные modules в cargo, Abaddon с 3 membranes + RAH + offline plate, Drake shield, Raven plates + bulkheads) дали **одинаковые** числа в C# и в отдельном Python расчёте (24 из 24 строк). Это проверка кода по формуле, не по игре.

**Приёмка по клиенту (28.11.2026):** Wolf владельца (Shadow Serpentis Kinetic Coating, Dark Blood Explosive Coating, Assault Damage Control II; окно Fitting, simulation):

| Состояние | Слой | Клиент | Наш расчёт (shown) |
|---|---|---|---|
| ADC passive | shield | 77 / 63 / 45 / 54, 527 hp | 77 / 63 / 45 / 54, 527 |
| | armor | 91 / 71 / 58 / 50, 1128 hp | 91 / 71 / 58 / 50, 1128 |
| | hull | 54 ×4, 967 hp | 54 ×4, 967 |
| | EHP | 6 811 | 6 811 |
| ADC active | shield | 94 / 90 / 85 / 88 | 94 / 90 / 85 / 88 |
| | armor | 98 / 92 / 89 / 86 | 98 / 92 / 89 / 86 |
| | hull | 84 ×4 | 84 ×4 |
| | EHP | 23 000 | 23 000 (точно 23 000.7) |

**Второй fit — Marshal владельца** (Black Ops, Damage Control II, Pith X-Type Thermal и Kinetic Shield Hardener, без rigs на tank):

| Слой | Клиент | Наш расчёт (shown) |
|---|---|---|
| shield | 48 / 81 / 81 / 48, 6 250 hp | 48 / 81 / 81 / 48, 6 250 |
| armor | 49 ×4, 6 250 hp | 49 ×4, 6 250 |
| hull | 60 ×4, 5 000 hp | 60 ×4, 5 000 |
| EHP | 42 135 | 42 135 (точно 42 135.6) |

Итог: оба fits совпадают с клиентом полностью (resists, HP, EHP). Клиент показывает EHP, округлённый вниз: это подтверждают все три проверки. Проверены: hull base, DC, ADC passive и active, armor coatings с compensation skill, active shield hardeners. Ещё **не проверены** в клиенте: shield amplifiers, membranes, extenders, plates, rigs, hull bonus к resists (`resBonus`), stacking penalty (в этих fits не было двух модулей на один тип). Тестовый Drake fit для этого есть в истории сессии. Ручная проверка: Wolf armor EM 97.0 % (DC 0.85 × hardener 0.45 × membrane 0.7827 с penalty), armor HP 2705; Drake shield EM 73.3 %.

**Не учтено (записано в коде):** другие skills, implants, boosters, fleet boosts, heat, T3 subsystems, tactical modes, scripts flex hardeners, переключение RAH во время боя, дополнительный bonus Reinforced Bulkhead у части hulls, hull bonuses к силе modules (например, Damnation, Vulture), rolled values mutated modules. Скан traits: других hull bonuses к damage resists нет (остальные тексты с "resistance" — EWAR resistance и heat). Поэтому числа — оценка "all V, без implants"; для T3 Cruiser и T3 Destroyer показывать пометку.

**Сборка:** `pvp_db.json` теперь embedded в `TheNorns.exe` (`build.ps1`, resource `TheNorns.pvp_db.json`) и загружается только при первом вызове (`PvpDb.Get`). UI для PvP mode ещё нет.

### 6.6 Settings → Modes → PvP (Figma, код)

Сделано 28.11.2026: Figma "The Norn", page Screens, section `10 · PvP mode`, ряд `Settings · PvP tab`. Основа — frame `Settings / Carousel` (тот же hull, header, tabs, keys и lamp rows).

- **Tabs:** шестая вкладка `PvP`. Чтобы 6 вкладок поместились в строку, padding вкладки уменьшен с 7.5 до 5 px. Это меняет и остальные вкладки — проверить в коде.
- **`Settings / PvP · no fit`:** блок YOUR SHIP — многострочное поле для EFT text (подсказка: Fitting → Export → Copy to clipboard), key `Paste`. Блок HUD: lamp `Drones bar` (по умолчанию off), lamp `Fight recap after the fight` (on). Строка: персонаж выбирается при старте PvP mode, одно окно — один log.
- **`Settings / PvP · fit read`:** поле сворачивается в одну строку (`[Wolf, **Wolf] · 24 lines`, keys `Edit`, `Clear`). Ниже: ship, class, race; таблица resists shield / armor / hull × EM / THM / KIN / EXP (цвета damage types как в HUD) и HP — числа как в окне Fitting клиента; EHP и EHP с active ADC; список modules, которые дают tank; строка "Skills at V, no implants. N lines do not change the tank". Блок HUD — ниже, через scroll.
- **`Settings / PvP · fit error`:** поле остаётся открытым с жёлтой рамкой, под ним причина (например, ship не найден). HUD не меняется, пока fit не прочитан.
- В frames HUD подпись `auto · hull base` заменена на `from fit` (решение 6.3).
- **Решение владельца 28.11.2026:** в PvP mode на верху корпуса только логотип (с lamp) и hull keys. Damage display (мини-дисплей 231 / 117) и Power display убраны во всех PvP frames, в том числе в frames Settings PvP tab.

**Решение владельца 28.11.2026 (после pvp1):** отдельной вкладки PvP нет. PvP — третий режим на вкладке Modes: Standard / Competition / PvP. Frames выше нарисованы как вкладка; содержание то же, место другое.

**В коде (28.11.2026, test builds `build\pvp2` – `build\pvp4`):** `native/PvpTab.cs` + третий lamp в `Modes.cs`.
- В Settings снова пять вкладок. Изменения строки вкладок из pvp1 (отступ для шести вкладок) отменены.
- Modes: lamps Standard, Competition, PvP; `config.json` → `app.mode` = `pvp`. Под lamps строка "Your ship — from your fit. Enemies — from the combat log.", ниже настройки PvP (как runner box у Competition).
- Ввод — только вставка: key `Paste`, клик по полю или Ctrl+V, когда открыт Modes с PvP и fit ещё не прочитан. Своего многострочного редактора в UI нет; key `Edit` из Figma не нужен.
- **Решение владельца 28.11.2026 (pvp3):** после чтения fit key `Paste` нет. Остаются поле с именем корабля, иконка `open_in_full` справа в поле (клик показывает весь текст fit, только чтение; второй клик сворачивает; пока текст открыт, иконка в accent). `unfold_more` отклонён: читается как drop-down и key `Clear`. Чтобы вставить другой fit: `Clear`, потом `Paste`.
- Текст без строки `[Ship, Fit name]` не заменяет сохранённый fit: причина показана под полем.
- Fit хранится в `config.json` → `app.pvp_fit`; переключатели — `pvp_drones_bar` (off), `pvp_fight_recap` (on).
- Расчёт идёт в фоне (первая загрузка базы 1,7 MB), числа — `ResistShown`, floor(`Hp`), `EhpShown`.
- 26 новых строк во всех 6 lang files.
- Не сделано: сам PvP HUD. Пока его нет, главный экран в режиме PvP такой же, как в Standard; скрытие Damage / Power display пока не к чему применить.

### 6.7 PvP HUD, первая часть (`native/PvpHud.cs`, test build `build\pvp5`)

**Решения владельца 28.11.2026:**
- Тревога «урон бьёт в мой слабый resist» — только для точно известного типа: drones, smartbombs, Vorton, missiles (если log называет missile). Возможные типы turret (в log нет ammo) горят тускло, без тревоги.
- MY SHIP показывает один слой tank. Игрок выбирает его в Modes → PvP под таблицей resists (`Main tank`); по умолчанию — слой с самым большим EHP. Новый fit сбрасывает выбор.

**Что сделано:**
- Верх корпуса в PvP: только логотип, lamp и keys. Нет Damage display, Power display и точки между ними; DWM preview в PvP не показывается.
- Экран: три блока на месте трёх модулей.
  - **MY SHIP · <ship> · <layer>:** 4 строки EM/THM/KIN/EXP: [тип бьёт меня][мой resist], bar, %. Слабые типы — в пределах 2 пунктов от минимума (нет, если все 4 в пределах 5). Точный тип по слабому → строка красная, кольца мигают (не в Potato). Точные типы только по сильным → рамка и `HOLDS`. `MAX` у самого сильного.
  - **TARGET · <ship>:** цель = последний корабль из исходящих hit lines. SHD/ARM: ширина ячейки = урон, который проходит (100 − resist, hull base). `SHOOT` — слабые типы shield. Подсказка про armor. NPC: «resists unknown». `Wreck of:` → `TARGET DESTROYED` и счёт залпов по wreck.
  - **APPLICATION:** hit quality по оружию за бой (Wrecks → Misses), % хороших попаданий (Wrecks…Hits). Подсказка, если ≥ 35 % glances/grazes или misses (от 2 выстрелов; владелец 28.11.2026, было 5).
  - Compact: MY SHIP + SHOOT + SHD/ARM (frame «Mini»).
- Один log: при выборе режима PvP игрок выбирает персонажа на экране; если log один — он выбран сам.
- Бой: новый бой после 60 s без строк; типы входящего урона — за последние 3 s (владелец 28.11.2026; было 10 s).
- Парсер: строки `Wreck of: <Ship> - <Pilot>[…](… Wreck)` теперь читаются верно (раньше имя wreck резалось на первом ` - `, а weapon был кусок имени).
- База загружается в фоне при старте режима; до загрузки экран пишет «Loading the ship database…».

**Найдено при подготовке рендеров:**
- **Один персонаж не пишет входящие строки вообще.** Подсчёт по всем gamelogs владельца (456 файлов), по персонажу (суффикс файла):

  | Персонаж (суффикс) | Файлов | Строк combat | Входящих от игроков | Входящих от NPC | Исходящих |
  |---|---|---|---|---|---|
  | `1318432470` (Wolf, 28.11) | 54 | 88 302 | **0** | **0** | 86 103 |
  | `2115415957` (Gnosis) | 38 | 28 170 | 44 | 2 847 | 24 142 |
  | `97185055` | 40 | 26 551 | 20 | 2 373 | 23 128 |
  | `2115373142` | 38 | 27 292 | 6 | 3 862 | 22 047 |
  | `2113125287` | 38 | 26 578 | 3 | 1 215 | 24 770 |

  У других персонажей входящие строки есть, у этого — ни одной за все 54 файла, даже от NPC. Значит, это настройка этого клиента или персонажа (фильтр сообщений combat log), а не правило игры. Без входящих строк MY SHIP не видит урон. Владельцу нужно сравнить настройки combat messages этого клиента с клиентом Gnosis.
- **Парсер:** правило `Wreck of:` сверено на всех 190 560 строках попаданий из log владельца: изменились только 8 строк (все `Wreck of:`). Режим Standard не затронут.
- Входящих попаданий drones и missiles нет ни в одном log владельца. Формат строки не проверен; для рендеров «hole hit» и «holds» строки с drone составлены вручную.

**Решение владельца 28.11.2026 (pvp6):** тревогу включают и типы, которые у семейства оружия есть с любым ammo (пересечение по всем совместимым charges в базе): laser EM, hybrid THM + KIN, Entropic THM + EXP, projectile KIN, Vorton EM + KIN. Остальные возможные типы — тускло, без тревоги. Рендеры `pvp6` используют только реальные строки боя: 200mm AutoCannon II врага даёт KIN и включает тревогу на слабом KIN демо-fit.

**Решение владельца 28.11.2026 (pvp8):** в режиме PvP корпус компактный (compact strip и band). Высота корпуса идёт за содержимым HUD: пустого места внизу нет, при новых строках корпус растёт. Settings в режиме PvP: полная высота, compact strip. Live resize в работающем приложении не проверен. Владелец одобрил 28.11.2026.

**Не в первой части:** EWAR pods, neut / cap pressure, logi watch, spool-up, DPS in/out ratio, fight recap, drones bar. Они сделаны во второй части (6.8).

### 6.8 PvP HUD, вторая часть (`PvpHud.cs`, `PvpPods.cs`, test build `build\pvp9`)

**Parser** (`GameLogParser.PvpLine`, тип `PvpEvent`). Новые строки читаются только там, где раньше parser возвращал null. Для режима Standard `DmgEvent` не изменился: новое поле `MissWeapon` (оружие из строки промаха) читает только PvP.

| Строка | Направление |
|---|---|
| `N GJ energy neutralized X - module` | только по цвету: `0xffe57f7f` на меня, `0xff7fffff` мой; без цвета строка не считается |
| `±N GJ energy drained from/to X - module` | `+ from` мой, `- to` на меня |
| `N remote armor/shield repaired/boosted by/to X - module` | `by` на меня, `to` мои |
| `N remote capacitor transmitted by/to X - module` | так же |
| `Warp scramble/disruption attempt from A to B` | `to you!` на меня, `from you` мой; иначе (один член флота на другого) не считается |
| `(notify) M requires N units of charge. The capacitor has only K units.` | мой capacitor пуст; числа в локальном формате (`40,0`) |
| `(notify) All drones returning to drone bay` | счёт drones начинается заново |

Строки combat, которые parser не знает, Tuning → Inspector помечает `CMB?`. Так в поле можно собрать форматы web, ECM, damp, TD, TP. Строк для них нет ни в одном log владельца, поэтому pods для них не сделаны.

**HUD:**
- **EWAR pods** (Figma 10): отдельное layered окно у корпуса, никогда не берёт фокус у EVE. Одна pod на группу (scram, point, neut, nos), ×N = источники за 20 s. Сторону выбирают в Modes → PvP (Left / Top / Right, config `pvp_pods`). Если client squares стоят на той же стороне, pods стоят за ними.
- **DPS** in / out за 5 s и ratio. «The fight goes against you»: 10 s подряд входящий урон не меньше 1,5 × исходящего. Это подсказка: HP сторон неизвестны.
- **CAP:** neut + nos на меня, GJ/s за 10 s, и число источников. Capacitor пуст, если модуль не включился (notify) или если neut на меня взял 25 % номинала или меньше (в log 27.11: 5 и 2 из 50 GJ; falloff даёт больше: 114 из 165).
- **TARGET:** «Target capacitor empty», если мой neut взял 25 % номинала или меньше.
- **REPS:** reps на меня (HP/s, от кого) и мои reps. Reps = 0 значит «layer not touched».
- **SPOOL:** Triglavian, свой и на меня. Bonus = perCycle × (циклов подряд − 1), не больше max; пауза в два цикла сбрасывает счёт.
- **Drones bar** (owner, 28.11.2026): строки YOURS и ENEMY всегда на месте, когда bar включён, и строка для заметки тоже (HUD не прыгает). Сколько drones бьют сейчас: больше всего попаданий в окне 0,6 цикла drone, лучшее за три цикла. Меньше максимума = «×4 of 5»: drone убит или вне range. В log нет строки о гибели drone, поэтому это формула. Когда bar включён, drones не показываются в APPLICATION.
- **Fight recap:** через 20 s без строк, вместо HUD до следующего боя или Close. Dealt, Taken, Hit quality, timeline (первое попадание, scram / point, neut, пустой capacitor, kill), урон по оружию и по врагам.
- **Высота корпуса** не больше рабочей области экрана.
- **TARGET как MY SHIP** (owner, 28.11.2026, `pvp13`): строка на каждый тип урона; левая иконка — урон, который я наношу сейчас (тускло / возможный / точный), правая — тип; затем base resist цели на SHD и ARM. Самый слабый тип каждого слоя — рамка accent и MIN; мой точный тип на самом слабом resist — зелёное кольцо. Mini оставляет короткие полосы SHD / ARM.
- **My ship — опция** (owner, 28.11.2026, test build `pvp11`): lamp `My ship` в Modes → PvP → HUD, по умолчанию on (config `pvp_my_ship`). Off: нет блока MY SHIP, экран начинается со строк DPS / CAP / REPS / SPOOL; в mini — только цель. Строки DPS / CAP / REPS / SPOOL — тоже опция (`pvp12`): lamp `DPS, capacitor, reps, spool`, config `pvp_fight_lines`, по умолчанию on.
- **Клик в режиме PvP** (`pvp10`): в standalone весь корпус отвечал Windows `HTCAPTION`, клик по строке log и по Close в recap начинал перетаскивание. Теперь эти места отвечают `HTCLIENT`; `--selftest-pvplive` проверяет `WM_NCHITTEST`.

**Проверка:**
- Renders из трёх реальных боёв (имена заменены): Sabre 27.11 (`pvp_demo2.log`), small gang 19.11 (`pvp_demo3.log`), Wolf 28.11 (`pvp_demo4.log`).
- `--selftest-pvplive`: настоящий tail на временной папке Gamelogs, два log, выбор log кликом (mouse down + up), строки дописываются частями (одна строка разрезана), высота корпуса идёт за HUD, пауза > 60 s начинает новый бой. Результат: ALL PASS.
- Не проверено: окно pods на живом экране (renders рисуют pods рядом с корпусом), web / ECM / damp / TD / TP.

## 7. Следующие шаги (предложение, не сделано)

1. Собрать **PvP log samples** (web, ECM, damp, TD, TP, bubble; incoming neut, remote armor rep — 5.4; nos, свой capacitor, kill через wreck — 5.5) — владелец или тестовый PvP — и зафиксировать форматы. Без этого A4/A5 и часть A10 — "format unverified".
2. Решить Tier B (clipboard, ESI, zKill) — это изменение README и privacy-обещаний.
3. Таблица ship → race/class/resists/sig/speed из CCP SDE (лицензия CCP для community developers), обновлять с каждым expansion.
4. Скетч UI PvP mode (по правилу проекта: сначала скриншоты/скетч, потом код).

### 6.9 Field test 28.11.2026 (Tholos): EWAR in the log
- Web: no line in the log of the webbed pilot nor of the webbing pilot. Web, ECM, damp, TD, TP are not expected (owner): pods only for scram, point, neut, nos.
- Point / scram: one line at the module start; the pod stays while the same pilot acts on me in the last 20 s.
- Neut / nos pod: xN = modules (pilot + module), not pilots.


### 6.10 MY SHIP = capacitor (pvp22, 28.11.2026)
- Owner: the 4 resist bars told nothing about the fight; replaced by one CAP bar: neut/nos pressure GJ/s vs peak recharge (2.5 x capacity / recharge time, from the fit, skills V).
- A capacitor level model was checked on the owner's Tholos fight 14:09-14:12: at 14:10:32 the client had 48.8 GJ, the model 894 GJ (neuts only) or 403 GJ (booster always on). Own module use and the start level are not in the log: no level is shown. Exact empty only: capempty notify (the level), or a neut that took <= 25 % of the most it took this fight.
- Received damage: one character's log has 0 incoming lines while a hostile hit that character 240 times: that client filters received damage messages.

