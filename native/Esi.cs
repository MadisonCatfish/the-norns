// Esi.cs - EVE SSO login and ESI reads for the PvP raw damage (owner, 28.11.2026: real skills and implants instead of
// all V). Settings -> Modes -> PvP "Skills" logs a character in: the browser opens the EVE login page; EVE sends the
// browser back to http://localhost:47821/callback (the app's registered callback, exactly) where this app listens for
// that one request. OAuth 2.0 code flow with PKCE: no secret key in the app (the client ID is not a secret).
// Scopes: esi-skills.read_skills.v1, esi-clones.read_implants.v1 - read only. Per character the refresh token is kept in
// %LOCALAPPDATA%\The Norns\esi_pilots.json, encrypted with Windows DPAPI (this Windows user only); EVE gives a new
// refresh token on each refresh, and the new one is kept. Skills (active level: an Alpha clone's cap counts) and the
// active clone's implants are read at the start and then every hour. The PvP engine (PvpDamage) takes a log's pilot by
// the log's Listener name; a pilot not logged in: all skills at V, no implants.
// Kills (owner, 29.11.2026): the fight recap's "Target destroyed" comes ONLY from an EVE killmail (scope
// esi-killmails.read_killmails.v1), never from the log. After a fight the recap asks KillsFor; it reads the pilot's
// recent killmails at most once a minute for 15 min (ESI keeps that list up to 5 min old, so a kill comes late).
// A token from before this scope has no kills: the pilot must log in again (the JWT "scp" claim says it).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace TheNorns
{
    static class Esi
    {
        public const string ClientId = "55b890ac0faf44698220a9fe693baae3";
        public const int Port = 47821;
        public static readonly string Callback = "http://localhost:" + Port + "/callback";
        const string KillScope = "esi-killmails.read_killmails.v1";
        const string Scopes = "esi-skills.read_skills.v1 esi-clones.read_implants.v1 " + KillScope;
        // Tuning, page EVE login (owner, 29.11.2026)
        public static double KillWatchMin { get { return Tune.EsiKillWatchMin.V; } }   // after a fight's last line: read the killmails this long
        static double KillReadS { get { return Tune.EsiKillReadS.V; } }
        const string Sso = "https://login.eveonline.com/v2/oauth/";
        const string Api = "https://esi.evetech.net/latest/";
        static double RefreshMinutes { get { return Tune.EsiSkillsMin.V; } }

        public sealed class Pilot
        {
            public long Id;
            public string Name;
            public string Refresh;        // in memory only; on disk DPAPI-encrypted
            public PilotSkills Skills;    // null: not read yet
            public DateTime Updated;      // UTC of the last good read
            public string Error;          // the last read's error, null when good
            public bool Busy;
            public bool? Kills;           // the token has the killmails scope; null: not known yet (an old file)
            public List<Kill> KillList = new List<Kill>();   // the recent killmails, newest first
            public DateTime KillsRead;    // UTC of the last killmails read (or try)
            public string KillError;
            public bool KillsBusy;
            internal readonly object GrantLock = new object();   // one refresh grant at a time (code review 1.8.1, B5)
        }

        // one killmail: who died, in what, when (UTC)
        public sealed class Kill
        {
            public long Id;
            public DateTime T;
            public long VictimId; public string Victim;   // Victim null: no character (a structure), or the name not read
            public int ShipType;
            public bool Mine;                              // the pilot is the victim (a loss), not an attacker
            public double MyDamage;                        // the pilot's damage on the victim, as the killmail says
            public bool FinalBlow;                         // the pilot dealt the final blow
            public int Attackers;                          // all on the killmail
        }
        public enum KillState { Unknown, NoScope, Checking, Found, None }

        static readonly object sync = new object();
        static List<Pilot> pilots;
        public static event Action Changed;   // a pilot added, read or removed (any thread)
        public static string LoginState;      // null, "wait" (the browser is open), or an error text
        static TcpListener listener, listener6;   // 127.0.0.1 and ::1 only (code review 1.8.1, B3: never every interface)
        static string FilePath { get { return Path.Combine(AppInfo.DataDir, "esi_pilots.json"); } }
        static bool offline;
        public static bool Offline { get { return offline || DpsForm.SelfTesting; } set { offline = value; } }   // the self-test: no network, no file
        public static bool FileOnly;   // --pvp-replay: the characters' saved skills from the file, read only (still no network, no save)

        public static List<Pilot> Pilots { get { lock (sync) { Load(); return pilots.ToList(); } } }

        // the skills of a log's pilot (by the character's name), null: not logged in or not read yet
        public static PilotSkills SkillsFor(string pilotName)
        {
            if (string.IsNullOrEmpty(pilotName)) return null;
            lock (sync)
            {
                Load();
                var p = pilots.FirstOrDefault(x => string.Equals(x.Name, pilotName, StringComparison.OrdinalIgnoreCase));
                if (p == null) return null;
                if (!p.Busy && !Offline && (DateTime.UtcNow - p.Updated).TotalMinutes >= RefreshMinutes && (p.Error == null || (DateTime.UtcNow - p.Updated).TotalMinutes >= RefreshMinutes + 5))
                    StartRead(p);
                return p.Skills;
            }
        }
        // the kills of a fight: a pilot's killmails between from and to (UTC, its first and last line), its own losses
        // too (Kill.Mine; owner, 29.11.2026). Unknown: the pilot is not logged in; NoScope: its token has no killmails (log in again); Checking: still in
        // the 15 min after the fight, or no read since it; None: read after the fight, no kill in it
        public static KillState KillsFor(string pilotName, DateTime from, DateTime to, DateTime now, out List<Kill> kills)
        {
            kills = new List<Kill>();
            if (string.IsNullOrEmpty(pilotName)) return KillState.Unknown;
            Pilot p;
            lock (sync)
            {
                Load();
                p = pilots.FirstOrDefault(x => string.Equals(x.Name, pilotName, StringComparison.OrdinalIgnoreCase));
                if (p == null || (p.Refresh == null && !Offline)) return KillState.Unknown;
                if (p.Kills == false) return KillState.NoScope;
                kills = p.KillList.Where(k => k.T >= from.AddSeconds(-10) && k.T <= to.AddSeconds(30)).OrderBy(k => k.T).ToList();
            }
            bool watching = (now - to).TotalMinutes < KillWatchMin, readSince = p.KillsRead > to;
            if (!p.KillsBusy && !Offline && (watching || !readSince) && (DateTime.UtcNow - p.KillsRead).TotalSeconds >= KillReadS)
                StartKills(p);
            if (kills.Count > 0) return KillState.Found;
            return watching || !readSince ? KillState.Checking : KillState.None;
        }

        public static void Demo(Pilot p) { lock (sync) { pilots = pilots ?? new List<Pilot>(); pilots.RemoveAll(x => x.Name == p.Name); pilots.Add(p); } }   // selftest

        // ---- the login: the browser, then one request on the callback port ----
        public static void Login()
        {
            if (LoginState == "wait") return;
            string verifier = B64(RandomBytes(32)), state = B64(RandomBytes(16));
            string challenge;
            using (var sha = SHA256.Create()) challenge = B64(sha.ComputeHash(Encoding.ASCII.GetBytes(verifier)));
            try
            {
                StopListener();
                // the callback is http://localhost: the browser may use 127.0.0.1 or ::1, so both loopbacks, nothing else
                listener = new TcpListener(IPAddress.Loopback, Port);
                listener.Start();
                try { listener6 = new TcpListener(IPAddress.IPv6Loopback, Port); listener6.Start(); } catch { listener6 = null; }   // IPv6 off: 127.0.0.1 only
            }
            catch (Exception ex) { LoginState = L.F("Port {0} is in use: {1}", Port, ex.Message); Fire(); return; }
            LoginState = "wait"; Fire();
            var url = Sso + "authorize?response_type=code&redirect_uri=" + Uri.EscapeDataString(Callback) + "&client_id=" + ClientId +
                      "&scope=" + Uri.EscapeDataString(Scopes) + "&code_challenge=" + challenge + "&code_challenge_method=S256&state=" + state;
            try { Process.Start(url); } catch (Exception ex) { LoginState = ex.Message; StopListener(); Fire(); return; }
            TcpListener lis = listener, lis6 = listener6;
            new Thread(() => Wait(lis, lis6, verifier, state)) { IsBackground = true, Name = "EVE login" }.Start();
        }
        public static void CancelLogin() { StopListener(); LoginState = null; Fire(); }
        static void StopListener()
        {
            try { if (listener != null) listener.Stop(); } catch { }
            try { if (listener6 != null) listener6.Stop(); } catch { }
            listener = null; listener6 = null;
        }

        static void Wait(TcpListener lis, TcpListener lis6, string verifier, string state)
        {
            string err = null;
            try
            {
                var deadline = DateTime.UtcNow.AddMinutes(5);
                while (true)
                {
                    if (DateTime.UtcNow > deadline) { err = L.T("The login took too long. Try again."); break; }
                    if (listener != lis) return;
                    var from = lis.Pending() ? lis : lis6 != null && lis6.Pending() ? lis6 : null;
                    if (from == null) { Thread.Sleep(100); continue; }
                    // one bad request (another program, a stale tab, a wrong state) must not end the login: answer it, wait on
                    try
                    {
                    using (var client = from.AcceptTcpClient())
                    using (var ns = client.GetStream())
                    {
                        var peer = client.Client.RemoteEndPoint as IPEndPoint;
                        if (peer == null || !IPAddress.IsLoopback(peer.Address)) continue;
                        ns.ReadTimeout = 5000;
                        var buf = new byte[8192]; int n = ns.Read(buf, 0, buf.Length);
                        var first = Encoding.ASCII.GetString(buf, 0, Math.Max(0, n)).Split('\n')[0];
                        var parts = first.Split(' ');
                        string path = parts.Length > 1 ? parts[1] : "";
                        if (path != "/callback" && !path.StartsWith("/callback?", StringComparison.Ordinal)) { Reply(ns, 404, "Not found."); continue; }   // the favicon and the like
                        var q = Query(path);
                        string code, st;
                        q.TryGetValue("code", out code); q.TryGetValue("state", out st);
                        if (st != state) { Reply(ns, 400, "The Norns: this is not the login that was started."); continue; }
                        if (string.IsNullOrEmpty(code))   // EVE's own answer without a code: the player said no, or EVE refused
                        {
                            Reply(ns, 400, "The Norns: the login did not complete. Close this tab and try again.");
                            err = L.T("The login did not complete."); break;
                        }
                        try { Reply(ns, 200, "The Norns: login complete. You can close this tab."); } catch (IOException) { }   // the tab closed: the code is still good
                        var tok = Post("token", "grant_type=authorization_code&code=" + Uri.EscapeDataString(code) + "&client_id=" + ClientId + "&code_verifier=" + verifier);
                        var p = FromToken(tok);
                        lock (sync)
                        {
                            Load();
                            pilots.RemoveAll(x => x.Id == p.Id);
                            pilots.Add(p);
                            Save();
                        }
                        Read(p, Convert.ToString(tok["access_token"]));
                        break;
                    }
                    }
                    catch (IOException) { continue; }            // a connection that stalled or closed: the next one
                    catch (SocketException) { continue; }
                    catch (ArgumentException) { continue; }      // a bad escape in the query
                    catch (UriFormatException) { continue; }
                }
            }
            catch (Exception ex) { err = ex.Message; }
            if (listener == lis) StopListener();
            LoginState = err; Fire();
        }

        static void Reply(Stream ns, int code, string text)
        {
            var body = Encoding.UTF8.GetBytes("<!DOCTYPE html><html><head><meta charset=\"utf-8\"><title>The Norns</title></head><body style=\"background:#111;color:#ddd;font:16px sans-serif;padding:40px\">" + WebUtilityEncode(text) + "</body></html>");
            var head = Encoding.ASCII.GetBytes("HTTP/1.1 " + code + (code == 200 ? " OK" : code == 404 ? " Not Found" : " Bad Request") + "\r\nContent-Type: text/html; charset=utf-8\r\nContent-Length: " + body.Length + "\r\nConnection: close\r\n\r\n");
            ns.Write(head, 0, head.Length); ns.Write(body, 0, body.Length); ns.Flush();
        }
        static string WebUtilityEncode(string s) { return WebUtility.HtmlEncode(s); }
        static Dictionary<string, string> Query(string path)
        {
            var r = new Dictionary<string, string>();
            int i = path.IndexOf('?');
            if (i < 0) return r;
            foreach (var kv in path.Substring(i + 1).Split('&'))
            {
                int e = kv.IndexOf('=');
                if (e > 0) r[Uri.UnescapeDataString(kv.Substring(0, e))] = Uri.UnescapeDataString(kv.Substring(e + 1).Replace('+', ' '));
            }
            return r;
        }

        // the character from the access token (a JWT): sub "CHARACTER:EVE:<id>", name
        static Pilot FromToken(Dictionary<string, object> tok)
        {
            var jwt = Convert.ToString(tok["access_token"]).Split('.');
            var payload = jwt[1].Replace('-', '+').Replace('_', '/');
            payload += new string('=', (4 - payload.Length % 4) % 4);
            var claims = new JavaScriptSerializer().DeserializeObject(Encoding.UTF8.GetString(Convert.FromBase64String(payload))) as Dictionary<string, object>;
            var sub = Convert.ToString(claims["sub"]);
            return new Pilot { Id = long.Parse(sub.Substring(sub.LastIndexOf(':') + 1), CultureInfo.InvariantCulture), Name = Convert.ToString(claims["name"]), Refresh = Convert.ToString(tok["refresh_token"]), Kills = HasScope(claims, KillScope) };
        }
        static Dictionary<string, object> Claims(Dictionary<string, object> tok)
        {
            var jwt = Convert.ToString(tok["access_token"]).Split('.');
            var payload = jwt[1].Replace('-', '+').Replace('_', '/');
            payload += new string('=', (4 - payload.Length % 4) % 4);
            return new JavaScriptSerializer().DeserializeObject(Encoding.UTF8.GetString(Convert.FromBase64String(payload))) as Dictionary<string, object>;
        }
        // "scp": one scope as a string, or an array of them
        static bool HasScope(Dictionary<string, object> claims, string scope)
        {
            object v;
            if (claims == null || !claims.TryGetValue("scp", out v) || v == null) return false;
            var arr = v as object[];
            return arr != null ? arr.Any(x => Convert.ToString(x) == scope) : Convert.ToString(v) == scope;
        }

        // ---- reads ----
        public static void RefreshAll() { foreach (var p in Pilots) StartRead(p); }
        static void StartRead(Pilot p)
        {
            if (p.Busy || Offline || p.Refresh == null) return;
            p.Busy = true;
            new Thread(() =>
            {
                try
                {
                    var tok = Grant(p);
                    try { p.Kills = HasScope(Claims(tok), KillScope); } catch { }
                    Read(p, Convert.ToString(tok["access_token"]));
                }
                catch (Exception ex)
                {
                    // EVE refused the token (revoked, or the app's access removed): the pilot must log in again
                    if (p.Refresh == null) p.Error = L.T("Log in again.");   // Grant cleared the token EVE refused
                    else p.Error = ex.Message;
                    p.Busy = false; Fire();
                }
            }) { IsBackground = true, Name = "ESI read" }.Start();
        }
        // the skills read and the killmails read run on their own threads: EVE rotates the refresh token on each grant,
        // so two grants at once would spend the same token twice and the loser would wipe the winner's new one
        static Dictionary<string, object> Grant(Pilot p)
        {
            lock (p.GrantLock)
            {
                string sent = p.Refresh;
                if (sent == null) throw new InvalidOperationException(L.T("Log in again."));
                try
                {
                    var tok = Post("token", "grant_type=refresh_token&refresh_token=" + Uri.EscapeDataString(sent) + "&client_id=" + ClientId);
                    if (tok.ContainsKey("refresh_token")) { p.Refresh = Convert.ToString(tok["refresh_token"]); lock (sync) Save(); }   // EVE rotates it
                    return tok;
                }
                catch (Exception ex)
                {
                    // EVE refused this token (revoked, or the app's access removed): the pilot must log in again;
                    // but only if no newer token came in meanwhile (a login again, the other read)
                    if (ex.Message.Contains("invalid_grant") && p.Refresh == sent) { p.Refresh = null; lock (sync) Save(); }
                    throw;
                }
            }
        }
        static void Read(Pilot p, string access)
        {
            try
            {
                p.Busy = true;
                var sk = Get("characters/" + p.Id + "/skills/", access) as Dictionary<string, object>;
                var levels = new Dictionary<int, int>();
                foreach (var o in (sk["skills"] as object[]) ?? new object[0])
                {
                    var s = o as Dictionary<string, object>;
                    levels[Convert.ToInt32(s["skill_id"])] = Convert.ToInt32(s["active_skill_level"]);
                }
                var imp = Get("characters/" + p.Id + "/implants/", access) as object[];
                p.Skills = new PilotSkills { Levels = levels, Implants = (imp ?? new object[0]).Select(x => Convert.ToInt32(x)).ToList() };
                p.Updated = DateTime.UtcNow; p.Error = null;
                lock (sync) Save();
            }
            catch (Exception ex) { p.Error = ex.Message; }
            p.Busy = false;
            Fire();
        }

        // the recent killmails: the list needs the token, each killmail (by id and hash) does not and never changes
        static void StartKills(Pilot p)
        {
            if (p.Refresh == null) return;
            p.KillsBusy = true;
            new Thread(() =>
            {
                try
                {
                    var tok = Grant(p);
                    p.Kills = HasScope(Claims(tok), KillScope);
                    if (p.Kills == true)
                    {
                        var list = (Get("characters/" + p.Id + "/killmails/recent/", Convert.ToString(tok["access_token"])) as object[]) ?? new object[0];
                        HashSet<long> known; lock (sync) known = new HashSet<long>(p.KillList.Select(k => k.Id));
                        var fresh = new List<Kill>();
                        foreach (var o in list.Take(50))
                        {
                            var d = o as Dictionary<string, object>;
                            long id = Convert.ToInt64(d["killmail_id"]);
                            if (known.Contains(id)) continue;
                            var km = Get("killmails/" + id + "/" + Convert.ToString(d["killmail_hash"]) + "/", null) as Dictionary<string, object>;
                            var v = km["victim"] as Dictionary<string, object>;
                            var k = new Kill
                            {
                                Id = id,
                                T = DateTime.Parse(Convert.ToString(km["killmail_time"]), CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal),
                                VictimId = v.ContainsKey("character_id") ? Convert.ToInt64(v["character_id"]) : 0,
                                ShipType = Convert.ToInt32(v["ship_type_id"]),
                            };
                            k.Mine = k.VictimId == p.Id;
                            var atk = (km.ContainsKey("attackers") ? km["attackers"] as object[] : null) ?? new object[0];
                            k.Attackers = atk.Length;
                            foreach (var ao in atk)
                            {
                                var a = ao as Dictionary<string, object>;
                                if (a == null || !a.ContainsKey("character_id") || Convert.ToInt64(a["character_id"]) != p.Id) continue;
                                k.MyDamage = a.ContainsKey("damage_done") ? Convert.ToDouble(a["damage_done"], CultureInfo.InvariantCulture) : 0;
                                k.FinalBlow = a.ContainsKey("final_blow") && Convert.ToBoolean(a["final_blow"]);
                            }
                            fresh.Add(k);
                        }
                        // the victims' names: one public call for all of them
                        var ids = fresh.Where(k => k.VictimId != 0).Select(k => k.VictimId).Distinct().ToList();
                        if (ids.Count > 0)
                        {
                            var names = PostJson("universe/names/", "[" + string.Join(",", ids) + "]") as object[];
                            foreach (var o in names ?? new object[0])
                            {
                                var d = o as Dictionary<string, object>;
                                long id = Convert.ToInt64(d["id"]); string n = Convert.ToString(d["name"]);
                                foreach (var k in fresh.Where(x => x.VictimId == id)) k.Victim = n;
                            }
                        }
                        lock (sync) p.KillList = fresh.Concat(p.KillList).OrderByDescending(k => k.T).Take(100).ToList();
                        p.KillError = null;
                    }
                    lock (sync) Save();
                }
                catch (Exception ex)
                {
                    if (p.Refresh == null) p.Error = L.T("Log in again.");   // Grant cleared the token EVE refused
                    else if (ex.Message.StartsWith("HTTP 403")) p.Kills = false;
                    else p.KillError = ex.Message;
                }
                p.KillsRead = DateTime.UtcNow;   // a good read, or the next try in a minute
                p.KillsBusy = false; Fire();
            }) { IsBackground = true, Name = "ESI kills" }.Start();
        }

        public static void Remove(long id)
        {
            lock (sync) { Load(); pilots.RemoveAll(x => x.Id == id); Save(); }
            Fire();
        }

        static Dictionary<string, object> Post(string what, string form)
        {
            var req = Request(Sso + what);
            req.Method = "POST";
            req.ContentType = "application/x-www-form-urlencoded";
            var b = Encoding.ASCII.GetBytes(form);
            using (var s = req.GetRequestStream()) s.Write(b, 0, b.Length);
            return new JavaScriptSerializer().DeserializeObject(Response(req)) as Dictionary<string, object>;
        }
        static object Get(string path, string access)
        {
            var req = Request(Api + path + "?datasource=tranquility");
            if (access != null) req.Headers["Authorization"] = "Bearer " + access;
            return new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.DeserializeObject(Response(req));
        }
        static object PostJson(string path, string json)
        {
            var req = Request(Api + path + "?datasource=tranquility");
            req.Method = "POST";
            req.ContentType = "application/json";
            var b = Encoding.UTF8.GetBytes(json);
            using (var s = req.GetRequestStream()) s.Write(b, 0, b.Length);
            return new JavaScriptSerializer().DeserializeObject(Response(req));
        }
        static HttpWebRequest Request(string url)
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            var req = (HttpWebRequest)WebRequest.Create(url);
            req.UserAgent = AppInfo.Name + "/" + AppInfo.Version + " (+https://the-norns.com)";   // the app only: no personal data
            req.Timeout = 20000; req.ReadWriteTimeout = 20000;
            return req;
        }
        static string Response(HttpWebRequest req)
        {
            try { using (var r = (HttpWebResponse)req.GetResponse()) using (var sr = new StreamReader(r.GetResponseStream())) return sr.ReadToEnd(); }
            catch (WebException ex)
            {
                var r = ex.Response as HttpWebResponse;
                if (r == null) throw;
                string body; using (var sr = new StreamReader(r.GetResponseStream())) body = sr.ReadToEnd();
                throw new Exception("HTTP " + (int)r.StatusCode + (body.Length > 0 ? ": " + (body.Length > 160 ? body.Substring(0, 160) : body) : ""));
            }
        }

        // ---- the file: id, name, the DPAPI-encrypted refresh token, the last skills and implants ----
        static void Load()
        {
            if (pilots != null) return;
            pilots = new List<Pilot>();
            if (Offline && !FileOnly) return;
            try
            {
                if (!File.Exists(FilePath)) return;
                var arr = new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.DeserializeObject(File.ReadAllText(FilePath)) as object[];
                foreach (var o in arr ?? new object[0])
                {
                    var d = o as Dictionary<string, object>;
                    if (d == null) continue;
                    var p = new Pilot { Id = Convert.ToInt64(d["id"]), Name = Convert.ToString(d["name"]) };
                    try { p.Refresh = Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(Convert.ToString(d["token"])), Entropy, DataProtectionScope.CurrentUser)); }
                    catch { p.Error = "token"; }
                    if (d.ContainsKey("levels"))
                    {
                        var lv = new Dictionary<int, int>();
                        foreach (var kv in (d["levels"] as Dictionary<string, object>) ?? new Dictionary<string, object>()) lv[int.Parse(kv.Key, CultureInfo.InvariantCulture)] = Convert.ToInt32(kv.Value);
                        p.Skills = new PilotSkills { Levels = lv, Implants = ((d["implants"] as object[]) ?? new object[0]).Select(x => Convert.ToInt32(x)).ToList() };
                    }
                    if (d.ContainsKey("kills")) p.Kills = Convert.ToBoolean(d["kills"]);
                    if (d.ContainsKey("updated")) p.Updated = DateTime.Parse(Convert.ToString(d["updated"]), CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal);
                    if (p.Error == "token") { p.Error = L.T("Log in again."); p.Refresh = null; }
                    pilots.Add(p);
                }
            }
            catch { }
        }
        static void Save()
        {
            if (Offline) return;
            try
            {
                var arr = pilots.Select(p =>
                {
                    var d = new Dictionary<string, object> { { "id", p.Id }, { "name", p.Name } };
                    if (p.Kills != null) d["kills"] = p.Kills.Value;
                    if (p.Refresh != null) d["token"] = Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(p.Refresh), Entropy, DataProtectionScope.CurrentUser));
                    if (p.Skills != null && p.Skills.Levels != null)
                    {
                        d["levels"] = p.Skills.Levels.ToDictionary(kv => kv.Key.ToString(CultureInfo.InvariantCulture), kv => (object)kv.Value);
                        d["implants"] = p.Skills.Implants.ToArray();
                        d["updated"] = p.Updated.ToString("o", CultureInfo.InvariantCulture);
                    }
                    return d;
                }).ToArray();
                Directory.CreateDirectory(AppInfo.DataDir);
                var tmp = FilePath + ".tmp";
                File.WriteAllText(tmp, new JavaScriptSerializer().Serialize(arr));
                if (File.Exists(FilePath)) File.Replace(tmp, FilePath, null); else File.Move(tmp, FilePath);
            }
            catch { }
        }
        static readonly byte[] Entropy = Encoding.ASCII.GetBytes("TheNorns.esi.v1");

        static byte[] RandomBytes(int n) { var b = new byte[n]; using (var r = RandomNumberGenerator.Create()) r.GetBytes(b); return b; }
        static string B64(byte[] b) { return Convert.ToBase64String(b).TrimEnd('=').Replace('+', '-').Replace('/', '_'); }
        static void Fire() { var h = Changed; if (h != null) try { h(); } catch { } }
    }
}
