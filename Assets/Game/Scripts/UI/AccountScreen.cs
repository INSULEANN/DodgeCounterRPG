using System;
using DodgeCounter.Meta;
using UnityEngine;
using UnityEngine.UI;

namespace DodgeCounter.UI
{
    public enum AccountPage { Login, SignUp, Forgot, Reset, Username, Manage, Delete }

    /// <summary>
    /// Log in, sign up, password reset, username and the logged-in account. Passwords go straight to AccountService and
    /// are cleared on every page change. Optional: the game never asks for an account by itself.
    /// </summary>
    public class AccountScreen : MonoBehaviour
    {
        private MetaUIManager host;
        private RectTransform root, page;
        private InputField email, password, confirm, username;
        private float top;
        private bool busy;
        private int visit; // answers for a page that was left do not move the player

        public AccountPage Page { get; private set; }
        public string Notice { get; private set; } = "";

        private AccountService Accounts => host.Accounts;

        public void Build(MetaUIManager owner)
        {
            host = owner;
            var art = PixelUI.Picture("Art", transform, 0, 0, 1080, 1080, PixelUI.Art("login") ?? PixelUI.Art("camp"));
            art.color = new Color(0.4f, 0.4f, 0.45f);
            PixelUI.FadeToPage(transform, 300, 900);
            UIFactory.Image("Cover", PixelUI.Box("Cover", transform, 0, 900, 1080, 180), PixelUI.Page);
            root = PixelUI.Box("Root", transform, 0, 0, 1080, 1700);
            host.BuildBack(root, Back);
        }

        private void Back()
        {
            bool inside = Accounts.State == AccountState.LoggedIn;
            if (Page == Home || Page == AccountPage.Username && !inside) host.CloseAccount();
            else Open(inside ? AccountPage.Manage : AccountPage.Login);
        }

        /// <summary>The first page for the current account state.</summary>
        public AccountPage Home => Accounts.State == AccountState.LoggedIn ? AccountPage.Manage
            : Accounts.State == AccountState.NeedsUsername ? AccountPage.Username : AccountPage.Login;

        private void OnDisable()
        {
            visit++;
            busy = false;
            ClearPasswords();
        }

        private void ClearPasswords()
        {
            if (password != null) password.text = "";
            if (confirm != null) confirm.text = "";
        }

        public void Open(AccountPage next, string notice = "")
        {
            visit++;
            busy = false;
            ClearPasswords();
            string typed = email != null ? email.text : "";
            Page = next;
            Notice = Accounts.State == AccountState.NotConfigured ? "Accounts are not connected yet.\nDo not enter a real password." : notice;
            if (page != null)
            {
                page.gameObject.SetActive(false); // Destroy waits until the end of the frame
                Destroy(page.gameObject);
            }
            email = password = confirm = username = null;
            page = PixelUI.Box("Page", root, 0, 0, 1080, 1700);
            page.SetAsFirstSibling();
            switch (next)
            {
                case AccountPage.Login:
                    Begin("LOG IN");
                    email = Field("Email", "Email", InputField.ContentType.EmailAddress);
                    email.text = typed;
                    password = Field("Password", "Password", InputField.ContentType.Password);
                    Main("LOG IN", LogIn);
                    Provider("Google", 90);
                    Provider("Apple", 550);
                    top += 140;
                    Link("ToSignUp", "No account yet? Sign up", AccountPage.SignUp);
                    Link("ToForgot", "Forgot password?", AccountPage.Forgot);
                    break;
                case AccountPage.SignUp:
                    Begin("SIGN UP");
                    email = Field("Email", "Email", InputField.ContentType.EmailAddress);
                    email.text = typed;
                    password = Field("Password", "Password", InputField.ContentType.Password);
                    confirm = Field("Confirm", "Password again", InputField.ContentType.Password);
                    Main("SIGN UP", SignUp);
                    Link("ToLogin", "Have an account? Log in", AccountPage.Login);
                    break;
                case AccountPage.Forgot:
                    Begin("FORGOT PASSWORD");
                    email = Field("Email", "Email", InputField.ContentType.EmailAddress);
                    email.text = typed;
                    Main("SEND LINK", SendReset);
                    Link("ToLogin", "Back to log in", AccountPage.Login);
                    break;
                case AccountPage.Reset:
                    Begin("NEW PASSWORD");
                    password = Field("Password", "New password", InputField.ContentType.Password);
                    confirm = Field("Confirm", "New password again", InputField.ContentType.Password);
                    Main("SAVE", SavePassword);
                    break;
                case AccountPage.Username:
                    Begin("USERNAME");
                    username = Field("Username", "Name other players see", InputField.ContentType.Standard);
                    username.characterLimit = AccountService.MaxName;
                    username.text = Accounts.Username;
                    Main("DONE", SaveName);
                    break;
                case AccountPage.Manage:
                    Begin("ACCOUNT");
                    var name = PixelUI.Label("AccountName", page, 60, top, 960, 90, "", 56, PixelUI.Ink, TextAnchor.MiddleCenter, true);
                    name.supportRichText = false;
                    name.text = Accounts.Username;
                    PixelUI.Label("AccountNote", page, 60, top + 90, 960, 100, host.SaveBelongsToAnotherAccount
                        ? "The runs on this phone belong to another account,\nso they are not ranked for this one." : "Your best runs are ranked under this name.", 32, PixelUI.Muted, TextAnchor.MiddleCenter);
                    top += 230;
                    Wide("ToUsername", "CHANGE NAME", PixelUI.Gold, () => Open(AccountPage.Username));
                    Wide("ToReset", "CHANGE PASSWORD", PixelUI.Gold, () => Open(AccountPage.Reset));
                    Wide("LogOut", "LOG OUT", PixelUI.Muted, () => { Accounts.LogOut(); Open(AccountPage.Login, "You are logged out."); });
                    Wide("ToDelete", "DELETE ACCOUNT", PixelUI.Red, () => Open(AccountPage.Delete));
                    break;
                default:
                    Begin("DELETE ACCOUNT");
                    PixelUI.Label("DeleteText", page, 90, top, 900, 260, "This removes your log-in, your name and all your scores from the server for good.\n\nThe character on this phone stays.", 36, PixelUI.Ink, TextAnchor.MiddleCenter);
                    top += 300;
                    Wide("KeepAccount", "KEEP ACCOUNT", PixelUI.Gold, () => Open(AccountPage.Manage));
                    Wide("ConfirmDelete", "DELETE FOR GOOD", PixelUI.Red, () => Run(done => host.DeleteAccount(done), () => Open(AccountPage.Login, "Your account was deleted.")));
                    break;
            }
        }

        // =====================================================================
        // Actions
        // =====================================================================

        /// <summary>One request at a time. An error stays on the page; success continues unless the page was left.</summary>
        private void Run(Action<Action<string>> request, Action success)
        {
            if (busy) return;
            if (Accounts.State == AccountState.NotConfigured) { host.Deny("Accounts are not connected yet. Nothing was sent."); return; }
            busy = true;
            int mine = visit;
            host.PlayMove();
            host.Toast("One moment...");
            request(error =>
            {
                if (this == null || mine != visit) return;
                busy = false;
                if (error != "") host.Deny(error);
                else { host.HideToast(); success(); }
            });
        }

        private void LogIn() => Run(done => Accounts.LogIn(email.text, password.text, done), Entered);

        private void SignUp()
        {
            if (!Matches()) return;
            bool mail = false;
            Run(done => Accounts.SignUp(email.text, password.text, (error, needsEmail) => { mail = needsEmail; done(error); }), () =>
            {
                if (mail) Open(AccountPage.Login, "Almost done: open the link in your email\non this phone.");
                else Entered();
            });
        }

        private void SendReset() => Run(done => Accounts.SendReset(email.text, done), () => Open(AccountPage.Login, "If this email has an account, a link is on its way.\nOpen it on this phone."));

        private void SavePassword()
        {
            if (!Matches()) return;
            Run(done => Accounts.SetPassword(password.text, done), () => { Entered(); host.Toast("New password saved"); });
        }

        private void SaveName() => Run(done => Accounts.SetUsername(username.text, done), () => { host.CloseAccount(); host.Toast("Welcome, " + Accounts.Username); });

        private bool Matches()
        {
            if (Accounts.State == AccountState.NotConfigured || password.text == confirm.text) return true;
            host.Deny("The two passwords are not the same.");
            return false;
        }

        private void Entered()
        {
            if (Accounts.State == AccountState.NeedsUsername) Open(AccountPage.Username);
            else host.CloseAccount();
        }

        // =====================================================================
        // Building blocks
        // =====================================================================

        private void Begin(string title)
        {
            PixelText.Create("Title", page, 0, 190, 1080, 100, title, 10, PixelUI.Ink);
            PixelUI.Label("Notice", page, 60, 300, 960, 100, Notice, 32, PixelUI.Gold, TextAnchor.MiddleCenter, true);
            top = 430;
        }

        private InputField Field(string name, string title, InputField.ContentType type)
        {
            PixelUI.Label(name + "Label", page, 90, top, 900, 44, title, 32, PixelUI.Muted, outline: true);
            var field = PixelUI.Field(PixelUI.Panel(name + "Field", page, 90, top + 50, 900, 110, PixelUI.PanelFill, PixelUI.PanelBorder), "Tap to enter", 120);
            field.contentType = type;
            top += 190;
            return field;
        }

        private void Main(string label, Action clicked)
        {
            top += 20;
            var b = PixelUI.Panel("AccountMain", page, 90, top, 900, 140, PixelUI.GoldFill, PixelUI.Gold);
            PixelText.Create("Label", b, 0, 0, 900, 140, label, 9, PixelUI.Ink);
            PixelUI.Button(b, clicked);
            top += 170;
        }

        private void Wide(string name, string label, Color color, Action clicked)
        {
            var b = PixelUI.Panel(name, page, 90, top, 900, 120, PixelUI.CardFill, PixelUI.PanelBorder);
            PixelText.Create("Label", b, 0, 0, 900, 120, label, 6, color);
            PixelUI.Button(b, () => { host.PlayMove(); clicked(); });
            top += 144;
        }

        private void Provider(string name, float x)
        {
            var b = PixelUI.Panel("With" + name, page, x, top, 440, 110, PixelUI.CardFill, PixelUI.PanelBorder);
            PixelUI.Label("Text", b, 0, 0, 440, 110, "Continue with " + name, 34, PixelUI.Muted, TextAnchor.MiddleCenter);
            PixelUI.Button(b, () =>
            {
                if (Accounts.State == AccountState.NotConfigured) { host.Deny("Accounts are not connected yet."); return; }
                host.PlayMove();
                Accounts.LogInWith(name.ToLowerInvariant());
            });
        }

        private void Link(string name, string text, AccountPage target)
        {
            var b = PixelUI.Box(name, page, 190, top, 700, 90);
            PixelUI.Label("Text", b, 0, 0, 700, 90, text, 34, PixelUI.Gold, TextAnchor.MiddleCenter);
            PixelUI.Button(b, () => { host.PlayMove(); Open(target); });
            top += 100;
        }

        /// <summary>Fills the fields of the open page, for tests.</summary>
        public void Type(string mail, string secret, string again, string name)
        {
            if (email != null) email.text = mail;
            if (password != null) password.text = secret;
            if (confirm != null) confirm.text = again;
            if (username != null) username.text = name;
        }

        public void SetInsets(float inset) => PixelUI.SetTop(root, inset);
    }
}
