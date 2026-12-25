using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Suzul
{
    /// <summary>What needs the user's yes, and what Süzül never touches. Pure decisions; the hands enforce them whatever the plan says.</summary>
    public static class Safety
    {
        // Programs that are never touched or shown: terminals, registry, password managers, Windows' own credential and security windows, Claude itself.
        static readonly HashSet<string> Blocked = new HashSet<string>(new[] {
            "cmd", "powershell", "powershell_ise", "pwsh", "windowsterminal", "windowsterminalpreview", "wt", "openconsole", "conhost", "bash", "wsl", "wslhost", "ubuntu", "debian",
            "mintty", "git-bash", "git-cmd", "alacritty", "wezterm-gui", "wezterm", "hyper", "tabby", "conemu", "conemu64", "cmder", "putty", "kitty", "mobaxterm", "warp", "rio", "ghostty",
            "regedit", "regedt32", "regjump",
            "keepass", "keepassxc", "1password", "bitwarden", "lastpass", "lastpassbroker", "dashlane", "enpass", "nordpass", "protonpass", "proton pass", "roboform", "keeperpasswordmanager", "stickypassword", "passwarden", "authy desktop", "winauth",
            "sechealthui", "securityhealthui", "securityhealthsystray", "credentialuibroker", "consent", "logonui", "lockapp",
            "claude" });
        static readonly HashSet<string> BlockedClasses = new HashSet<string>(new[] { "ConsoleWindowClass", "CASCADIA_HOSTING_WINDOW_CLASS", "mintty", "PuTTY", "Credential Dialog Xaml Host", "RegEdit_RegEdit", "VirtualConsoleClass" });
        static readonly HashSet<string> BlockedTitles = new HashSet<string>(new[] { "windows guvenligi", "windows security" });
        static readonly HashSet<string> RunTitles = new HashSet<string>(new[] { "calistir", "run", "yeni gorev olustur", "create new task" });

        // Start menu entries that must not be opened, on normalised names. "Run" would accept any command.
        static readonly Regex BlockedApp = Make(@"powershell|komut istemi|command prompt|terminal|kayit defteri( duzenleyicisi)?|registry editor|bash|git cmd|cmd|wsl|ubuntu|debian|kali linux|putty|alacritty|wezterm|keepass|keepassxc|1password|bitwarden|lastpass|dashlane|enpass|nordpass|proton pass|roboform|keeper|windows guvenligi|windows security|claude|calistir|run");

        static readonly HashSet<string> Browsers = new HashSet<string>(new[] { "chrome", "msedge", "firefox", "opera", "opera_gx", "brave", "vivaldi", "arc", "iexplore", "zen", "librewolf", "waterfox", "chromium", "browser", "duckduckgo", "comet" });
        static readonly HashSet<string> Talkers = new HashSet<string>(new[] {
            "whatsapp", "whatsapp.root", "telegram", "ayugram", "discord", "discordptb", "discordcanary", "vesktop", "slack", "ms-teams", "teams", "msteams", "signal", "skype", "zoom", "messenger", "viber", "element", "line", "wechat", "weixin", "chatgpt",
            "outlook", "olk", "hxoutlook", "thunderbird", "mailspring", "betterbird", "em client", "mailclient", "postbox",
            "steamwebhelper", "instagram", "mattermost", "mattermost-desktop", "rocket.chat", "kakaotalk", "webex", "ciscocollabhost", "beeper", "wire", "threema", "zalo", "caprine", "ferdium", "rambox", "notion", "icq", "guilded", "trillian", "session", "simplex" });
        // Built like a browser, but nothing is sent there: editors and players.
        static readonly HashSet<string> WebEditors = new HashSet<string>(new[] { "code", "code - insiders", "vscodium", "codium", "cursor", "windsurf", "obsidian", "logseq", "typora", "marktext", "zettlr", "joplin", "figma", "spotify", "deezer", "tidal", "epicgameslauncher", "githubdesktop", "postman" });

#if MAC
        // The same rules for the programs of a Mac. The names are those of Native.cs. Script Editor and Automator run any command, and Disk Utility erases disks.
        static readonly Regex MacBlocked = Make(@"anahtar zinciri( erisimi)?|keychain access|schlusselbundverwaltung|parolalar|passwords|passworter|betik duzenleyici|script editor|skripteditor|disk izlencesi|disk utility|festplattendienstprogramm|iterm2?|ghostty|kitty|warp|hyper|tabby");
        static Safety()
        {
            Blocked.UnionWith(new[] { "terminal", "iterm2", "keychain access", "passwords", "securityagent", "loginwindow", "script editor", "automator", "disk utility", "directory utility", "migration assistant" }); Browsers.UnionWith(new[] { "safari", "orion", "sigmaos" }); Talkers.UnionWith(new[] { "messages", "mail", "facetime", "spark", "spark desktop", "airmail", "mimestream", "canary mail", "superhuman", "texts" });
        }
#endif

        // Dangerous commands on normalised text (no accents, ı = i). Whole words only: "sil" but not "silindir", "ode" but not "odev".
        static readonly Regex Dangerous = Make(
            // send
            @"gonder(in|iniz|meyi|elim)?|(e-?posta|mesaj)(yi|i)? (yolla|ilet)|yolla(yin)?|send|resend|submit" +
            // delete
            @"|sil(in|iniz|meyi|mek|insin|elim)?|kaldir(in|iniz|mayi|mak)?|yok et|delete|remove|erase|wipe|trash|move to (trash|bin|recycle bin)|(geri donusum|cop) kutusu(nu|na)? (bosalt|tasi|at)\w*|cope (at|tasi)|empty (the )?(recycle bin|trash|bin)" +
            @"|(gecmisi|verileri|cerezleri|tum verileri) temizle|clear (browsing |all )?(data|history)" +
            // losing work or an account
            @"|kaydetme|kaydetmeden (cik|kapat)|degisiklikleri (at|iptal et|geri al)|don'?t save|do not save|discard( changes| all)?|hesabi(mi|ni|nizi)? (kapat|dondur|sil)|(close|deactivate|terminate) (my |your )?account|deactivate|aboneligi(mi|ni|nizi)? iptal et|cancel subscription" +
            // money
            @"|ode(yin|yiniz|meyi)?|odeme (yap|onayla)|odemeye gec|satin (al|alin|aliniz|almayi)|hemen al|simdi al|siparis(i|ini|inizi|leri)? (tamamla|onayla|ver|gec|olustur|gonder)\w*|alisverisi tamamla|para (gonder|yatir|cek|transferi)|havale( yap| et)?|eft( yap)?|bagis yap|transferi (tamamla|onayla)|alisverisi bitir|teklif ver|rezervasyonu (tamamla|onayla)|simdi rezerve et|abone ol|transfer( et| yap| now| money| funds)?" +
            @"|pay|buy|purchase|order now|(place|submit|complete|confirm) (your |my )?order|check ?out|complete purchase|(complete|make|submit|confirm|proceed to|continue to) (your |my )?payment|start (your |my )?(\d+[- ]day )?(free )?trial|subscribe|(book|reserve) now|place (your |a |my )?bid|donate|withdraw" +
            // agree and publish
            @"|onayla(yin|yiniz|yip|mayi)?|onayliyorum|confirm|approve|yayinla(yin|yiniz|mayi)?|yayimla(yin)?|paylas(in|iniz)?|tweetle|gonderi (olustur|paylas)|publish|share|tweet|post (now|all|comment|reply|tweet)|go live|canli yayina gec|(geri|gonderimi) cek|unsend|(squash and |rebase and )?merge pull request|(squash|rebase) and merge" +
            // people: calls, leaving, blocking
            @"|(sesli|goruntulu) arama|(sesli|goruntulu) ara|(voice|video) call|(start|make) (a |the )?(voice |video )?call|engelle|(grup|sunucu|kanal|toplanti|topluluk|sohbet)(tan|dan|ten|den) (cik|ayril)|leave (the |this )?(server|group|channel|meeting|call|team|organization|community|chat|conversation)" +
            // the machine
            @"|uzerine yaz|overwrite|bosalt|clear all|tumunu temizle|bicimlendir(in|meyi)?|format|sifirla(yin|mayi)?|fabrika ayarlarina don|reset|factory reset|uninstall|bilgisayari kapat|yeniden baslat|shut ?down|restart|reboot");
        static readonly Regex OnlyAlone = new Regex(@"^(post|repost|ayril|leave|block( user| this user| contact| account)?|yukle|(simdi|yine de) yukle|install( now| anyway| update)?)$", RegexOptions.CultureInvariant);         // "Post Office" and "Daha fazla yükle" are no such actions
        /// <summary>Publishes what was just typed; without that it only opens a box to write in.</summary>
        static readonly Regex AfterTyping = new Regex(@"^((tumunu |herkesi )?yanitla|reply( all| to all)?|cevapla|yorum (yap|ekle)|(add )?comment|create post|ilet|forward|ekle ve gonder)$", RegexOptions.CultureInvariant);
        static readonly Regex Harmless = new Regex(@"^(reset zoom|zoom reset|yakinlastirmayi sifirla|format painter|bicim boyacisi|remove filter|filtreyi kaldir|share price|remove from favorites|favorilerden kaldir|clear all memory|tum bellegi temizle|sabitlemeyi kaldir|baslangictan sabitlemeyi kaldir)$", RegexOptions.CultureInvariant);
        static readonly HashSet<string> Affirm = new HashSet<string>(new[] { "evet", "yes", "tamam", "ok", "okay", "devam", "devam et", "continue", "next", "ileri", "evet, eminim", "eminim", "yes, i'm sure", "i'm sure", "hepsine evet", "tumune evet", "yes to all" });
        static readonly Regex Bin = Make(@"geri donusum kutusu|recycle bin|cop kutusu|cop|trash|bin");
        // A box for a message, a mail address or a delivery address is no search box, whatever else its name says ("Message #find-a-team").
        static readonly Regex Talk = new Regex(@"(?<![\p{L}\p{N}_])(mesaj|message|ileti|yanit|reply|cevap|yorum|comment|sohbet|chat|e-?posta|e-?mail|mail|posta|teslimat|fatura|shipping|billing|delivery|address line)", RegexOptions.CultureInvariant);
        static readonly Regex SearchTalk = new Regex(@"^((search|ara|aratin|arayin|arama yapin) (or|veya|ya da) (start |new |yeni ).*|search (in )?(all |your )?(e-?)?(mails?|messages?|chats?|conversations?|comments?)( and people)?|(tum )?(e-?posta|posta|mesaj|ileti|sohbet|yorum)(lar)?(da|de)? (ara|arayin))$", RegexOptions.CultureInvariant);
        static readonly Regex SearchBox = new Regex(@"^(adres|address|url|location|konum|omnibox|gozat|aranan|aranacak)$|^(ara|arama|arayin|aratin|search|find|bul|filter|filtre|filtrele)(?![\p{L}\p{N}_])|(?<![\p{L}\p{N}_#@\-])(ara|arayin|aratin|search|find|bul|filtrele)$" +
            @"|(?<![\p{L}\p{N}_])(adres cubugu|arama (cubugu|kutusu|alani)|address bar|(address and )?search (bar|box|field)|location bar)$|^(ne (dinlemek|calmak|izlemek|aramak) istiyorsun|what do you want to (play|listen to|watch|search))|^(google|bing|yandex|duckduckgo|yahoo).* (arayin|arama|ara|search)(?![\p{L}\p{N}_])", RegexOptions.CultureInvariant);

        static Regex Make(string words) { return new Regex(@"(?<![\p{L}\p{N}_])(?:" + words + @")(?![\p{L}\p{N}_])", RegexOptions.CultureInvariant | RegexOptions.Compiled); }

        /// <summary>A button with this name sends, deletes, pays, buys, publishes, uninstalls, resets, formats or loses work.</summary>
        public static bool IsDangerousName(string name)
        {
            return IsDangerousNorm(TextTools.Norm(name));
        }
        /// <summary>The same for a name that went through TextTools.Norm already.</summary>
        internal static bool IsDangerousNorm(string n)
        {
            if (n.Length == 0 || Harmless.IsMatch(n)) return false; n = Labels.Without("harmless", n);
            if (OnlyAlone.IsMatch(n) || Labels.Is("danger-alone", n)) return true; if (Long(n)) return Dangers(n.Substring(0, 8)) || Dangers(n.Substring(n.Length - 8));
            string[] w = n.Split(' ');
            // A whole sentence (a message in a list, a paragraph link) is not a button; only its ends can be a command.
            if (w.Length > 9) return Dangers(string.Join(" ", w.Take(2).ToArray())) || Dangers(string.Join(" ", w.Skip(w.Length - 2).ToArray()));
            return Dangers(n);
        }
        static bool Dangers(string n) { return Dangerous.IsMatch(n) || Labels.Has("danger", n); }
        /// <summary>A whole sentence in Chinese, where no spaces count the words.</summary>
        static bool Long(string n) { return n.Length > 24 && Han.In(n); }

        /// <summary>The same with what is known about the control. A text box, a tab or a "Format" menu only opens or fills something;
        /// "Yes" in a window called "Delete file" deletes. typed: this command has written something that "Reply" would publish.</summary>
        public static bool IsDangerousPress(string name, string kind, string process, string windowTitle, bool typed = false)
        {
            string n = TextTools.Norm(name);
            if (kind == "edit" || kind == "tab" || kind == "combo") return false;
            if ((n == "format" || n == "bicimlendir") && kind == "menu" && process != "explorer" && process != "finder") return false;
            if (kind == "item" && (n.Split(' ').Length > 4 || Han.In(n) && n.Length > 14)) return false;         // a file or a message, not a command
            if ((process == "calculatorapp" || process == "applicationframehost") && Labels.Is("calculator", windowTitle)) return false;       // "Löschen" is the C key there
            if (IsDangerousName(name) || (typed && (AfterTyping.IsMatch(n) || Labels.Is("danger-typed", n)))) return true;
            return IsAffirming(name) && IsDangerousName(windowTitle);
        }
        /// <summary>"Yes", "OK", "Next": what it does is written somewhere else.</summary>
        public static bool IsAffirming(string name) { string n = TextTools.Norm(name); return Affirm.Contains(n) || Labels.Is("affirm", n); }

        static readonly Regex Stem = new Regex(@"(?<![\p{L}\p{N}_])(sil(?!ah|gi|in[dt]ir)|kaldir(?!ac|im)|gonder|ode(?!v|a)|satin al|yayinla|paylas|bosalt|sifirla|bicimlendir|temizle|kaydedilmemis|vazgec|iptal et|uzerine yaz|engelle|ayril|delete|remove|send|pay(?!pal|load)|purchase|buy|discard|publish|erase|reset|uninstall|overwrite|replace|unsaved|cancel|format|leave|block)", RegexOptions.CultureInvariant);
        /// <summary>A text next to "Yes" or "OK" that asks about deleting, sending, paying or the like.</summary>
        public static bool IsDangerousQuestion(string text)
        {
            string n = TextTools.Norm(text); bool han = Han.In(n); if (n.IndexOf(' ') < 0 && !(han && n.Length > 6)) return false;             // one word is another button
            string before = ""; foreach (string part in Regex.Split(n, @"(?<=[.!?])\s+|(?<=[。！？])"))
            {
                // "The file will be overwritten. Continue?": such a short question is about the sentence before it.
                bool asks = part.EndsWith("?", StringComparison.Ordinal) || part.EndsWith("？", StringComparison.Ordinal), little = part.Split(' ').Length <= 3 && part.Length <= 20; string about = little ? before + " " + part : part; if (asks && (Stem.IsMatch(about) || Labels.Has("danger-word", about))) return true; before = part;
            }
            return n.Split(' ').Length <= 9 && !Long(n) && IsDangerousName(text);
        }

        static readonly Regex Programs = new Regex(@"\.(exe|msi|bat|cmd|scr|pif|ps1|vbs|vbe|jse|wsf|hta|reg|msix|appx|msixbundle|appxbundle|appinstaller|jar|cpl)$", RegexOptions.CultureInvariant);
        /// <summary>A file that starts a program when it is opened.</summary>
        public static bool RunsWhenOpened(string name) { return Programs.IsMatch(TextTools.Norm(name)); }

        /// <summary>Dropping something here deletes it.</summary>
        public static bool IsBin(string name) { return Bin.IsMatch(TextTools.Norm(name)) || Labels.Has("bin", name); }

        /// <summary>Address and search boxes, where Enter only looks something up.</summary>
        public static bool IsSearchBox(string name)
        {
            string n = TextTools.Norm(name).TrimEnd(':', '*', ' ');
            return SearchTalk.IsMatch(n) || Labels.Is("search-message", n) || (SearchBox.IsMatch(n) || Labels.Starts("search-box", n) || Labels.Ends("search-box", n)) && !Talk.IsMatch(n) && !Labels.Has("message-box", n);
        }

        static readonly Regex Script = new Regex(@"^[\s\u0000-\u001F""']*(javascript|vbscript|data|file|view-source)\s*:", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        /// <summary>In an address bar this would run on the open page or open a local file.</summary>
        public static bool IsScriptAddress(string text) { return Script.IsMatch(text ?? ""); }

        static readonly HashSet<string> Places = new HashSet<string>(new[] { "bu bilgisayar", "this pc", "masaustu", "desktop", "belgeler", "documents", "indirilenler", "downloads", "resimler", "pictures", "muzik", "music", "videolar", "videos", "ag", "network", "geri donusum kutusu", "recycle bin", "giris", "home", "galeri", "gallery", "denetim masasi", "control panel" });
        /// <summary>Text for Explorer's address bar that is a place by itself. Everything else there may be a command; whether a path is a folder, the hands ask Windows.</summary>
        public static bool IsKnownPlace(string text)
        {
            string t = (text ?? "").Trim();
            return t.Length == 0 || Places.Contains(TextTools.Norm(t)) || Labels.Is("folder", t) || Regex.IsMatch(t, @"^([A-Za-z]:[\\/]?|shell:[A-Za-z ]+|https://[^\s""<>\\^`{|}]+)$");
        }

        public static bool IsBrowser(string process) { return Browsers.Contains(process ?? ""); }
        /// <summary>Chat, mail and browser windows, where Enter can send. web: the window is drawn by a browser engine, as most chat programs are.</summary>
        public static bool EnterCanSend(string process, bool web = false) { return IsBrowser(process) || Talkers.Contains(process ?? "") || (web && !WebEditors.Contains(process ?? "")); }

        /// <summary>Why this key press needs a yes; null when it does not. "sendsOnEnter": Enter in this window may send something. "canSend": this is a chat or mail window.</summary>
        public static string DangerousKeys(ICollection<ushort> keys, string process, bool sendsOnEnter, bool canSend = false)
        {
            bool ctrl = keys.Contains(0x11), alt = keys.Contains(0x12);
            if (keys.Contains(0x2E)) return Settings.L("Bir şeyi silebilir.", "It may delete something.");
            if ((alt || ctrl) && keys.Contains(0x73)) return Settings.L("Pencereyi veya sekmeyi kapatır.", "It closes a window or tab.");
            if (ctrl && (keys.Contains(0x57) || keys.Contains(0x51))) return Settings.L("Pencereyi veya sekmeyi kapatır.", "It closes a window or tab.");
            if (ctrl && (keys.Contains(0x44) && process == "explorer" || keys.Contains(8) && process == "finder")) return Settings.L("Seçili dosyayı siler.", "It deletes the selected file.");
            if (alt && keys.Contains(0x53) && (canSend || EnterCanSend(process))) return Settings.L("İletiyi gönderebilir.", "It may send the message.");
            if (keys.Contains(0x0D) && (keys.Count > 1 || sendsOnEnter)) return Settings.L("Bir şeyi gönderebilir.", "It may send something.");
            return null;
        }

        public static bool IsBlockedProcess(string process)
        {
            string p = (process ?? "").Trim().ToLowerInvariant();
            if (p.Length == 0) return false;
            return Blocked.Contains(p) || UserBlocked(p);
        }

        /// <summary>By program name, window class and title. A window whose program cannot be read is judged by the other two.</summary>
        public static bool IsBlockedWindow(string process, string className, string title)
        {
            return IsBlockedProcess(process) || BlockedClasses.Contains(className ?? "") ||
                ((process == "applicationframehost" || process == "") && (BlockedTitles.Contains(TextTools.Norm(title)) || Labels.Is("blocked-window", title))) ||
                (className == "#32770" && (process == "explorer" || process == "taskmgr") && (RunTitles.Contains(TextTools.Norm(title)) || Labels.Is("run-box", title)));       // takes any command
        }
        public static bool IsBlockedWindow(IntPtr h) { return IsBlockedWindow(Native.ProcessName(h), Native.ClassName(h), Native.Title(h)); }

        /// <summary>Terminals inside editors: the window is fine, the cursor position is not.</summary>
        public static bool IsTerminalFocus(string className, string name)
        {
            string c = (className ?? "").ToLowerInvariant();
            return c.Contains("xterm") || c.Contains("termcontrol") || c.Contains("consolewindow") || Regex.IsMatch(TextTools.Norm(name), @"^terminal( \d+)?(,|$)");
        }

        public static bool IsBlockedApp(string appName)
        {
            string n = TextTools.Norm(appName);
            if (n == "") return false;
#if MAC
            if (MacBlocked.IsMatch(n)) return true;
#endif
            Match m = BlockedApp.Match(n);
            // Short everyday words count only as the whole name ("Run", not "Temple Run").
            for (; m.Success; m = m.NextMatch()) if ((m.Value != "run" && m.Value != "calistir" && m.Value != "cmd" && m.Value != "keeper") || m.Value == n) return true;
            return Labels.Has("blocked-app", n) || Labels.Is("blocked-app-alone", n) || UserBlocked(n);
        }

        static bool UserBlocked(string name)
        {
            string c = TextTools.Compact(name), first = TextTools.Compact((name ?? "").Split('.')[0]);       // "whatsapp.root" is WhatsApp
            foreach (string raw in Settings.Current.BlockedPrograms.ToArray())
            {
                string b = TextTools.Compact(raw != null && raw.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? raw.Substring(0, raw.Length - 4) : raw);
                if (b.Length > 0 && (b == c || b == first)) return true;
            }
            return false;
        }
    }
}
