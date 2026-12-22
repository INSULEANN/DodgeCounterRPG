using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using DodgeCounter.Meta;
using UnityEngine;

namespace DodgeCounter.Tests
{
    /// <summary>Answers like Supabase and Server/supabase.sql, in memory. Written from their documentation; it does not prove the real server agrees.</summary>
    public sealed class FakeServer : IHttpTransport
    {
        public const string Url = "https://fake.test";

        public class User { public string id, email, password, username = "", classId = "", titleId = "", bannerId = ""; public int level = 1; public bool confirmed; }

        [Serializable] private class Body { public string email, password, code_challenge, refresh_token, auth_code, code_verifier, p_name, p_class, p_title, p_banner; public int p_level, p_metric, p_scope, p_period, p_max; public List<Row> p_scores; }
        [Serializable] private class Row { public int metric, scope, period, value; }
        [Serializable] private class Entry { public int rank, level, value; public string id, username, class_id, title_id, banner_id; public bool is_me; }
        [Serializable] private class Page { public int players; public List<Entry> entries = new List<Entry>(); public Entry me; }

        public readonly List<User> users = new List<User>();
        public readonly List<string> log = new List<string>(), bodies = new List<string>(), opened = new List<string>();
        public bool offline, confirmEmails;
        /// <summary>Answers wait here while set, to test slow connections.</summary>
        public Queue<Action> held;
        public int Refreshes { get; private set; }

        private readonly Dictionary<string, User> access = new Dictionary<string, User>(), refresh = new Dictionary<string, User>();
        private readonly Dictionary<string, (User user, string challenge)> codes = new Dictionary<string, (User, string)>();
        private readonly Dictionary<string, int> scores = new Dictionary<string, int>(); // metric:scope:period:user
        private string lastChallenge;
        private int serial;

        public AccountService Connect(string file, Func<DateTime> clock = null) =>
            new AccountService(new BackendConfig { url = Url, publicKey = "public" }, this, file, opened.Add, clock ?? (() => DateTime.UtcNow));

        public User Add(string email, string password, string username)
        {
            var u = new User { id = "user-" + ++serial, email = email, password = password, username = username, confirmed = true };
            users.Add(u);
            return u;
        }

        public void SetScore(User u, LeaderboardBoard b, int value) => scores[Key((int)b.metric, (int)b.scope, b.period, u)] = value;
        public int Score(User u, LeaderboardBoard b) => scores.TryGetValue(Key((int)b.metric, (int)b.scope, b.period, u), out int v) ? v : 0;
        public void ExpireAccess() => access.Clear();
        public void EndSessions() { access.Clear(); refresh.Clear(); }

        /// <summary>The address the phone opens after a link in an email or the browser.</summary>
        public string LinkFor(User u)
        {
            u.confirmed = true;
            string code = "code-" + ++serial;
            codes[code] = (u, lastChallenge);
            return AccountService.LinkAddress + "?code=" + code;
        }

        private static string Key(int metric, int scope, int period, User u) => metric + ":" + scope + ":" + period + ":" + u.id;

        public void Send(string method, string url, Dictionary<string, string> headers, string json, Action<HttpReply> done)
        {
            var reply = Answer(method, url, headers, json);
            if (held != null) held.Enqueue(() => done(reply));
            else done(reply);
        }

        private HttpReply Answer(string method, string url, Dictionary<string, string> headers, string json)
        {
            if (offline) return new HttpReply();
            string path = url.Substring(Url.Length);
            log.Add(method + " " + path);
            bodies.Add(json ?? "");
            if (headers["apikey"] != "public") return Fail(401, "no_api_key");
            var b = string.IsNullOrEmpty(json) ? new Body() : JsonUtility.FromJson<Body>(json);
            if (!string.IsNullOrEmpty(b.code_challenge)) lastChallenge = b.code_challenge;

            if (path.StartsWith("/auth/v1/signup"))
            {
                if (users.Exists(x => x.email == b.email)) return Fail(422, "user_already_exists");
                var created = Add(b.email, b.password, "");
                created.confirmed = !confirmEmails;
                return confirmEmails ? Ok("{\"id\":\"" + created.id + "\"}") : Token(created);
            }
            if (path == "/auth/v1/token?grant_type=password")
            {
                var found = users.Find(x => x.email == b.email && x.password == b.password);
                return found == null ? Fail(400, "invalid_credentials") : !found.confirmed ? Fail(400, "email_not_confirmed") : Token(found);
            }
            if (path == "/auth/v1/token?grant_type=refresh_token")
            {
                Refreshes++;
                if (!refresh.TryGetValue(b.refresh_token, out var owner)) return Fail(400, "refresh_token_not_found");
                refresh.Remove(b.refresh_token); // works once
                return Token(owner);
            }
            if (path == "/auth/v1/token?grant_type=pkce")
            {
                if (!codes.TryGetValue(b.auth_code, out var c) || c.challenge != Challenge(b.code_verifier)) return Fail(400, "bad_code_verifier");
                codes.Remove(b.auth_code);
                return Token(c.user);
            }
            if (path.StartsWith("/auth/v1/recover")) return Ok("{}");

            headers.TryGetValue("Authorization", out string bearer);
            if (bearer == null || !access.TryGetValue(bearer, out var me)) return Fail(401, "bad_jwt");
            if (path == "/auth/v1/user" && method == "PUT") { me.password = b.password; return Ok("{}"); }
            if (path.StartsWith("/auth/v1/logout")) { access.Remove(bearer); return Ok(""); }
            if (path.StartsWith("/rest/v1/profiles")) return Ok(me.username == "" ? "[]" : "[{\"username\":\"" + me.username + "\"}]");
            if (path == "/rest/v1/rpc/set_username")
            {
                if (users.Exists(x => x != me && string.Equals(x.username, b.p_name, StringComparison.OrdinalIgnoreCase))) return new HttpReply { status = 409, body = "{\"code\":\"23505\",\"message\":\"duplicate key\"}" };
                me.username = b.p_name;
                return Ok("");
            }
            if (path == "/rest/v1/rpc/submit_scores")
            {
                me.classId = b.p_class; me.level = b.p_level; me.titleId = b.p_title; me.bannerId = b.p_banner;
                foreach (var s in b.p_scores)
                {
                    string key = Key(s.metric, s.scope, s.period, me);
                    scores[key] = Math.Max(s.value, scores.TryGetValue(key, out int old) ? old : 0);
                }
                return Ok("");
            }
            if (path == "/rest/v1/rpc/leaderboard") return Ok(JsonUtility.ToJson(Board(b, me)));
            if (path == "/rest/v1/rpc/delete_account") { users.Remove(me); access.Remove(bearer); return Ok(""); }
            return Fail(404, "not_found");
        }

        private Page Board(Body b, User me)
        {
            var page = new Page();
            foreach (var u in users)
                if (u.username != "" && scores.TryGetValue(Key(b.p_metric, b.p_scope, b.p_period, u), out int value))
                    page.entries.Add(new Entry { id = u.id, username = u.username, class_id = u.classId, level = u.level, title_id = u.titleId, banner_id = u.bannerId, value = value, is_me = u == me });
            page.entries.Sort((x, y) => y.value.CompareTo(x.value));
            foreach (var e in page.entries) e.rank = page.entries.FindIndex(x => x.value == e.value) + 1;
            page.players = page.entries.Count;
            page.me = page.entries.Find(e => e.is_me);
            if (page.entries.Count > b.p_max) page.entries.RemoveRange(b.p_max, page.entries.Count - b.p_max);
            return page;
        }

        private HttpReply Token(User u)
        {
            string a = "access-" + ++serial, r = "refresh-" + serial;
            access["Bearer " + a] = u;
            refresh[r] = u;
            return Ok("{\"access_token\":\"" + a + "\",\"refresh_token\":\"" + r + "\",\"expires_in\":3600,\"user\":{\"id\":\"" + u.id + "\"}}");
        }

        private static string Challenge(string verifier)
        {
            using (var sha = SHA256.Create())
                return Convert.ToBase64String(sha.ComputeHash(Encoding.ASCII.GetBytes(verifier))).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        }

        private static HttpReply Ok(string body) => new HttpReply { status = 200, body = body };
        private static HttpReply Fail(int status, string code) => new HttpReply { status = status, body = "{\"code\":" + status + ",\"error_code\":\"" + code + "\",\"msg\":\"x\"}" };
    }
}
