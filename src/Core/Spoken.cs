// English as people say it: "fire up Word", "would you mind closing this window", "right, let me see the desktop", "maximise it", "turn it up a notch".
// The rules know a plain form of each; here the others are put into it. This is only a second try, when the rules knew nothing to the words themselves,
// and every word that is left still has to be explained there. The brain always gets what the user really said.
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace Suzul
{
    internal static class Spoken
    {
        const RegexOptions How = RegexOptions.CultureInvariant | RegexOptions.IgnoreCase;
        static Regex Of(string p) { return new Regex(p, How); }

        // What stands in front of a command and says nothing. "Right" and "look" only with a comma: "right click Save", "look up cats".
        static readonly Regex front = Of(@"^(?:(?:okay|ok|alright|all right|right then|right(?=\s*,)|so|well|now|hey|yeah|yep|yes(?=\s*,)|um+|uh+|erm?|hmm+|oh|look(?=\s*,)|listen(?=\s*,)|actually|basically|maybe|perhaps|possibly|quickly|also|and|then|next(?=\s*,)|please|pls|just|kindly|" +
            @"(?:can|could|would|will) you(?! mind)|i(?:'d| would) (?:like|love)(?: you)? to|i need (?:you )?to|i want (?:you )?to|i wanna|wanna|i'm trying to|let's|lets|let us|go ahead and|do me a favou?r(?: and)?|be so kind and|why don't you|if you (?:can|could|would|don't mind)|help me(?: to)?|try to|" +
            @"(?:do you (?:happen to )?know|do you remember|tell me|know|find out|i(?:'d| would) like to know)(?=\s+(?:what|how|which|the time|the date|my|if|whether)\b)(?:\s+(?:if|whether))?)[\s,.…]+)+");
        static readonly Regex mind = Of(@"^(?:would you mind|do you mind|how about|what about)(?: maybe| just| quickly| please)?\s+(\w+ing)\b\s*");
        // Behind it. "Again" too: whoever wants something once more is understood before this file is asked.
        static readonly Regex back = Of(@"(?:[\s,]+(?:real quick|really quick|real fast|quickly|if you (?:can|could|would|please|don't mind)|if possible|when you (?:can|get a chance|have a (?:moment|minute|second|sec))|(?:would|could|will|can) you(?: please)?|for me|please|pls|thanks|thank you(?: (?:very|so) much)?|cheers|mate|buddy|man|dude|bro|right now|right away|straight away|immediately|asap|now|again|okay|ok|alright))+[\s.!?]*$");
        // Behind these words stands a text of the user, and nothing is taken away from its end.
        static readonly Regex text = Of(@"^(?:type|write|search|google|look up|look for|find|say|note|remind|tell|when|if|translate|send|reply|rename|call)\b");

        const string Start = @"(?<=^|,\s*|\band\s+|\bthen\s+)", Pc = @"(?!\s+(?:(?:the|my|this|our|your)\s+)?(?:computer|pc|laptop|notebook|machine|system|windows|desktop|suzul|yourself|everything|all|it|down|up)\b)";
        /// <summary>One way to say something, and the plain one. Every rule may fire once in each part of the sentence.</summary>
        static readonly KeyValuePair<Regex, string>[] plain = Made(
            Start + @"minimis(?=e\b)", "minimiz", Start + @"maximis(?=e\b)", "maximiz",
            @"\b(?:just )?(?:a (?:notch|tad|touch|smidge|smidgen|hair|wee bit|tiny bit|fraction)|slightly|a bit more)\b", "a bit", @"\b(?:loads|way up)\b", "a lot",
            Start + @"(?:switch|shut) (on|off)\b", "turn $1", Start + @"(?:switch|shut) ((?:(?!\band\b|,).)+?) (on|off)(?=$|,| and\b)", "turn $1 $2", Start + @"(?:get rid of|kill|scrap|ditch)\b(?=.*\b(?:timer|alarm|reminder)s?\b)", "cancel",
            Start + @"(\w+) \1(?= \w)", "$1",          // "open open Chrome"
            // programs
            Start + @"(?:fire|bring|pull|boot|load|spin|start) up\b", "open", Start + @"(?:bring|pull|fire|open) ((?:(?!\band\b|,).)+?) up(?=$|,| and\b)", "open $1", Start + @"load(?=\s+(?!the page|this page))", "open",
            Start + @"(?:switch|swap|change|flip|go|jump|hop|head) (?:over|across|back) to\b", "switch to", Start + @"(?:jump|flip|hop|swap|return|take me back|bring me back|back) to\b", "switch to", Start + @"bring ((?:(?!\band\b|,).)+?) (?:to the front|to the foreground|forward)\b", "switch to $1",
            Start + @"(?:take me|bring me|get me|head|navigate|browse) to\b", "go to",
            Start + @"(?:close out of|exit out of|get out of|quit out of|force quit|force close|close down|shut down|shut|exit|kill)\b" + Pc, "close", Start + @"(?:shut|close)" + Pc + @" ((?:(?!\band\b|,).)+?) down\b", "close $1",
            // windows and things on the screen
            @"^have\b(?=.+\b(?:side by side|left|right)$)", "put", @"^(?=\S.* (?:on|to) the (?:left|right)(?: side)?(?: and|,) .+ (?:on|to) the (?:left|right)$)(?!put\b|move\b|snap\b|place\b)", "put ",
            Start + @"(?:stick|pop|chuck|shove|slide|shift)\b(?=.+\b(?:left|right|top|bottom|screen|monitor|display)\b)", "move",
            Start + @"(?:hit|push|tap on|press on|hit on)\b", "click", Start + @"show me where (.+?) (?:is|are)$", "where is $1", Start + @"point (?:to|at|out)\b", "where is", Start + @"(?:where's|where are|where can i find|where do i find|where would i find)\b", "where is",
            // sound
            Start + @"(?:crank|pump|bump|jack|whack|push|turn) (?:that|this|the (?:audio|speakers?|tunes|tv)|my (?:audio|speakers?|music)) (up|down)\b", "turn it $1", Start + @"(?:crank|pump|bump|jack|whack|bring|take|knock) (it|the (?:volume|sound|music)) (up|down)\b", "turn $1 $2", Start + @"(?:crank|pump|bump|jack|whack) (up|down)\b", "turn $1",
            Start + @"(pause|stop) (?:whatever|what)(?:'s| is) (?:playing|on)\b", "$1 the music",
            // files and reminders
            @"^play\b(?=.+\bi (?:just |have |last )*downloaded\b)", "open",
            @"^(?:don't|do not) let me forget(?: about)?\b", "remind me", @"^be reminded\b", "remind me", @"^make sure (?:that )?i(?: (?:don't|do not) forget to)?\b", "remind me to", @"^i must(?:n't| not) forget to\b", "remind me to", @"^(?:(?:set|make|create|add|new)\s+)?(?:(?:me|an?|new)\s+)*reminder\s*:", "remind me", @"^time (?:me )?(?:for )?(?=\d+ (?:sec|min|hour))", "set a timer for ",
            // questions with their words in the order of a side clause: "tell me what the time is"
            @"^what (.+) (?:is|are)$", "what is $1", @"^how much (.+) (?:i have|there is|is there)( left)?$", "how much $1 do i have$2", @"^(?:see|view|check|look at)(?=\s+(?:the|my|all)\b)", "show");

        // "I need the calculator", "show me my calendar": to open it is one meaning, the bare name of the thing ("a screenshot") the other.
        static readonly Regex want = Of(@"^(?:gimme|give me|get me|get|i need|i'll need|i could use|i want|i(?:'d| would) like|let me (?:see|have|get|use)|(?:can|could|may) i (?:have|get|see|use)|show me|show|gonna need|i'm gonna need|i'm looking for)\s+(?=\S)");
        static readonly Dictionary<string, string> ing = Gerunds("open close turn mute unmute start launch run play pause stop show hide move put set lock take make switch go scroll zoom copy paste cut save print undo redo type write search look click press minimize maximize restore refresh reload skip tell let remind wake clear empty dim raise lower find add delete cancel snap keep pin bring pull fire shut quit give get read translate");

        static KeyValuePair<Regex, string>[] Made(params string[] p) { var r = new KeyValuePair<Regex, string>[p.Length / 2]; for (int i = 0; i < r.Length; i++) r[i] = new KeyValuePair<Regex, string>(Of(p[i * 2]), p[i * 2 + 1]); return r; }
        static Dictionary<string, string> Gerunds(string verbs)
        {
            var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); foreach (string v in verbs.Split(' '))
            {
                char last = v[v.Length - 1]; if (last == 'e') d[v.Substring(0, v.Length - 1) + "ing"] = v; else { d[v + "ing"] = v; if (v.Length < 6) d[v + last + "ing"] = v; }
            }
            d["minimising"] = "minimize"; d["maximising"] = "maximize"; return d;
        }

        /// <summary>Other wordings of the same wish, the likeliest first; empty when there is nothing to put right.</summary>
        public static List<string> Ways(string words)
        {
            var r = new List<string>(); if (string.IsNullOrWhiteSpace(words) || words.Length > 300) return r; string own = words.Trim(), s = front.Replace(own.Replace('’', '\''), "");
            for (int i = 0; i < 2; i++)
            {
                Match m = mind.Match(s); string v; if (m.Success && ing.TryGetValue(m.Groups[1].Value, out v)) s = v + " " + s.Substring(m.Length); s = front.Replace(s, "");
            }
            if (s.Length == 0) return r; if (text.IsMatch(s)) { Add(r, s, own); return r; }
            string cut = back.Replace(s, ""); if (cut.Length > 0) s = cut; s = s.TrimEnd(' ', '.', '!', '?', ','); Add(r, s, own);
            string p = Plain(s); Add(r, p, own); Match w = want.Match(p); if (w.Success) { Add(r, "open " + p.Substring(w.Length), own); Add(r, p.Substring(w.Length), own); }
            return r;
        }
        static string Plain(string s) { foreach (var x in plain) s = x.Key.Replace(s, x.Value); return s; }
        static void Add(List<string> l, string s, string own) { s = s.Trim(); if (s.Length > 0 && !string.Equals(s, own, StringComparison.OrdinalIgnoreCase) && !l.Contains(s)) l.Add(s); }
    }

    /// <summary>More English for the table in Phrases, in its language: the ways native speakers say the everyday commands. Data only, because Phrases reads it while it is being built.</summary>
    internal static class SpokenWords
    {
        const string Bit = "a bit/a little/a little bit", Pc = "computer/pc/laptop";
        public static List<string[]> Table()
        {
            return new List<string[]>
            {
                // sound
                new[] { "key: volumeup x5", "make (the sound/the volume/the music/this) louder; (the/) sound up; up the volume; (more/) volume please; (it's/it is/that's/this is/the music is/the sound is/the volume is/) too quiet; i can't hear (it/this/that/anything/the music)" },
                new[] { "key: volumedown x5", "make (the sound/the volume/the music/this) quieter; (the/) sound down; softer; make it softer; (it's/it is/that's/this is/the music is/the sound is/the volume is/) too loud; (it's/it is/that's/) too noisy" },
                new[] { "key: volumeup x2", "(turn/make) it (" + Bit + ") louder; (make/turn) (the music/the volume/the sound/this) (" + Bit + ") louder; (turn/) the (music/sound) up (" + Bit + "); turn up the (music/sound) (" + Bit + "); (raise/increase) the volume (" + Bit + "); turn up (" + Bit + ")" },
                new[] { "key: volumedown x2", "(" + Bit + ") quieter; (turn/make) it (" + Bit + ") quieter; (make/turn) (the music/the volume/the sound/this) (" + Bit + ") quieter; (turn/) the (music/sound) down (" + Bit + "); turn down the (music/sound) (" + Bit + "); (lower/reduce/decrease) the volume (" + Bit + "); turn down (" + Bit + "); (" + Bit + ") softer" },
                new[] { "key: volumeup x10", "turn it up a lot; turn up the (volume/music/sound) a lot; turn the (music/sound) up a lot; (much/a lot/way) louder; make it (much/a lot/way) louder" },
                new[] { "key: volumedown x10", "turn it down a lot; turn down the (volume/music/sound) a lot; turn the (music/sound) down a lot; (much/a lot/way) quieter; make it (much/a lot/way) quieter" },
                new[] { "key: volume 100", "(turn/) (it/the volume/the music/the sound) (all the way up/up all the way/up to the max/up to max/to the max); full blast" },
                new[] { "key: volume 0", "(turn/) (it/the volume/the music/the sound) (all the way down/down all the way)" },
                new[] { "key: volume 50", "(set/put/turn) (the/) volume (to/at) (half/fifty); volume (at/to) half" },
                new[] { "key: mute", "mute (everything/my computer/my pc/my laptop/the pc/the laptop/the speakers/my speakers/the music/the video/that); (kill/cut) the sound; turn off the audio; turn the audio off; no sound; silence" },
                new[] { "key: unmute", "unmute (it/this/that/everything/my computer/my pc/my laptop/the pc/the laptop/the speakers/my speakers/the music/the video); (sound/audio) back on; turn the audio (back/) on; turn (back/) on the audio; bring the sound back" },
                // music
                new[] { "key: pause", "pause (it/this/that/the track/my music/the film/the movie); stop (my music/playing/the track/this song); pause playback; turn (the/my) (music/song) off; turn off (the/my) (music/song/songs)" },
                new[] { "key: play", "(continue/keep/carry on/resume/start/go on) playing; continue (the/) (music/song/video/playback); resume (it/this/the track/the film/the movie); unpause; unpause (it/the music/the song/the video); play my music; play (me/) (something/some tunes/some songs/some music/a song); put some music on; put the music (back/) on; turn (the/my) music (back/) on; turn (back/) on (the/my) music; listen to (some/) music; music please; some music" },
                new[] { "key: next", "skip (this one/that one/that song/the current song); (play/skip to/jump to) the next (one/song/track/video); skip to the next one; change the song; play (another/a different) (song/one); another song; next tune" },
                new[] { "key: previous", "go back (a/one) (song/track); (go/skip/jump) back to the (previous/last) (song/track); (play/go to) the last (song/track); play the (previous/last) one; play (that/the last/this) song again; restart (the/this) (song/track); start (the/this) song (over/again/from the beginning)" },
                // moving about
                new[] { "scroll: down 5", "keep scrolling; keep scrolling down; scroll on; move down; down a page; go down a page; scroll down (a/one) page" }, new[] { "scroll: up 5", "keep scrolling up; move up; up a page; go up a page; scroll up (a/one) page" },
                new[] { "scroll: down 2", "scroll (" + Bit + ") further (down/); scroll down (" + Bit + ") (more/further); scroll down just (" + Bit + "); move down (" + Bit + "); scroll down slowly" },
                new[] { "scroll: up 2", "scroll (" + Bit + ") further up; scroll up (" + Bit + ") (more/further); move up (" + Bit + "); scroll up slowly" }, new[] { "scroll: down 15", "scroll (further/way) down; scroll down further" }, new[] { "scroll: up 15", "scroll (further/way) up; scroll up further" },
                new[] { "key: ctrl+end", "(scroll/go/jump/take me/skip) (right/all the way/) (down/) to the (very/) (bottom/end) (of the page/of this page/of the document/); (scroll/go) all the way down; bottom of the page; end of the page" },
                new[] { "key: ctrl+home", "(scroll/go/jump/take me/skip) (right/all the way/) (up/back/back up/) to the (very/) (top/beginning/start) (of the page/of this page/of the document/); (scroll/go) all the way up; back to (the/) top; top of the page; beginning of the page" },
                new[] { "key: alt+left", "go back (a/one) page; back (a/one) page; (go/take me) back to the (previous/last) page; (go to/) the previous page; previous page; take me back" }, new[] { "key: alt+right", "go forward (a/one) page; forward (a/one) page" },
                new[] { "key: f5", "refresh (it/this/the site/this site/the browser); reload (it/this/the site/this site)" },
                new[] { "key: ctrl++", "zoom in more; make (the text/the font/the page/the writing/the letters/this page/this text/everything) (bigger/larger) (on the page/); (bigger/larger) text" }, new[] { "key: ctrl+-", "zoom out more; make (the text/the font/the page/the writing/the letters/this page/this text/everything) smaller (on the page/); smaller text" },
                new[] { "key: ctrl+0", "(reset/undo) (the/) zoom level; zoom back to normal; normal zoom; (back to/) normal size" },
                new[] { "key: f11", "(go/enter/switch to/turn on/switch) (into/) (full screen/fullscreen) mode; (full screen/fullscreen) mode; enter (full screen/fullscreen); go into (full screen/fullscreen)" },
                // tabs and windows
                new[] { "key: ctrl+t", "(open/add/start) (another/one more) tab; another tab; (add/start/create) (a/) new tab; open up a new tab" }, new[] { "key: ctrl+w", "close (that/my) tab; close out (this/the) tab; (shut/get rid of) this tab" },
                new[] { "key: ctrl+shift+t", "(reopen/restore/bring back/open) (the/my/that/) (last/closed/last closed/recently closed) tab (again/); (reopen/restore/bring back/open) (the/that) tab (i just closed/i closed/that i closed/that i just closed) (again/); (get/bring) (the/that/my) tab back; open the last closed tab; undo (the/) (closed/close) tab" },
                new[] { "key: ctrl+tab", "(change/switch) tabs; (switch to/go to) the other tab; go (a/one) tab (to the right/forward); next tab over; switch (to another/the) tab" }, new[] { "key: ctrl+shift+tab", "go back (a/one) tab; go (a/one) tab (to the left/back); the tab before" },
                new[] { "key: ctrl+n", "(open/) another window; open up a new window; create (a/) new window" }, new[] { "key: alt+f4", "(exit/quit) this (app/program/application/window); close (this/the) application; close (that/my) window" },
                new[] { "window: minimize", "minimize (that/my/that/this) window; minimize that; (hide/put away) (this/the/that) window; get this (window/) out of the way" }, new[] { "window: maximize", "maximize (that/my) window; maximize that; make (this/the) window (bigger/full size/fill the screen/maximized); make this fill the screen" },
                new[] { "window: desktop", "(go to/switch to/take me to/get me to/see) (the/my/) desktop; show my desktop; (minimize/hide) (all/all of the/all my/every) (windows/window); minimize all of them; hide (everything/all windows); put everything away" }, new[] { "window: restore", "restore (that/my) window; unmaximize (this/the/) window" },
                // editing
                new[] { "key: ctrl+c", "copy (this text/the selected text/the selection/what i selected/what i've selected/my selection)" }, new[] { "key: ctrl+v", "paste (that here/that in here/it in/it in here/this in here/it in there); paste right here; insert what i copied" }, new[] { "key: ctrl+x", "cut (this text/the selected text/what i selected)" },
                new[] { "key: ctrl+z", "undo (that last one/the last one/the last thing/the last change/my last change/the last thing i did/what i just did/that change/my mistake); take that back" }, new[] { "key: ctrl+y", "redo (the last one/the last step/the last change/that change/what i undid)" },
                new[] { "key: ctrl+a", "select (it all/the whole text/the whole page/the whole document/all the text/all of this/the entire text/every thing); highlight (everything/all/all of it/the whole text)" }, new[] { "key: ctrl+a\nkey: ctrl+c", "copy (it all/all of it/the whole text/the whole page/the whole thing/all the text/the entire text/all of this)" },
                new[] { "key: ctrl+s", "save (my work/my changes/my file/my document/this document/that/the document now)" }, new[] { "key: ctrl+f", "(find/search/look for) something on (this/the) page; search (this page/on this page/this document/the page/in this document); (open/show) (the/) find (box/bar)" },
                new[] { "key: ctrl+p", "print (this out/it out/that/out this page/the document/this file/the file/that page/a copy)" },
                new[] { "key: enter", "(press/hit) (the/) return (key/); (press/hit) the enter button" }, new[] { "key: space", "(press/hit/tap) (the/) (space/space bar/spacebar) (key/)" },
                new[] { "key: printscreen", "(take/grab/get/make/do) (me/) (a/another) (screenshot/screen shot/screen grab/screengrab/screen capture/screencap/screen cap); (capture/screenshot) (the/my) screen; take a (picture/photo/shot) of (the/my) screen; screenshot (this/that); snip (this/the screen/my screen)" },
                new[] { "system: screenshot", "(take/save) a screenshot of (the/my) (whole/entire/full) screen; take a (full screen/fullscreen/whole screen) screenshot; take a screenshot and save it; save (the/this/my) screenshot" },
                new[] { "clear", "(clear/remove/hide/get rid of/delete/take away) (the/that/those/) (arrow/arrows/note/notes/marks/mark/box/circle/drawing/highlight/highlights/annotations); clear (that/this) off (the/my) screen" },
                // the PC itself
                new[] { "system: brightness up", "(more/) brighter; make it brighter; (turn/) the screen brightness up; (turn/) up the brightness; brighten (it/things) up; (it's/it is/the screen is/my screen is) too (dark/dim)" }, new[] { "system: brightness down", "make it (darker/dimmer); (turn/) the screen brightness down; (turn/) down the brightness; dim the (display/monitor/lights on the screen)" },
                new[] { "system: brightness up 7", "(make/) (the/my) screen (" + Bit + ") brighter; make it (" + Bit + ") brighter; (" + Bit + ") brighter; brighten (the/my) screen (" + Bit + ")" }, new[] { "system: brightness down 7", "(make/) (the/my) screen (" + Bit + ") (darker/dimmer); make it (" + Bit + ") (darker/dimmer); (" + Bit + ") (darker/dimmer); dim (the/my) screen (" + Bit + "); dim it (" + Bit + ")" },
                new[] { "system: lock", "lock (it/up/this/this computer/this pc/this laptop/the display/my display/windows/the machine/my machine)" }, new[] { "system: sleep", "put (it/this computer/this pc/this laptop/my machine/the machine) to sleep; (sleep/suspend) (the/my/this) (" + Pc + "); (go into/enter/switch to) sleep mode; sleep mode" },
                new[] { "system: screen-off", "(turn/switch) off (my/the/both) (monitor/monitors/display/displays/screen/screens); (turn/switch) (my/the) (monitor/monitors/display/displays/screen/screens) off; (screen/display/monitor) off; blank the screen" },
                new[] { "system: empty-bin", "(empty/clear/clean out/clear out) (the/my/) (recycle bin/recycling bin/trash/trash can/bin/rubbish/rubbish bin/garbage/recycling)" },
                new[] { "system: save-as", "save (this/it) (as something else/under a different name/with another name/with a different name/as a copy/as a new document); save a copy; save a copy of this" },
                new[] { "?half", "turn it down by half; volume down by half; (cut/turn/bring) the (sound/music) (in half/down by half); half as loud" },
                new[] { "?battery", "(what's/what is) (my/the) battery (at/on/like/looking like); how's (my/the) battery (doing/looking/); how is (my/the) battery (doing/looking/); battery; how much (battery/charge/power/battery life) (have i got/have i got left/have i left/does my laptop have/do i still have/is there/is left/do i have/do i have left); how much (charge/power) (is left/do i have/do i have left); what (percent/percentage) is (my/the) battery (at/on/); (is it/am i) (charging/plugged in); is (my/the) (laptop/computer/battery) plugged in; battery (percent/charge/life); how full is (my/the) battery" },
                new[] { "?disk", "how much (disk space/storage/space/free space/room/hard drive space) (is left/have i got/have i got left/do i have/do i have left/is free/is there/is there left) (on my computer/on my pc/on my laptop/on my disk/on the disk/on my hard drive/on my drive/on this computer/); (am i/are we) (running out of/low on) (space/storage/disk space); is (my/the) (disk/hard drive/drive/computer/storage) (full/nearly full/almost full/getting full); how full is (my/the) (disk/hard drive/drive/storage); storage space; disk usage" },
                new[] { "?internet", "is (the/my/) (wifi/wi-fi/connection/network) (working/connected/down/up/on/ok/okay); is (the/my) internet (ok/okay/out/back/back up/on/running); (do i have/have i got) (wifi/an internet connection/a connection/internet access); am i (connected/offline/connected to the wifi/connected to wifi/still online); are we online; check (my/the) (internet/connection/internet connection); internet (status/connection)" },
                new[] { "?ip", "(tell me/give me/find) my ip (address/); what's (the/this computer's/my computer's) ip (address/); what is (the/this computer's/my computer's) ip (address/); ip address" },
                new[] { "?uptime", "how long has (it/this machine/my machine) been (on/running/up); how long since (the last/my last) restart; when did i (last/) (restart/start/turn on/boot) (the/my/this) (" + Pc + ") (last/); when was the last restart; uptime" },
                // time, date, weather
                new[] { "?time", "(do you have/have you got/got) the time; what time (do you have/is it right now/is it please/it is/do you make it); (what's/what is) the time (now/right now/please); the time; what's the current time; what is the current time; time please; what hour is it" },
                new[] { "?date", "what date it is; what (date/day of the month) is (it/today); (today's/the current) date (please/); what's the current date; what is the current date; tell me (the/today's) date; the date; what's (the date/today's date) again" }, new[] { "?day", "what day it is; which day is (it/today/it today); what day of the week is (it/it today/today); what day are we (on/); (what's/what is) the day (today/); today" },
                new[] { "?tomorrow", "what (date/day) is it tomorrow; what's the date tomorrow; what is the date tomorrow; what date is tomorrow; what's tomorrow's date; which day is tomorrow; what day of the week is tomorrow" }, new[] { "?year", "what's the year; what is the year; the current year" },
                new[] { "open: https://www.google.com/search?q=weather", "what's it like outside; what is it like outside; (what's/what is) the weather (outside/right now/now/like outside/like right now/going to be like today/looking like/looking like today/for today/forecast/doing); (how's/how is) the weather (outside/today/right now/looking/looking today/out there); (what's/what is) (today's/the) (forecast/weather forecast/weather); (what's/what is) the temperature (outside/today/right now/out there/); how (hot/cold/warm) is it (outside/today/right now/out there/); is it (cold/hot/warm/nice/snowing/sunny/windy/raining) (outside/out/today/out there/right now/); (will it/is it going to/is it gonna) (rain/snow) (today/); do i need (an umbrella/a jacket/a coat/my umbrella) (today/); (today's/show me the/show me today's) (weather/forecast/weather forecast); (the/) forecast; (weather/forecast) today; check the weather" },
                new[] { "open: https://www.google.com/search?q=weather%20tomorrow", "(what's/what is/how's/how is) the weather (tomorrow/for tomorrow/like tomorrow/going to be like tomorrow/looking tomorrow); (what's/what is) the weather going to be tomorrow; what will the weather be (tomorrow/like tomorrow); how will the weather be tomorrow; (weather/forecast) (tomorrow/for tomorrow); (tomorrow's/show me tomorrow's/what's tomorrow's/what is tomorrow's) (weather/forecast/weather forecast); the weather (tomorrow/for tomorrow); (will it/is it going to/is it gonna) (rain/snow) tomorrow; how (hot/cold/warm) will it be tomorrow; will it be (cold/hot/warm/nice/sunny/windy) tomorrow; do i need (an umbrella/a jacket/a coat/my umbrella) tomorrow" }
            };
        }
    }
}
