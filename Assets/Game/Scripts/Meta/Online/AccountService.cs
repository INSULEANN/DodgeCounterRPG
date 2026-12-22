using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace DodgeCounter.Meta
{
    public enum AccountState { NotConfigured, LoggedOut, NeedsUsername, LoggedIn }
    public enum AccountLink { SignUp, Provider, Recover }

    /// <summary>
    /// Accounts through Supabase Auth: email, Google, Apple, password reset, username, deletion.
    /// Callbacks receive an error to show the player, or "" when it worked. Passwords are sent once over https and never
    /// kept or logged. Emails and browser log-ins come back through a rune://auth link, protected with PKCE: the code in
    /// the link is useless without the secret this phone kept.
    /// </summary>
    public sealed class AccountService
    {
        public const string LinkAddress = "rune://auth";
        public const int MinPassword = 8, MinName = 3, MaxName = 20;

        [Serializable]
        private class Session
        {
            public string accessToken = "", refreshToken = "", userId = "", username = "";
            public long expiresAt;
            /// <summary>Secret of the link that is still to come back, and what it was for.</summary>
            public string verifier = "";
            public AccountLink pending;
        }

        [Serializable] private class Credentials { public string email, password, code_challenge, code_challenge_method; }
        [Serializable] private class RecoverBody { public string email, code_challenge, code_challenge_method; }
        [Serializable] private class RefreshBody { public string refresh_token; }
        [Serializable] private class CodeBody { public string auth_code, code_verifier; }
        [Serializable] private class PasswordBody { public string password; }
        [Serializable] private class NameBody { public string p_name; }
        [Serializable] private class UserReply { public string id; }
        [Serializable] private class TokenReply { public string access_token, refresh_token; public long expires_in; public UserReply user; }
        [Serializable] private class ProfileRow { public string username; }
        [Serializable] private class ProfileRows { public List<ProfileRow> rows; }
        [Serializable] private class ErrorReply { public string error_code, code, msg, message, error_description; }

        private readonly BackendConfig config;
        private readonly IHttpTransport http;
        private readonly string file;
        private readonly Action<string> openUrl;
        private readonly Func<DateTime> utcNow;
        private Session session;
        private List<Action<bool>> refreshing;

        /// <summary>Logged in, out, or renamed.</summary>
        public event Action Changed;
        /// <summary>A link from an email or the browser was handled. The text is an error, or empty.</summary>
        public event Action<AccountLink, string> LinkOpened;

        public AccountService(BackendConfig config, IHttpTransport http, string sessionFile, Action<string> openUrl, Func<DateTime> utcNow)
        {
            this.config = config;
            this.http = http;
            this.openUrl = openUrl;
            this.utcNow = utcNow;
            file = sessionFile;
            session = config.IsValid ? Read() : new Session();
        }

        public static AccountService CreateDefault() => new AccountService(BackendConfig.Load(), new UnityHttpTransport(),
            Path.Combine(Application.persistentDataPath, "account.json"), Application.OpenURL, () => DateTime.UtcNow);

        public AccountState State => !config.IsValid ? AccountState.NotConfigured : session.accessToken == "" ? AccountState.LoggedOut
            : session.username == "" ? AccountState.NeedsUsername : AccountState.LoggedIn;

        public string UserId => session.userId;
        public string Username => session.username;

        // ---------------- Log in ----------------

        public void LogIn(string email, string password, Action<string> done) =>
            Auth("POST", "token?grant_type=password", JsonUtility.ToJson(new Credentials { email = Trim(email), password = password }), r => Begin(r, done));

        /// <summary>needsEmail: the account opens once the link in the email is tapped.</summary>
        public void SignUp(string email, string password, Action<string, bool> done)
        {
            if (password == null || password.Length < MinPassword) { done("Use at least " + MinPassword + " characters for the password.", false); return; }
            string challenge = NewLink(AccountLink.SignUp);
            var body = new Credentials { email = Trim(email), password = password, code_challenge = challenge, code_challenge_method = "s256" };
            Auth("POST", "signup?redirect_to=" + Uri.EscapeDataString(LinkAddress), JsonUtility.ToJson(body), r =>
            {
                if (!r.Ok) { done(Error(r), false); return; }
                var token = Parse<TokenReply>(r.body);
                if (token == null || string.IsNullOrEmpty(token.access_token)) done("", true);
                else Begin(r, e => done(e, false));
            });
        }

        /// <summary>provider: "google" or "apple". The browser returns through HandleLink.</summary>
        public void LogInWith(string provider)
        {
            if (State == AccountState.NotConfigured) return;
            string challenge = NewLink(AccountLink.Provider);
            openUrl(config.url + "/auth/v1/authorize?provider=" + Uri.EscapeDataString(provider) + "&redirect_to=" + Uri.EscapeDataString(LinkAddress) +
                "&code_challenge=" + challenge + "&code_challenge_method=s256");
        }

        public void SendReset(string email, Action<string> done)
        {
            string challenge = NewLink(AccountLink.Recover);
            Auth("POST", "recover?redirect_to=" + Uri.EscapeDataString(LinkAddress),
                JsonUtility.ToJson(new RecoverBody { email = Trim(email), code_challenge = challenge, code_challenge_method = "s256" }), r => done(r.Ok ? "" : Error(r)));
        }

        /// <summary>Works after a reset link was opened, or while logged in.</summary>
        public void SetPassword(string password, Action<string> done)
        {
            if (password == null || password.Length < MinPassword) { done("Use at least " + MinPassword + " characters for the password."); return; }
            Authorized("PUT", "/auth/v1/user", JsonUtility.ToJson(new PasswordBody { password = password }), r => done(r.Ok ? "" : Error(r)));
        }

        public void SetUsername(string name, Action<string> done)
        {
            name = Trim(name);
            if (name.Length < MinName || name.Length > MaxName) { done("Use " + MinName + " to " + MaxName + " characters."); return; }
            var owner = session;
            Authorized("POST", "/rest/v1/rpc/set_username", JsonUtility.ToJson(new NameBody { p_name = name }), r =>
            {
                if (!r.Ok) { done(Error(r)); return; }
                if (owner != session) { done("You are logged out."); return; }
                session.username = name;
                Write();
                Changed?.Invoke();
                done("");
            });
        }

        /// <summary>Leaves this phone at once, even without a connection.</summary>
        public void LogOut()
        {
            if (session.accessToken != "") Send("POST", "/auth/v1/logout?scope=local", null, session.accessToken, _ => { });
            Drop();
        }

        /// <summary>Removes the account, its name and all its scores from the server.</summary>
        public void DeleteAccount(Action<string> done) =>
            Authorized("POST", "/rest/v1/rpc/delete_account", "{}", r =>
            {
                if (r.Ok) Drop();
                done(r.Ok ? "" : Error(r));
            });

        // ---------------- Links ----------------

        public void HandleLink(string url)
        {
            if (State == AccountState.NotConfigured || string.IsNullOrEmpty(url)) return;
            if (url != LinkAddress && !url.StartsWith(LinkAddress + "?", StringComparison.Ordinal) && !url.StartsWith(LinkAddress + "#", StringComparison.Ordinal)
                && !url.StartsWith(LinkAddress + "/", StringComparison.Ordinal)) return;
            if (session.verifier == "") return; // nothing was asked for on this phone
            var kind = session.pending;
            string code = Part(url, "code"), problem = Part(url, "error_description");
            if (code == "") { LinkOpened?.Invoke(kind, problem == "" ? "This link does not work." : problem); return; }
            string body = JsonUtility.ToJson(new CodeBody { auth_code = code, code_verifier = session.verifier });
            session.verifier = ""; // a link works once
            Write();
            Auth("POST", "token?grant_type=pkce", body, r => Begin(r, e => LinkOpened?.Invoke(kind, e)));
        }

        private string NewLink(AccountLink kind)
        {
            var bytes = new byte[32];
            using (var random = RandomNumberGenerator.Create()) random.GetBytes(bytes);
            session.verifier = Base64Url(bytes);
            session.pending = kind;
            Write(); // the phone may close the game while the email is read
            using (var sha = SHA256.Create()) return Base64Url(sha.ComputeHash(Encoding.ASCII.GetBytes(session.verifier)));
        }

        private static string Base64Url(byte[] bytes) => Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

        private static string Part(string url, string name)
        {
            foreach (var pair in url.Substring(LinkAddress.Length).Split('?', '#', '&'))
                if (pair.StartsWith(name + "=", StringComparison.Ordinal)) return Uri.UnescapeDataString(pair.Substring(name.Length + 1).Replace('+', ' '));
            return "";
        }

        // ---------------- Session ----------------

        /// <summary>Takes the tokens of a log-in and reads the username. Nothing changes when either fails.</summary>
        private void Begin(HttpReply reply, Action<string> done)
        {
            var token = reply.Ok ? Parse<TokenReply>(reply.body) : null;
            if (token == null || string.IsNullOrEmpty(token.access_token) || token.user == null || string.IsNullOrEmpty(token.user.id)) { done(Error(reply)); return; }
            Send("GET", "/rest/v1/profiles?select=username&id=eq." + Uri.EscapeDataString(token.user.id), null, token.access_token, r =>
            {
                var rows = r.Ok ? Parse<ProfileRows>("{\"rows\":" + r.body + "}") : null;
                if (rows == null || rows.rows == null) { done(Error(r)); return; }
                session = new Session { userId = token.user.id, username = rows.rows.Count > 0 ? rows.rows[0].username ?? "" : "" };
                Take(token);
                Changed?.Invoke();
                done("");
            });
        }

        private void Take(TokenReply token)
        {
            session.accessToken = token.access_token;
            session.refreshToken = token.refresh_token ?? "";
            session.expiresAt = Unix(utcNow()) + token.expires_in;
            Write();
        }

        private void Drop()
        {
            session = new Session();
            Write();
            Changed?.Invoke();
        }

        /// <summary>A request as the logged-in player. Renews an old access token first, and once more if the server refuses it.</summary>
        public void Authorized(string method, string path, string json, Action<HttpReply> done)
        {
            if (session.accessToken == "") { done(new HttpReply { status = 401, body = "" }); return; }
            var owner = session;
            void Go(bool mayRetry) => Send(method, path, json, session.accessToken, r =>
            {
                if (r.status != 401 || !mayRetry || owner != session) { done(r); return; }
                Refresh(ok => { if (ok && owner == session) Go(false); else done(r); });
            });
            if (Unix(utcNow()) < session.expiresAt - 60) { Go(true); return; }
            Refresh(ok =>
            {
                if (ok && owner == session) Go(false);
                else done(new HttpReply { status = session.accessToken == "" ? 401 : 0, body = "" });
            });
        }

        /// <summary>One renewal at a time: a refresh token works only once.</summary>
        private void Refresh(Action<bool> done)
        {
            if (refreshing != null) { refreshing.Add(done); return; }
            var waiting = refreshing = new List<Action<bool>> { done };
            var owner = session;
            Auth("POST", "token?grant_type=refresh_token", JsonUtility.ToJson(new RefreshBody { refresh_token = session.refreshToken }), r =>
            {
                refreshing = null;
                var token = r.Ok ? Parse<TokenReply>(r.body) : null;
                bool ok = token != null && !string.IsNullOrEmpty(token.access_token) && owner == session;
                if (ok) Take(token);
                else if ((r.status == 400 || r.status == 401 || r.status == 403) && owner == session) Drop(); // ended by the server; a lost connection keeps it
                foreach (var w in waiting) w(ok);
            });
        }

        private static long Unix(DateTime utc) => (long)(utc - new DateTime(1970, 1, 1)).TotalSeconds;

        // ---------------- Requests ----------------

        private void Auth(string method, string path, string json, Action<HttpReply> done) => Send(method, "/auth/v1/" + path, json, null, done);

        private void Send(string method, string path, string json, string token, Action<HttpReply> done)
        {
            if (!config.IsValid) { done(new HttpReply { body = "" }); return; }
            var headers = new Dictionary<string, string> { { "apikey", config.publicKey }, { "Accept", "application/json" } };
            if (token != null) headers["Authorization"] = "Bearer " + token;
            http.Send(method, config.url + path, headers, json, done);
        }

        internal static T Parse<T>(string json) where T : class
        {
            try { return JsonUtility.FromJson<T>(json); }
            catch (ArgumentException) { return null; }
        }

        private string Error(HttpReply r)
        {
            if (State == AccountState.NotConfigured) return "Accounts are not connected yet.";
            if (r.status == 0) return "No connection. Please try again.";
            var e = Parse<ErrorReply>(r.body) ?? new ErrorReply();
            string code = !string.IsNullOrEmpty(e.error_code) ? e.error_code : e.code ?? "";
            switch (code)
            {
                case "invalid_credentials": return "Wrong email or password.";
                case "email_not_confirmed": return "Open the link in your email first.";
                case "email_address_invalid":
                case "validation_failed": return "Check the email address.";
                case "user_already_exists":
                case "email_exists": return "This email already has an account.";
                case "weak_password": return "Choose a stronger password.";
                case "same_password": return "Use a password you have not used before.";
                case "over_email_send_rate_limit":
                case "over_request_rate_limit": return "Too many tries. Wait a few minutes.";
                case "23505": return "This name is taken.";
                case "23514": return "This name cannot be used.";
            }
            if (r.status == 401) return "Please log in again.";
            return "Something went wrong (" + (code != "" ? code : r.status.ToString()) + "). Please try again.";
        }

        private static string Trim(string s) => (s ?? "").Trim();

        private Session Read()
        {
            try { return File.Exists(file) ? JsonUtility.FromJson<Session>(File.ReadAllText(file)) ?? new Session() : new Session(); }
            catch (Exception e) when (e is IOException || e is ArgumentException || e is UnauthorizedAccessException) { return new Session(); }
        }

        private void Write()
        {
            if (!config.IsValid) return;
            try { File.WriteAllText(file, JsonUtility.ToJson(session)); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Debug.LogWarning("[Meta] Log-in not saved: " + e.Message); }
        }
    }
}
