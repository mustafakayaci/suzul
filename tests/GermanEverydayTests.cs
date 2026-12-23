// What a second German speaker says to Süzül on an ordinary day, written down without having seen lang/de.commands.txt. The rows are read as in GermanTests.
using System;
using System.Collections.Generic;

namespace Suzul
{
    public static class GermanEverydayTests
    {
        public static void Run(Check c)
        {
            string language = Settings.Current.Language; bool program = Settings.Current.ProgramCommands; Settings.Current.Language = "de"; Settings.Current.ProgramCommands = true;
            try
            {
                using (var r = new GermanTests.Room()) foreach (string row in sentences)
                {
                    int i = row.LastIndexOf(" => ", StringComparison.Ordinal); string words = row.Substring(0, i), want = row.Substring(i + 4); c.Equal(want, r.Of(words), "\"" + words + "\"");
                    string heard = r.Of(words + ".", InputSource.Voice); c.That(heard == want || heard == "-", "\"" + words + "\" heard means nothing else: " + heard);
                }
                using (var r = new GermanTests.Room()) foreach (string s in brain.Split('|')) foreach (var by in new[] { InputSource.Typed, InputSource.Voice }) c.Equal("-", r.Of(s, by), "for the brain: " + s + ", " + by);
                Numbers(c); Talk(c); Programs(c);
            }
            finally { Settings.Current.Language = language; Settings.Current.ProgramCommands = program; }
        }

        /// <summary>"Ein" is mostly an article and "drei" mostly counts something. Only behind "um" or before "Uhr" they are a time.</summary>
        static void Numbers(Check c)
        {
            foreach (string s in new[] { "ein Brot zu kaufen", "drei Eier zu kaufen", "zwei Briefe einzuwerfen", "eine Torte zu backen", "ein Paket abzuholen" })
            {
                c.Equal("remind me to \"" + s + "\"", Foreign.English("Erinner mich daran, " + s), "no time in: " + s); c.Equal("remind me tomorrow to \"" + s + "\"", Foreign.English("Erinner mich daran, morgen " + s), "only the day in: morgen " + s);
                c.Equal("remind me tomorrow at 9 to \"" + s + "\"", Foreign.English("Erinner mich morgen um 9 daran, " + s), "the time in: morgen um 9, " + s); c.Equal("remind me every day to \"" + s + "\"", Foreign.English("Erinner mich daran, jeden Tag " + s), "every day: " + s);
            }
            foreach (string s in "Öffne ein Fenster|Öffne zwei Fenster|Schließ ein Fenster|Öffne 7-Zip|Öffne 1Password|Starte FIFA 23|Öffne Word 2|Mach ein Word auf|Öffne Office 365|Mach das Licht ein|Füg ein Bild ein".Split('|')) { string e = Foreign.English(s) ?? ""; c.That(e.IndexOf(" at ", StringComparison.Ordinal) < 0 && !e.StartsWith("at ", StringComparison.Ordinal), "nothing is put off: " + s + ": " + e); }
            foreach (var p in new[] { "acht|8", "zwölf|12", "ein|", "eine|", "um acht|at 8", "acht Uhr|at 8", "halb acht|at 7:30", "morgen um acht|tomorrow at 8", "in einer Stunde|in 1 hours", "um eins|at 1", "um ein Uhr|at 1" }) { string[] a = p.Split('|'); c.Equal(a[1], Foreign.English(a[0]) ?? "", "alone: " + a[0]); }
            c.That(Foreign.ForBrain("Google ist langsam") && Foreign.ForBrain("Schreib Peter, dass ich später komme") && !Foreign.ForBrain("Google Katzen") && !Foreign.ForBrain("Schreib Hallo") && !Foreign.ForBrain("Erzähl mir was"), "what the file leaves to the brain");
        }

        /// <summary>The other ways to say what a program can do: the English sentence on the left has to be exactly the one of the program, or the line does nothing.</summary>
        static void Programs(Check c)
        {
            var known = new HashSet<string>(); foreach (Pack p in ProgramPacks.All) foreach (PackCommand k in p.Commands) known.Add(k.En.Replace("#", "{n}")); int n = 0; bool here = false;
            using (var f = new System.IO.StreamReader(UiFiles.Open("lang.de.commands.txt"), System.Text.Encoding.UTF8)) for (string line; (line = f.ReadLine()) != null; )
                {
                    if (line.StartsWith("# ----", StringComparison.Ordinal)) here = line.IndexOf("Befehle der Programme", StringComparison.Ordinal) > 0; int eq = line.IndexOf(" = ", StringComparison.Ordinal); if (!here || eq < 0 || line[0] == '#' || line[0] == '@') continue; n++; c.That(known.Contains(line.Substring(0, eq)), "no program knows this: " + line.Substring(0, eq));
                }
            c.That(n > 100, "lines for programs: " + n);
        }

        /// <summary>What was asked decides what the answer means.</summary>
        static void Talk(Check c)
        {
            foreach (var p in new[] { "10 Minuten|Timer läuft: 10 Minuten", "zehn|Timer läuft: 10 Minuten", "15|Timer läuft: 15 Minuten", "eine halbe Stunde|Timer läuft: 30 Minuten", "so zehn Minuten|Timer läuft: 10 Minuten" }) using (var r = new GermanTests.Room()) { string[] a = p.Split('|'); c.Equal("Wie lange? Zum Beispiel: „10 Minuten“.", r.Say("Stell einen Timer"), "asks how long"); string t = r.Say(a[0]); c.That(t.StartsWith(a[1], StringComparison.Ordinal), "how long: " + a[0] + ": " + t); }
            foreach (var p in new[] { "7|07:00", "sieben|07:00", "um 7|07:00", "halb acht|07:30" }) using (var r = new GermanTests.Room()) { string[] a = p.Split('|'); r.Say("Stell einen Wecker"); string t = r.Say(a[0]); c.That(t.StartsWith("Wecker gestellt: ", StringComparison.Ordinal) && t.EndsWith(a[1], StringComparison.Ordinal), "for when: " + a[0] + ": " + t); }
            using (var r = new GermanTests.Room())
            {
                c.That(r.Say("Erinner mich daran, ein Brot zu kaufen").StartsWith("Wann soll ich dich erinnern?", StringComparison.Ordinal), "asks for the time"); string t = r.Say("in einer Stunde"); c.That(t.StartsWith("Ich erinnere dich: Ein Brot kaufen · ", StringComparison.Ordinal), "the title: " + t);
                r.Say("Erinner mich um 8 an den Müll"); t = r.Say("Lösch die Erinnerung an den Müll"); c.Equal("Gelöscht: Müll", t, "by its name"); c.That(r.Say("rückgängig").StartsWith("Wieder da: Müll", StringComparison.Ordinal), "undo"); t = r.Say("Guten Tag"); c.That(!t.StartsWith("Dir auch", StringComparison.Ordinal), "a greeting, no goodbye: " + t);
            }
            using (var r = new GermanTests.Room()) { r.Say("Wenn ich na gut sage, mach leiser"); c.Equal("key: volumedown x5", r.Of("Na gut"), "a routine of the user comes before the brain"); }
        }

        /// <summary>They look like commands or need thought. Nothing may happen here.</summary>
        const string brain = "Mach mal bitte den Browser auf|Ich brauche den Taschenrechner|Mach alles zu|Schließ alle Fenster|Schließ Chrome und Spotify|Beende Discord|Schieß Discord ab|Mach Word wieder zu|Mach das Fenster kleiner" + "|" +
            "Teil den Bildschirm mit Chrome und Word|Mach das Fenster auf dem zweiten Bildschirm groß|Geh zum dritten Tab|Öffne ein Inkognitofenster|Spiel ein bisschen Jazz|Das Lied davor nochmal|Fahr den Computer runter" + "|" +
            "Starte den PC neu|Was ist die Hälfte von 90|Fahr den Computer in einer Stunde runter|Lösch die Datei|Such im Text nach Rechnung|Klick auf den ersten Link|Doppelklick auf Bericht|Rechtsklick" + "|" +
            "Schreib Peter, dass ich später komme|Schreib meiner Mutter eine Nachricht|Schreib eine E-Mail an Herrn Schmidt|Schreib mir ein Gedicht|Tipp meine Adresse ein|Schreib ins Suchfeld Schuhe|Übersetz das ins Englische" + "|" +
            "Übersetze Guten Morgen ins Spanische|Fass das zusammen|Fass mir die Seite zusammen|Korrigier den Text|Mach das freundlicher|Lies mir das vor|Lies vor|Was heißt das auf Deutsch?|Was siehst du?|Öffne meine Downloads" + "|" +
            "Öffne den Ordner Dokumente|Zeig mir meine Bilder|Öffne die letzte Datei|Wo ist die Rechnung von Vodafone?|Öffne den Lebenslauf|Lösch meine Downloads|Mach WLAN an|Schalte Bluetooth ein|Schalte das WLAN aus" + "|" +
            "Flugmodus an|Mach den Dunkelmodus an|Mach den Nachtmodus aus|Wo stelle ich den Bildschirmschoner ein?|Wie ändere ich mein Hintergrundbild?|Verbinde meine Kopfhörer|Wenn der Download fertig ist, fahr den PC runter" + "|" +
            "Pass auf, ich zeig dir was|Warte mal|Erzähl mir einen Witz|Wie heißt die Hauptstadt von Australien?|Wie viele Einwohner hat Berlin?|Wer hat die WM 2014 gewonnen?|Bestell mir eine Pizza|Kauf das|Ruf Mama an" + "|" +
            "Antworte ihm, dass ich keine Zeit habe|Schick die Mail ab|Lies meine neuen Mails vor|Habe ich neue Nachrichten?|Trag morgen um 10 einen Termin ein|Geh auf Amazon|Such auf Amazon nach einer Kaffeemaschine" + "|" +
            "Suche bei eBay nach alten Kameras|Zeig mir den Weg zum Bahnhof|Wie komme ich nach München?|Spul 30 Sekunden vor|Mach das Video groß|Schneller|Mach den Fernseher an|Mach das Licht aus|Mach mir einen Kaffee" + "|" +
            "Öffne Paint und mal einen Hund|Mach das fett|Neue Zeile|Füg ein Bild ein|Wie buchstabiert man Rhythmus?|Schalte den Computer nicht aus|Mach Chrome nicht zu|Öffne nicht Word|Ich will nicht, dass du das speicherst" + "|" +
            "Hast du das gespeichert?|Warum ist Chrome so langsam?|Chrome stürzt immer ab|Chrome geht nicht auf|Der Ton ist weg|Der Drucker druckt nicht|Das Fenster ist weg|Wo ist mein Fenster?|Was ist ein Timer?" + "|" +
            "Lauter Müll hier|Leiser Zweifel kommt auf|Heute ist Montag|Ich gehe jetzt schlafen|Ich bin müde|Morgen habe ich frei|Speicher ist voll|Kopieren geht nicht|Alles speichern|Alles schließen außer Chrome" + "|" +
            "Schließ alles außer Word|Schließ den Browser|Öffne Word neben Chrome|Stell die Lautstärke so ein, dass ich noch schlafen kann|Mach dunkler|Mach hell|Task-Manager|Ist WhatsApp offen?|Welche Programme sind offen?" + "|" +
            "Wechsel das Programm|Zum letzten Fenster|Zieh das Fenster rüber|Stell die Uhr auf Sommerzeit um|Lies mir die Nachrichten vor|Was gibt's Neues?|Welche Woche haben wir?|Wie viele Tage sind es noch bis Weihnachten?" + "|" +
            "Wann ist Ostern?|Rechne 50 Euro in Dollar um|Wie viel sind 10 Meilen in Kilometern?|Schließ ein Fenster|Mach ein Fenster zu|Öffne ein Programm|Öffne zwei Fenster|Öffne drei Tabs|Schließ zwei Tabs|Mach 3 Tabs auf" + "|" +
            "Öffne 1Password|1Password öffnen|Starte 7-Zip|Öffne 7 Zip|7-Zip starten|Öffne 3D Viewer|Öffne Paint 3D|Öffne Microsoft 365|Starte Age of Empires 2|Starte FIFA 23|Öffne Office 365|Öffne ein neues Dokument" + "|" +
            "Öffne einen Ordner|Mach ein Programm zu|Schließ 7-Zip|Mach zwei Screenshots|Schalte ein|Mach das Licht ein|Ich will nicht speichern|Nicht speichern|Bitte nicht schließen|Mach das Fenster nicht zu" + "|" +
            "Schließ das Fenster nicht|Lösch das nicht|Nicht löschen|Speicher das nicht|Mach nicht lauter|Bitte nicht so laut|Nicht drucken|Fahr nicht runter|Klick nicht auf Senden|Ich möchte nicht, dass Chrome geöffnet wird" + "|" +
            "Ich möchte, dass du mich um 5 weckst|Such Hotels in Wien|Suche Schuhe|Kannst du mal googeln, wie das Wetter wird|Tipp mein Passwort ein|Passwort eintippen|Gib mein Passwort ein|Schreib in Word einen Brief" + "|" +
            "Schreib in Großbuchstaben|Schreib dem Chef|Schreib Mama eine WhatsApp|Schreib auf WhatsApp an Lisa Hallo|Schreib den Text ab|Schreib einen Absatz über Hunde|Schreib weiter|Schreib was" + "|" +
            "Mach Chrome auf und such nach Schuhen|Öffne Amazon|Amazon|Öffne meine Mails|Öffne Claude|Öffne den Browser|Browser öffnen|Öffne das Internet|Internet öffnen|Öffne Teams|Rechner|Öffne den Papierkorb|Öffne Notizen" + "|" +
            "Öffne die Seite von der Bahn|Mach die Kamera an|Mach die Kamera aus|Wo ist der Download-Ordner|Wo finde ich die Einstellungen|Wo ist Berlin|Wo ist Peter|Zeig mir Bilder von Katzen|Öffne das Bild|Öffne die Rechnung" + "|" +
            "Such die Rechnung vom Oktober|Öffne das letzte Foto|Zeig mir die Downloads von heute|Alles markieren und löschen|Lösch den Text|Lösch die letzte Zeile|Lösch den Verlauf|Lösch den Browserverlauf|Lösch alle Mails" + "|" +
            "Stell den Wecker eine Stunde später|Erinner mich nächste Woche an den Zahnarzt|Erinner mich beim nächsten Start daran|Erinner mich, wenn ich zu Hause bin|Denk an die Milch|Timer für die Nudeln, 9 Minuten" + "|" +
            "Timer pausieren|Stoppuhr starten|Sag Hallo|Sag mal, wie geht's dir|Sag was|Sag Bescheid, wenn Peter schreibt|Sag Bescheid, wenn es regnet|Sag mir Bescheid, wenn Papa anruft" + "|" +
            "Wenn das Rendern fertig ist, mach den Computer aus|Wenn der Download fertig ist, öffne ihn|Wenn ich Büro sage, was passiert dann|Was macht Arbeitsmodus|Lösch die Routine Arbeitsmodus|Vergiss Arbeitsmodus" + "|" +
            "Merk dir, dass ich Vegetarier bin|Merk dir das|Das passt so|Passt|Alles klar|Na gut|Echt jetzt|Quatsch|So ein Mist|Verdammt|Schönen Abend noch|Schönes Wochenende|Mahlzeit|Gute Besserung|Wie alt bist du|Magst du mich" + "|" +
            "Ich liebe dich|Du bist doof|Bist du eine KI|Wer hat dich gemacht|Öffne ChatGPT im Browser|Mach morgen ein Backup|Mach heute eine Pause|Schreib morgen eine Mail an Peter|Bestell heute zwei Pizzen|Öffne Word ein" + "|" +
            "Öffne Word 2|Öffne ein Word|Öffne ein Word-Dokument|Mach ein Word auf|Mach ein Chrome-Fenster auf|Schließ ein Chrome|Mach ein Pause|Lösch zwei|Geh zu Seite 5|Mach ein Foto|Schalte ein bisschen leiser" + "|" +
            "Wie mache ich einen Screenshot?|Wie stelle ich einen Timer?|Wie schließe ich ein Fenster?|Wie öffne ich Word?|Kann man Chrome schließen, ohne alles zu verlieren?|Warum ist der Ton aus?|Ist der Ton an?" + "|" +
            "Ist Bluetooth an?|Wer hat das Fenster geöffnet?|Wann hat Peter Geburtstag?|Wann macht der Edeka zu?|Was macht die Musik so leise?|Was kostet Photoshop?|Was ist Photoshop?|Was ist Excel?|Was bedeutet Strg+C?" + "|" +
            "Was macht F5?|Was heißt Fenster auf Englisch?|Was heißt speichern auf Türkisch?|Wie heißt das Lied?|Wer singt das?|Wo ist meine Maus?|Wo bin ich?|Mach dir keine Sorgen|Mach dich bereit|Mach schnell|Mach schon" + "|" +
            "Mach weiter|Mach das so wie vorhin|Mach es besser|Mach mir ein Angebot|Mach mir eine Liste mit Einkäufen|Mach eine Tabelle|Mach Platz auf der Festplatte|Mach den Rechner aus|Mach den Computer aus|Mach alles aus" + "|" +
            "Mach aus|Mach zu|Mach auf|Schalt aus|Stell das ab|Dreh das Bild|Stell dir vor, wir hätten frei|Stell mir eine Frage|Stell eine Verbindung her|Zeig mir, wie man ein PDF erstellt|Zeig mir alles|Zeig mir was Schönes" + "|" +
            "Zeig mir die Seite|Lies die Seite vor|Such mir ein Hotel in Wien|Such meinen Schlüssel|Finde den Fehler|Finde Peters Nummer|Suche in meinen Mails nach Rechnung|Suche in der Datei nach Umsatz|Suchen und ersetzen" + "|" +
            "Ersetze alle Punkte durch Kommas|Antworte ja|Antworte mit Ja|Sag ja|Drück auf Ja|Klick auf OK|Klick auf Ja|Klick auf Abbrechen|Klick auf Weiter|Klick oben rechts auf das X|Klick auf das Bild|Klick irgendwohin" + "|" +
            "Klick den Senden-Button|Drück den Speichern-Knopf|Geh auf Kommentare|Öffne Kommentare|Like das Video|Abonnier den Kanal|Kommentier das|Teile das|Lade das runter|Lade die Datei herunter|Lade das Video herunter" + "|" +
            "Installiere Spotify|Deinstallier Spotify|Aktualisiere Windows|Aktualisiere die App|Starte neu|Neu starten|Melde mich ab|Abmelden|Ausloggen|Verschieb das Meeting auf morgen|Verschieb die Datei nach Dokumente" + "|" +
            "Kopier die Datei auf den Desktop|Benenn die Datei um|Neuer Ordner|Erstell einen neuen Ordner|Erstelle ein Word-Dokument|Drucke zwei Seiten|Drucke die Rechnung aus|Scan das Dokument|Mach den Text fett|Zentrier das" + "|" +
            "Mach die Überschrift größer|Füge eine Zeile ein|Füge eine Tabelle ein|Füge das Datum ein|Kopier den Link|Kopier die Adresse|Lies mir das kopierte vor|Kopier das Kennzeichen aus dem Video" + "|" +
            "Ich will den Text selbst auswählen|pr:mach den Clip schneller|Süzül, öffne Chrome und such nach Katzenfutter|Öffne Chrome links und Word rechts|Mach das links und das andere rechts|Mach das Fenster halb so groß" + "|" +
            "Alle Fenster schließen|Tabs schließen|Alle Tabs schließen|Alle anderen Tabs schließen|Zwei Tabs weiter|Letzter Tab|Ganz ruhig|Ganz genau|Ganz klein|Noch einen|Noch eins|Nochmal lauter|Das meinte ich nicht" + "|" +
            "Das war nichts|Das ist mir zu hell|Hell genug|Auf Maximum|Wie laut ist es|Wie hell ist der Bildschirm|wd:das ist mir zu fett|Schreib Hallo und bestell eine Pizza|Schreib mal eine Mail an Anna" + "|" +
            "Schreib bitte Peter, dass ich später komme|Schreib bitte dem Chef|Schreib bitte das|Schreib mal was|Schreib in 5 Minuten bin ich da|Gib mir einen Tipp|Gib Gas|Gib auf|Such auf Google Bilder von Hunden" + "|" +
            "Such in Google Maps nach Tankstellen|YouTube Katzen|Wikipedia Albert Einstein|Google ist langsam|Googles Aktie|Wetter Köln|Wie warm wird es morgen|Regnet es morgen in Bremen|Schneit es|Was ist 5 hoch 2" + "|" +
            "Was sind 3 Kilo in Pfund|Ein halbes Kilo in Gramm|Stell Spotify leiser|Mach Spotify lauter|Spotify leiser|Mach YouTube leiser|Mach Spotify stumm|Spiel Queen|Spiel Queen auf Spotify|Spiel mein Lieblingslied" + "|" +
            "Spiel was von den Beatles|Mach das Mikrofon aus|Mikrofon aus|Hör zu|Hör auf zuzuhören|Hör mir nicht mehr zu|Geh schlafen|Leg dich hin|Sperren|Ist der Papierkorb leer|Wo sind die WLAN-Einstellungen" + "|" +
            "Zeig mir, wo die Bildschirmskalierung ist|Drucker einrichten|Mach die Rechnung auf|Neues Dokument|Neue Datei|Neue Mail|Neuer Termin|Drück dreimal runter|Pfeil nach unten|Bild ab|Leertaste|Drück die Windows-Taste" + "|" +
            "Halt die Umschalttaste gedrückt|Mach Chrome kleiner|Geh online|Geh nach Hause|Geh weg|Verschwinde|Versteck dich|Komm her|Welche Sprachen sprichst du|Sprich Englisch|Sprich lauter|Lies lauter|Red nicht so viel" + "|" +
            "Erklär mir das|Erklär mir Quantenphysik|Mach einen Termin mit Dr. Müller|Lern den Bericht";

        static readonly string[] sentences = {
            "Kannst du mir Spotify starten? => open: Spotify", "Zeig mir mal den Kalender => open: Kalender", "Öffne bitte Word und Excel => open: Word ; open: Excel", "Starte WhatsApp und mach es groß => open: WhatsApp ; window: maximize",
            "Mach das Fenster zu => key: alt+f4", "Hol Chrome nach vorne => target: Chrome ; window: front", "Wechsel zu Spotify => target: Spotify ; window: front", "Geh zurück zu Word => open: Word", "Zeig mir den Desktop => window: desktop",
            "Alles minimieren => window: desktop", "Mach das Fenster größer => window: maximize", "Setz Chrome nach links und Word nach rechts => target: Chrome ; window: left ; open: Word ; window: right",
            "Chrome links, Word rechts => target: Chrome ; window: left ; open: Word ; window: right", "Schieb das Fenster auf den anderen Monitor => window: next-screen", "Halte das Fenster immer oben => window: on-top",
            "Neuer Tab => key: ctrl+t", "Mach einen neuen Tab auf => key: ctrl+t", "Tab zu => key: ctrl+w", "Mach den letzten Tab wieder auf => key: ctrl+shift+t", "Nächster Tab => key: ctrl+tab", "Seite neu laden => key: f5",
            "Lad die Seite neu => key: f5", "Geh eine Seite zurück => key: alt+left", "Such nach Rezepten für Kartoffelsalat => open: https://www.google.com/search?q=Rezepten%20f%C3%BCr%20Kartoffelsalat",
            "Google mal wie alt Angela Merkel ist => open: https://www.google.com/search?q=wie%20alt%20Angela%20Merkel%20ist", "Such auf YouTube nach lustigen Katzen => open: https://www.youtube.com/results?search_query=lustigen%20Katzen",
            "Spiel Musik => key: play", "Mach die Musik aus => key: pause", "Nächstes Lied => key: next", "Überspring das Lied => key: next", "Musik weiter => key: play", "Pausier mal kurz => key: pause", "Mach lauter => key: volumeup x5",
            "Etwas leiser bitte => key: volumedown x2", "Viel zu laut => key: volumedown x5", "Zu leise => key: volumeup x5", "Lautstärke auf fünfzig Prozent => key: volume 50", "Stell den Ton auf 20 => key: volume 20", "Ton aus => key: mute",
            "Mach den Ton wieder an => key: unmute", "Stumm => key: mute", "Mach den Bildschirm heller => system: brightness up", "Es ist zu hell => system: brightness down", "Dreh die Helligkeit runter => system: brightness down",
            "Helligkeit auf 70 Prozent => system: brightness 70", "Wie spät ist es? => say", "Wie viel Uhr haben wir? => say", "Welcher Tag ist heute? => say", "Welches Datum haben wir heute? => say", "Was ist morgen für ein Tag? => say",
            "Wie ist das Wetter? => open: https://www.google.com/search?q=Wetter", "Brauche ich heute einen Regenschirm? => open: https://www.google.com/search?q=Wetter",
            "Wie wird das Wetter morgen in Hamburg? => open: https://www.google.com/search?q=Wetter%20morgen%20in%20Hamburg", "Wie viel Akku habe ich noch? => pc", "Wie voll ist die Festplatte? => pc", "Habe ich noch Speicherplatz? => pc",
            "Bin ich mit dem Internet verbunden? => pc", "Wie ist meine IP-Adresse? => pc", "Seit wann läuft der Computer? => pc", "Sperr den Bildschirm => system: lock", "Schick den Rechner schlafen => system: sleep",
            "Mach den Monitor aus => system: screen-off", "Leer den Papierkorb => system: empty-bin", "Mach einen Screenshot => key: printscreen", "Mach ein Bildschirmfoto => key: printscreen", "Zeig mir den letzten Screenshot => file",
            "Was ist 15 mal 12 => say", "Wie viel sind 20 Prozent von 85 => say", "Rechne 144 geteilt durch 12 => say", "Was macht 3 plus 4 plus 5 => say", "Wurzel aus 81 => say", "Stell einen Timer auf 5 Minuten => remind: 300 seconds",
            "Timer 10 Minuten => remind: 600 seconds", "Stell mir einen Timer für eine Dreiviertelstunde => remind: 2700 seconds", "Eieruhr auf 6 Minuten => remind: 360 seconds", "Weck mich morgen um halb sieben => remind: 2026-03-05 06:30",
            "Stell den Wecker auf 6 Uhr 45 => remind: 2026-03-05 06:45", "Wecker auf Viertel vor acht => remind: 2026-03-05 07:45", "Erinner mich in 20 Minuten an die Wäsche => remind: 1200 seconds | Wäsche",
            "Erinnere mich um 18 Uhr daran, Oma anzurufen => remind: 2026-03-04 18:00 | Oma anrufen", "Erinner mich morgen früh an den Zahnarzt => remind: 2026-03-05 09:00 | Zahnarzt",
            "Erinner mich jeden Tag um 8 an meine Tabletten => remind: 2026-03-05 08:00 day | Meine Tabletten", "Erinner mich am Freitag an die Steuererklärung => remind: 2026-03-06 09:00 | Steuererklärung",
            "Erinner mich heute Abend daran, die Blumen zu gießen => remind: 2026-03-04 19:00 | Blumen gießen", "Erinner mich ans Einkaufen => timers",
            "Erinner mich alle 2 Stunden daran, was zu trinken => remind: every 7200 seconds | Was trinken", "Sag mir in 5 Minuten Bescheid => remind: 300 seconds", "Welche Timer laufen? => timers", "Lösch den Timer => timers",
            "Lösch alle Wecker => timers", "Mach den Wecker aus => timers", "Öffne in 10 Minuten YouTube => later: 600 seconds | öffne YouTube", "Mach um 22 Uhr die Musik aus => later: 2026-03-04 22:00 | Musik anhalten",
            "Speichern => key: ctrl+s", "Speicher das => key: ctrl+s", "Speicher das unter einem neuen Namen => system: save-as", "Kopier das => key: ctrl+c", "Füg das ein => key: ctrl+v", "Schneid das aus => key: ctrl+x",
            "Markier alles => key: ctrl+a", "Rückgängig machen => key: ctrl+z", "Mach das rückgängig => key: ctrl+z", "Druck das aus => key: ctrl+p", "Drucken => key: ctrl+p", "Scroll runter => scroll: down 5", "Weiter runter => scroll: down 5",
            "Ganz nach unten => key: ctrl+end", "Ganz nach oben => key: ctrl+home", "Geh hoch => scroll: up 5", "Drück Enter => key: enter", "Drück Escape => key: esc", "Drück Steuerung S => key: ctrl+s", "Drück Strg C => key: ctrl+c",
            "Drück die Leertaste => key: space", "Klick auf Speichern => click: Speichern", "Klick auf Senden => click: Senden", "Klick mal auf In den Warenkorb => click: In den Warenkorb", "Schreib Hallo Welt => type: Hallo Welt",
            "Schreib: Bis morgen! => type: Bis morgen", "Schreib Hallo und drück Enter => type: Hallo ; key: enter", "Was steht auf dem Bildschirm? => picture", "Kopier den Text aus dem Bild => picture", "Öffne das PDF von gestern => file",
            "Such die Datei Lebenslauf => file", "Öffne die Einstellungen => open: Einstellungen", "Öffne die Bluetooth-Einstellungen => open: ms-settings:bluetooth", "Zeig mir die Druckereinstellungen => open: ms-settings:printers",
            "Sag mir Bescheid, wenn der Download fertig ist => watch: download", "Sag Bescheid, sobald das Video gerendert ist => watch: render", "Meld dich, wenn das hier fertig ist => watch: window", "Was beobachtest du gerade? => watch",
            "Wenn ich Feierabend sage, schließ alles => routine", "Wenn ich Kino sage, mach Netflix auf und den Ton lauter => routine", "Welche Routinen habe ich? => routine", "Schau mir zu => learn", "Hallo Süzül => say", "Moin => say",
            "Servus => say", "Na, wie geht's? => say", "Guten Morgen => say", "Gute Nacht => say", "Danke dir => say", "Danke schön => say", "Super gemacht => say", "Wer bist du? => say", "Was kannst du alles? => say", "Bist du da? => say",
            "Wie heißt du? => say", "Tschüss => say", "Öffne Netflix => open: https://www.netflix.com", "Öffne YouTube => open: https://www.youtube.com", "Spiel das Video ab => key: play", "Video anhalten => key: pause",
            "Diktat => dictation: start", "Ich will diktieren => dictation: start", "Schreib auf, was ich sage => dictation: start", "Mach die Schrift größer => key: ctrl++", "Zoom rein => key: ctrl++", "Zeig mir die Nummern => numbers: show",
            "Kannst du Chrome schließen? => close: Chrome", "Öffne den Editor und schreib Einkaufsliste => open: Editor ; type: Einkaufsliste", "Mach es ein bisschen dunkler => system: brightness down 7", "Fenster nach links => window: left",
            "Mute => key: mute", "Play => key: play", "Pause => key: pause", "Mach ein neues Fenster auf => key: ctrl+n", "Stell einen Wecker => timers", "Erinner mich => say", "Erinner mich daran in einer Stunde => remind: 3600 seconds",
            "Mach ein Lied an => key: play", "Öffne mal Chrome => open: Google Chrome", "Öffne doch mal Chrome => open: Google Chrome", "Mach doch bitte mal Chrome auf => open: Google Chrome", "Mach mal Chrome auf => open: Google Chrome",
            "Mach mal Chrome zu => close: Chrome", "Mach bitte Chrome auf => open: Google Chrome", "Mach mir mal Chrome auf => open: Google Chrome", "Stell mal bitte einen Timer auf 5 Minuten => remind: 300 seconds",
            "Stell mir bitte einen Timer auf 5 Minuten => remind: 300 seconds", "Kannst du mir bitte einen Timer auf 5 Minuten stellen => remind: 300 seconds", "Könntest du bitte die Musik leiser machen => key: volumedown x5",
            "Kannst du das Fenster schließen => key: alt+f4", "Kannst du bitte Word öffnen => open: Word", "Würdest du bitte den Bildschirm sperren => system: lock", "Erinner mich doch bitte um 8 an den Müll => remind: 2026-03-04 20:00 | Müll",
            "Erinnere mich bitte morgen um 9 an das Meeting => remind: 2026-03-05 09:00 | Meeting", "Kannst du mich morgen um 9 an das Meeting erinnern => remind: 2026-03-05 09:00 | Meeting", "Schließ mal das Fenster => key: alt+f4",
            "Mach mal lauter => key: volumeup x5", "Mach mal bitte leiser => key: volumedown x5", "Klick mal auf Speichern => click: Speichern", "Klick bitte auf Speichern => click: Speichern", "Drück mal Enter => key: enter",
            "Drück bitte auf Speichern => click: Speichern", "Schreib mal Hallo => type: Hallo", "Schreib bitte Hallo => type: Hallo", "Schreib bitte Hallo Welt => type: Hallo Welt", "Zeig mir bitte den Desktop => window: desktop",
            "Such bitte nach Hotels in Wien => open: https://www.google.com/search?q=Hotels%20in%20Wien", "Such mal nach Hotels in Wien => open: https://www.google.com/search?q=Hotels%20in%20Wien", "Google Chrome => open: Google Chrome",
            "Google Maps => open: https://www.google.com/maps", "Google Hotels in Wien => open: https://www.google.com/search?q=Hotels%20in%20Wien", "Google Drive öffnen => open: https://drive.google.com",
            "Google mal bitte Pizzeria => open: https://www.google.com/search?q=Pizzeria", "Gib Hallo ein => type: Hallo", "Schreib Hallo in Word => type: Hallo in Word", "Schreib das Wort Haus => type: Haus",
            "Schreib ins Feld Name Peter => type: Name Peter", "Schreib Danke => type: Danke", "Schreib Mama bin gleich da => type: Mama bin gleich da", "Schreib Tschüss und schließ das Fenster => type: Tschüss ; key: alt+f4",
            "Schreib Hallo Welt und speicher das => type: Hallo Welt ; key: ctrl+s", "Tipp Hallo und dann Enter => type: Hallo ; key: enter", "Öffne Word und schreib Hallo => open: Word ; type: Hallo",
            "Öffne Word, schreib Hallo und speicher => open: Word ; type: Hallo ; key: ctrl+s", "Öffne YouTube und such nach Katzen => open: https://www.youtube.com/results?search_query=Katzen",
            "Öffne Chrome und geh auf YouTube => open: Google Chrome ; open: https://www.youtube.com", "Öffne Chrome und dann Spotify => open: Google Chrome ; open: Spotify",
            "Öffne Chrome, Word und Spotify => open: Google Chrome ; open: Word ; open: Spotify", "Mach leiser und dann Pause => key: volumedown x5 ; key: pause", "Pausier die Musik und sperr den PC => key: pause ; system: lock",
            "Öffne Google => open: https://www.google.com", "Öffne Gmail => open: https://mail.google.com", "Öffne ChatGPT => open: https://chatgpt.com", "Öffne Facebook => open: https://www.facebook.com",
            "Öffne Instagram => open: https://www.instagram.com", "Öffne Outlook => open: Outlook", "Öffne den Taschenrechner => open: Rechner", "Öffne die Systemsteuerung => open: Systemsteuerung",
            "Öffne den Task-Manager => open: Task-Manager", "Öffne die Kamera => open: Kamera", "Öffne den Kalender und den Rechner => open: Kalender ; open: Rechner", "Wo ist der Speichern-Knopf => point: Speichern | Hier",
            "Zeig mir, wo Kommentare ist => point: Kommentare | Hier", "Zeig mir das Wetter => open: https://www.google.com/search?q=Wetter", "Zeig mir die Fotos von gestern => file", "Öffne die Datei Budget => file",
            "Öffne die Excel-Tabelle Budget => file", "Öffne den letzten Download => file", "Lösch die Erinnerung an den Müll => say", "Weck mich in 20 Minuten => remind: 1200 seconds", "Weck mich um 7 => remind: 2026-03-05 07:00",
            "Weck mich jeden Morgen um 7 => remind: 2026-03-05 07:00 day", "Weck mich montags bis freitags um 6 Uhr 30 => remind: 2026-03-05 06:30 workday", "Weck mich in 8 Stunden => remind: 28800 seconds",
            "Wecker für morgen früh => remind: 2026-03-05 09:00", "Wecker 6:30 => remind: 2026-03-05 06:30", "Stell den Wecker auf halb acht => remind: 2026-03-05 07:30", "Erinner mich morgen => remind: 2026-03-05 09:00",
            "Erinner mich am 5. März an Mamas Geburtstag => remind: 2026-03-05 09:00 | Mamas Geburtstag", "Erinner mich an Mamas Geburtstag am 5. März => remind: 2026-03-05 09:00 | Mamas Geburtstag",
            "Erinner mich in einer Stunde daran, dass die Pizza fertig ist => remind: 3600 seconds | Dass die Pizza fertig ist", "Erinner mich in zwei Wochen an den TÜV => remind: 1209600 seconds | TÜV",
            "Erinner mich um 14:30 an den Call => remind: 2026-03-04 14:30 | Call", "Erinner mich um drei an den Anruf => remind: 2026-03-04 15:00 | Anruf",
            "Erinner mich um acht Uhr abends an die Tabletten => remind: 2026-03-04 20:00 | Tabletten", "Erinner mich Montag um 10 ans Meeting => remind: 2026-03-09 10:00 | Meeting",
            "Erinner mich daran, morgen um 9 Peter anzurufen => remind: 2026-03-05 09:00 | Peter anrufen", "Erinner mich in 'ner halben Stunde an den Herd => remind: 1800 seconds | Herd",
            "Erinner mich in fünf Minuten an den Tee und mach leiser => remind: 300 seconds | Tee und mach leiser", "Erinner mich bitte in 10 Minuten an die Pizza und öffne YouTube => remind: 600 seconds | Pizza und öffne YouTube",
            "Vergiss nicht, mich um 5 an den Bus zu erinnern => remind: 2026-03-04 17:00 | Bus", "Timer auf eine Stunde => remind: 3600 seconds", "Timer eineinhalb Stunden => remind: 5400 seconds", "Timer 90 Sekunden => remind: 90 seconds",
            "Stell einen Pizza-Timer auf 12 Minuten => remind: 720 seconds | Pizza", "Stell einen Timer => timers", "Timer stoppen => timers", "Wie lange läuft der Timer noch => timers", "Wann klingelt der Wecker => timers",
            "In 20 Minuten Musik aus => later: 1200 seconds | Musik aus", "In einer halben Stunde Bildschirm aus => later: 1800 seconds | Bildschirm aus",
            "In einer Stunde Computer in den Ruhezustand => later: 3600 seconds | Computer in den Ruhezustand", "Um 23 Uhr PC sperren => later: 2026-03-04 23:00 | PC sperren",
            "Morgen um 8 Outlook öffnen => later: 2026-03-05 08:00 | öffne Outlook", "Jeden Morgen um 9 Outlook öffnen => later: 2026-03-05 09:00 day | öffne Outlook", "Mach in 5 Minuten leiser => later: 300 seconds | leiser",
            "Schließ in 10 Minuten Chrome => later: 600 seconds | schließ Chrome", "Öffne um 20 Uhr Netflix => later: 2026-03-04 20:00 | öffne Netflix", "Sag mir um 5 Bescheid => remind: 2026-03-04 17:00",
            "Sag mir in 10 Minuten, dass ich los muss => remind: 600 seconds | Dass ich los muss", "Sag mir, wie spät es ist => say", "Sag mir Bescheid, wenn Chrome zu ist => watch: closed Chrome",
            "Sag mir Bescheid, wenn 50 Prozent erreicht sind => watch: 50%", "Sag Bescheid, wenn da Fertig steht => watch: text Fertig", "Sag Bescheid, wenn die Installation durch ist => watch: window", "Vergiss das Wort Premier => say",
            "Nicht Premier, sondern Premiere => word", "Ich sagte Premiere => word", "Du hast mich falsch verstanden => say", "Lern den Namen Süleyman => word", "Merk dir den Namen Joana => word", "Lern das => learn", "Hilfe => say",
            "Passt schon => say", "Bis morgen => say", "Guten Tag => say", "Schönen guten Tag => say", "Welches Modell bist du => say", "Nimm ChatGPT => brain", "Wechsel zu ChatGPT => brain", "Benutz Claude => brain",
            "Wechsel zu Claude => brain", "Erinner mich an Kapitel 3 => timers", "Erinner mich daran, Seite 12 zu lesen => timers", "Erinner mich morgen daran, zwei Briefe einzuwerfen => remind: 2026-03-05 09:00 | Zwei Briefe einwerfen",
            "Erinner mich daran, morgen zwei Briefe einzuwerfen => remind: 2026-03-05 09:00 | Zwei Briefe einwerfen", "Erinner mich daran, jeden Tag 2 Liter Wasser zu trinken => remind: 2026-03-05 09:00 day | 2 Liter Wasser trinken",
            "Erinner mich morgen an 3 Dinge => remind: 2026-03-05 09:00 | 3 Dinge", "Erinner mich morgen 9 an den Müll => remind: 2026-03-05 09:00 | Müll",
            "Erinner mich morgen ein Paket abzuholen => remind: 2026-03-05 09:00 | Ein Paket abholen", "Erinner mich daran, heute ein Brot zu kaufen => timers", "Erinner mich daran, ein Brot zu kaufen => timers",
            "Erinner mich daran, drei Eier zu kaufen => timers", "Erinner mich daran, am Freitag eine Torte zu kaufen => remind: 2026-03-06 09:00 | Eine Torte kaufen", "Öffne Photoshop 2027 => open: Adobe Photoshop 2027",
            "Öffne Premiere Pro 2027 => open: Adobe Premiere Pro 2027", "Mach eine Pause => key: pause", "Mach mal eine Pause => key: pause", "Wecker 7 => remind: 2026-03-05 07:00", "Wecker auf 7 => remind: 2026-03-05 07:00",
            "Weck mich um eins => remind: 2026-03-05 13:00", "Weck mich morgen 7 Uhr => remind: 2026-03-05 07:00", "Morgen 7 Uhr wecken => remind: 2026-03-05 07:00", "9 Uhr Chrome öffnen => later: 2026-03-04 21:00 | öffne Chrome",
            "Halb neun Chrome öffnen => later: 2026-03-04 20:30 | öffne Chrome", "Mach um eins Chrome auf => later: 2026-03-05 13:00 | öffne Chrome", "Mach um ein Uhr Chrome auf => later: 2026-03-05 13:00 | öffne Chrome",
            "Öffne Chrome um 3 => later: 2026-03-04 15:00 | öffne Chrome", "Öffne Chrome um halb drei => later: 2026-03-04 14:30 | öffne Chrome", "Spiel ein Lied => key: play", "Mach ein Foto vom Bildschirm => key: printscreen",
            "Schalte den Ton ein => key: unmute", "Schalte die Musik ein => key: play", "Mach den Bildschirm ein bisschen heller => system: brightness up 7", "Klick doppelt auf Dateiname => double: Dateiname",
            "Klick mit rechts auf Dateiname => right: Dateiname", "Klick auf den Senden-Button => click: Senden", "Wähl Kommentare aus => click: Kommentare", "Geh zum Tab Kommentare => click: Kommentare", "Gefällt mir => say",
            "Klick auf Gefällt mir => click: Gefällt mir", "Mach die Schrift kleiner => key: ctrl+-", "Füge die Nummer 2 ein => paste: 2", "Füge das Vorletzte ein => paste: previous", "Füge ein, was ich gerade kopiert habe => key: ctrl+v",
            "Was habe ich kopiert => copies", "Leere die Zwischenablage => copies", "Kopier alles => key: ctrl+a ; key: ctrl+c", "Lies den Text im Bild vor => picture", "Was steht in dem Bild => picture",
            "Kopier die Telefonnummer aus dem Bild => picture", "pr:hier schneiden => key: Ctrl+K", "pr:schneide hier => key: Ctrl+K", "pr:lösch den Clip => key: Delete", "pr:lösch die Lücke => menu: Sequence > Close Gap",
            "pr:zoom rein => menu: Sequence > Zoom In", "pr:abspielen => key: K ; key: L", "pr:zum Anfang => key: home", "pr:10 Frames vor => key: Right x10", "pr:exportier das => key: Ctrl+M", "pr:speicher das Projekt => key: ctrl+s",
            "pr:Ripple-Werkzeug => key: B", "pr:füg einen Übergang ein => key: Ctrl+D", "ps:neue Ebene => pc", "ps:Hintergrund entfernen => pc", "ps:entfern den Hintergrund => pc", "ps:Auswahl aufheben => key: Ctrl+D",
            "ps:rückgängig => key: ctrl+z", "yt:spul 10 Sekunden vor => key: L", "yt:10 Sekunden zurück => key: J", "yt:Vollbild => key: f11", "yt:Untertitel an => key: C", "yt:nächstes Video => key: next", "yt:schneller => key: Shift+.",
            "yt:Pause => key: pause", "wd:mach das fett => on: Fett", "wd:fett => on: Fett", "wd:zentrieren => on: Zentriert", "xl:neues Blatt => key: Shift+F11", "xl:Zeile auswählen => key: Shift+Space", "ex:neuer Ordner => key: Ctrl+Shift+N",
            "ex:umbenennen => key: F2", "vs:geh zu Zeile 20 => key: Ctrl+G ; type: 20\\n", "Süzül, mach die Musik lauter => key: volumeup x5", "Hey Süzül, wie spät ist es => say",
            "Öffne Chrome und setz es nach links => open: Google Chrome ; window: left", "Stell Chrome und Word nebeneinander => open: Word ; arrange: Chrome | Word", "Fenster auf den anderen Bildschirm => window: next-screen",
            "Fenster maximieren => window: maximize", "Vollbild => key: f11", "Fenster schließen => key: alt+f4", "Diesen Tab schließen => key: ctrl+w", "Tab wiederherstellen => key: ctrl+shift+t", "Tab wechseln => key: ctrl+tab",
            "Das war super => say", "Das ist zu laut => key: volumedown x5", "Lauter bitte => key: volumeup x5", "Leiser machen => key: volumedown x5", "Maximale Lautstärke => key: volume 100", "Lautstärke 100 => key: volume 100",
            "Ton auf 0 => key: volume 0", "wd:mach den Text kursiv => on: Kursiv", "wd:zentrier die Überschrift => on: Zentriert", "wd:mach das nicht mehr fett => off: Fett", "wd:Blocksatz => on: Blocksatz",
            "Schreib Brot und Butter => type: Brot und Butter", "Schreib komm rein und mach die Tür zu => type: komm rein und mach die Tür zu", "Schreib Milch, Eier und Mehl => type: Milch, Eier und Mehl",
            "Schreib danke und bis morgen => type: danke und bis morgen", "Schreib Hallo Peter und klick auf Senden => type: Hallo Peter ; click: Senden", "Schreib doch bitte Guten Morgen => type: Guten Morgen",
            "Schreib heute ist Montag => type: heute ist Montag", "Schreib 12345 => type: 12345", "Schreib Punkt => type: Punkt", "Schreib Liebe Frau Müller => type: Liebe Frau Müller",
            "Schreib Sehr geehrte Damen und Herren => type: Sehr geehrte Damen und Herren", "Schreib ich komme um 5 => type: ich komme um 5", "Schreib ich komme morgen um 5 => type: ich komme morgen um 5", "Tippe Hallo Welt => type: Hallo Welt",
            "Tipp bitte Hallo ein => type: Hallo", "Gib bitte 1234 ein => type: 1234", "Gib 42 ein => type: 42", "Such nach Flügen nach Rom => open: https://www.google.com/search?q=Fl%C3%BCgen%20nach%20Rom",
            "Such nach einem Restaurant in der Nähe => open: https://www.google.com/search?q=Restaurant%20in%20der%20N%C3%A4he", "Such im Internet nach Büchern => open: https://www.google.com/search?q=B%C3%BCchern",
            "Such auf YouTube Musik => open: https://www.youtube.com/results?search_query=Musik", "Such auf Wikipedia nach Goethe => open: https://de.wikipedia.org/w/index.php?search=Goethe",
            "Schlag Photosynthese auf Wikipedia nach => open: https://de.wikipedia.org/w/index.php?search=Photosynthese", "Google Übersetzer => open: https://translate.google.com", "Google Kalender öffnen => open: https://calendar.google.com",
            "Wetter in Köln => open: https://www.google.com/search?q=Wetter%20in%20K%C3%B6ln", "Wie ist das Wetter in Zürich => open: https://www.google.com/search?q=Wetter%20in%20Z%C3%BCrich", "Rechne 7 mal 8 => say",
            "Was ist 10 minus 3 => say", "Zwei plus zwei => say", "Zwei mal drei plus vier => say", "100 durch 7 => say", "Wie viel ist 19 Prozent von 250 => say", "19 Prozent von 250 => say", "Halbe Lautstärke => key: volume 50",
            "Lautstärke ein bisschen runter => key: volumedown x2", "Lautstärke hoch => key: volumeup x5", "Mach den Ton ein bisschen lauter => key: volumeup x2", "Mach die Musik ein kleines bisschen leiser => key: volumedown x2",
            "Mach die Musik auf 30 Prozent => key: volume 30", "Mach die Musik wieder an => key: play", "Öffne Spotify und spiel Musik => open: Spotify ; key: play", "Öffne Spotify und mach lauter => open: Spotify ; key: volumeup x5",
            "Lied zurück => key: previous", "Vorheriges Lied => key: previous", "Nächster Song bitte => key: next", "Weiter zum nächsten Lied => key: next", "Schlaf gut => say", "Computer schlafen legen => system: sleep",
            "PC in den Standby => system: sleep", "Bildschirm sperren => system: lock", "Windows sperren => system: lock", "Desktop zeigen => window: desktop", "Papierkorb leeren => system: empty-bin",
            "Leer bitte den Papierkorb => system: empty-bin", "Öffne die WLAN-Einstellungen => open: ms-settings:network-wifi", "WLAN-Einstellungen => open: ms-settings:network-wifi",
            "Einstellungen für den Drucker => open: ms-settings:printers", "Windows Update => open: ms-settings:windowsupdate", "Such nach Updates => open: ms-settings:windowsupdate", "Mach den Rechner auf => open: Rechner",
            "Mach die Kamera auf => open: Kamera", "Mach die Fotos auf => open: Fotos", "Öffne Fotos => open: Fotos", "Öffne den Explorer => open: Datei-Explorer", "Öffne den Datei-Explorer und geh zu Downloads => pc",
            "Öffne Editor => open: Editor", "Öffne ein neues Fenster => key: ctrl+n", "Neues Fenster => key: ctrl+n", "Strg C => key: ctrl+c", "Strg und C => key: ctrl+c", "Strg Umschalt Escape => key: ctrl+shift+esc", "Alt F4 => key: alt+f4",
            "Alt Tab => key: alt+tab", "Drück Alt F4 => key: alt+f4", "Drück Strg und Z => key: ctrl+z", "Drück F5 => key: f5", "Drück zweimal die Tabtaste => key: tab x2", "Enter => key: enter", "Escape => key: esc",
            "Minimier das => window: minimize", "Maximier Chrome => target: Chrome ; window: maximize", "Chrome minimieren => target: Chrome ; window: minimize", "Chrome in den Vordergrund => target: Chrome ; window: front",
            "Bring Spotify nach vorne => target: Spotify ; window: front", "Zeig mir Chrome => target: Chrome ; window: front", "Zeig Spotify => target: Spotify ; window: front", "Geh zu Spotify => open: Spotify",
            "Geh auf YouTube => open: https://www.youtube.com", "Geh zu youtube.com => open: https://youtube.com", "Öffne deine Einstellungen => say", "Merk dir, was ich jetzt mache => learn", "Schau mir jetzt zu und lern es => learn",
            "Ich zeig dir jetzt, wie das geht => learn",
        };
    }
}
