# EVE SSO application for The Norns (ESI: skills, implants, killmails)

Where: https://developers.eveonline.com → log in with the EVE account → Applications → Create new application.
The owner does the registration and accepts the Developer License Agreement. Claude does not do it.

## Form fields (copy these values)

**Name**
```
The Norns
```

**Description**
```
The Norns is a free desktop overlay for EVE Online (Windows). It reads the local game logs to show combat
information. With EVE SSO, it reads the character's skills and active implants to calculate the raw damage
of the character's own fit (the PvP HUD's "Applied" value and target resist estimate). All data stays on
the user's PC. No server, no data sharing. Website: https://the-norns.com
```

**Connection type**
```
Authentication & API Access
```

**Permissions (scopes)** — move these to the "Requested Scopes" list:

| Scope | Why | Required |
|---|---|---|
| `esi-skills.read_skills.v1` | Real skill levels instead of "all V" | Yes |
| `esi-clones.read_implants.v1` | Damage and rate of fire implants of the active clone | Yes |
| `esi-killmails.read_killmails.v1` | The fight recap's kill: only a killmail says a ship was destroyed (added 29.11.2026) | Yes |
| `esi-fittings.read_fittings.v1` | Pick a saved fitting instead of pasting it | No (later) |

Do not add other scopes. Each extra scope makes the login page ask for more access.
You can add a scope later, but then each character must log in again.

**Callback URL**
```
http://localhost:47821/callback
```
The app opens a small listener on this port only during the login, then closes it.
This is the loopback flow for desktop apps (RFC 8252). EVEMon uses the same method.

Alternative (no port): a custom scheme `eveauth-thenorns://callback`. It needs a Windows URL protocol in the
registry, set by the installer. More work. Use it only if the port method gives problems.

## After you create the application

1. Open the application page and copy the **Client ID**.
2. Put the Client ID in native/Esi.cs (ClientId). It is not a secret: the PKCE flow does not use the Secret Key.
3. **Do not send the Secret Key.** It is not used, and it must stay private.

## How the app will use it (for reference)

- Flow: OAuth 2.0 authorization code with PKCE (`code_challenge_method=S256`). No Secret Key in the app.
- Endpoints: `https://login.eveonline.com/v2/oauth/authorize`, `https://login.eveonline.com/v2/oauth/token`.
- ESI: `GET /characters/{id}/skills/`, `GET /characters/{id}/implants/` on `https://esi.evetech.net/latest/`.
- Kills: `GET /characters/{id}/killmails/recent/`, then `GET /killmails/{id}/{hash}/` and `POST /universe/names/`
  (public). Read once a minute for 15 min after a fight; ESI keeps the list up to 5 min old.
- Tokens: the refresh token is kept on the PC in a file encrypted with Windows DPAPI (the current user only).
- Refresh: skills and implants at the app start, then once per hour. If ESI does not answer, the last saved
  data are used, else all skills at V.
- One login per character (the owner has 3). The app matches the character to the log's "Listener".
- Not available from ESI: boosters and heat. The calculation still ignores them.
