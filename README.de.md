<p align="center"><a href="README.md">English</a> · <a href="README.tr.md">Türkçe</a> · <b>Deutsch</b> · <a href="README.zh-CN.md">中文</a></p>

<p align="center"><img src="assets/suzul.svg" width="84" alt=""></p>
<h1 align="center">Süzül</h1>
<p align="center"><b>Sag es, der Rest gleitet von selbst.</b><br>Ein kostenloser Assistent für den Windows-Desktop, der auf Sprache und Text hört. Er öffnet Programme,<br>klickt, tippt und zeigt dir, wo etwas ist.</p>

<p align="center"><a href="https://github.com/mustafakayaci/suzul/releases/latest"><img src="docs/images/download.de.png" width="300" alt="Für Windows herunterladen"></a></p>

<p align="center">
  <a href="https://github.com/mustafakayaci/suzul/actions/workflows/build.yml"><img src="https://github.com/mustafakayaci/suzul/actions/workflows/build.yml/badge.svg" alt="Build"></a>
  <a href="LICENSE"><img src="https://img.shields.io/badge/Lizenz-nicht%20kommerziell-0E5C57" alt="Lizenz: kostenlos für den privaten Gebrauch, PolyForm Noncommercial"></a>
  <img src="https://img.shields.io/badge/Windows-10%20%7C%2011-0E5C57" alt="Windows 10 und 11">
  <a href="SECURITY.md"><img src="https://img.shields.io/badge/Telemetrie-keine-0E5C57" alt="Keine Telemetrie"></a>
</p>

<p align="center"><picture>
  <source media="(prefers-reduced-motion: reduce) and (prefers-color-scheme: dark)" srcset="docs/images/hero-dark.png">
  <source media="(prefers-reduced-motion: reduce)" srcset="docs/images/hero-light.png">
  <source media="(prefers-color-scheme: dark)" srcset="docs/images/hero-dark.gif">
  <img src="docs/images/hero-light.gif" alt="Jemand fragt auf Englisch, wo die Bildschirmskalierung ist. Süzül öffnet die Einstellungen, zeichnet einen Pfeil zu der Stelle und antwortet auf einer kleinen Karte. Dann soll es auf das Nachtlicht klicken: Der Zeiger gleitet zum Schalter, und der Bildschirm bekommt warme Farben.">
</picture><br><sub>Keine Aufnahme: gezeichnet vom Code, mit dem Süzül auch sonst zeichnet, mit den gemessenen Wartezeiten.</sub></p>

*Süzül* ist Türkisch und heißt „gleite“. Das z klingt wie das s in „Sonne“, betont wird das zweite ü. Was Süzül kennt, erledigt es sofort. Bei allem anderen fragt es **deine eigene Claude-App**, ganz ohne API-Schlüssel. Du kannst auch [deinen ChatGPT-Plan, einen eigenen Schlüssel oder ein Modell auf deinem PC](#ein-gehirn-wählen) nehmen.

Die Bilder hier sind auf Englisch, Süzül selbst spricht auch Deutsch.

## Ein kurzer Rundgang

<table>
<tr>
<td width="50%" valign="top"><picture><source media="(prefers-color-scheme: dark)" srcset="docs/images/mouse-dark.png"><img src="docs/images/mouse.png" alt="Der Mauszeiger gleitet zur Schaltfläche zum Speichern"></picture><br><b>Es bedient die Maus.</b> Sag oder tipp „Klick auf Speichern“. Der echte Zeiger gleitet hin und klickt.</td>
<td width="50%" valign="top"><picture><source media="(prefers-color-scheme: dark)" srcset="docs/images/card-dark.png"><img src="docs/images/card.png" alt="Eine Karte mit der Antwort unter dem Text eines offenen Fensters"></picture><br><b>Es antwortet da, wo Platz ist.</b> Die Karte erscheint dort, wo sie am wenigsten verdeckt, und geht von selbst wieder.</td>
</tr>
<tr>
<td valign="top"><picture><source media="(prefers-color-scheme: dark)" srcset="docs/images/learn-dark.png"><img src="docs/images/learn.png" alt="Die Karte zählt vier vorgemachte Schritte auf und fragt nach einem Namen"></picture><br><b>Schau mir zu und lern.</b> Mach eine Aufgabe einmal vor und gib ihr einen Namen. Danach reicht der Name.</td>
<td valign="top"><picture><source media="(prefers-color-scheme: dark)" srcset="docs/images/done-dark.png"><img src="docs/images/done.png" alt="Eine Karte meldet: Das Rendern ist fertig"></picture><br><b>Es sagt Bescheid, wenn etwas fertig ist.</b> Downloads, Rendern, Kopieren. „Fertig“ sagt es nur, wenn es einen Beleg dafür hat.</td>
</tr>
<tr>
<td valign="top"><picture><source media="(prefers-color-scheme: dark)" srcset="docs/images/text-dark.png"><img src="docs/images/text.png" alt="Ein Rahmen um den Text eines Plakats und derselbe Text auf einer Karte"></picture><br><b>Es liest Text in Bildern.</b> Im Foto, im Video, überall auf dem Bildschirm. Das Lesen übernimmt Windows, auf deinem PC.</td>
<td valign="top"><picture><source media="(prefers-color-scheme: dark)" srcset="docs/images/numbers-dark.png"><img src="docs/images/numbers.png" alt="Nummern auf den Schaltflächen eines Zeichenprogramms"></picture><br><b>Es findet auch Knöpfe ohne Namen.</b> Sag „Zeig die Nummern“ und dann „Klick auf die 5“.</td>
</tr>
</table>

**Es fragt vorher.** Bevor Süzül auf etwas klickt, das sendet, löscht oder bezahlt, braucht es dein Ja. <kbd>Esc</kbd> stoppt alles.

<picture><source media="(prefers-color-scheme: dark)" srcset="docs/images/ask-dark.png"><img src="docs/images/ask.png" alt="Bevor Süzül in einer Mail auf Senden klickt, fragt es. Ohne Antwort passiert nichts."></picture>

**Es hat Charakter.** Der Ball auf der Leiste spielt vor, was Süzül gerade macht. Du hast die Wahl zwischen drei Figuren und dem schlichten Ball. Um Weihnachten und Neujahr trägt er eine Mütze.

<img src="docs/images/characters.gif" alt="Vier Figuren beim Tippen, Surfen, Suchen, Fragen und Freuen">

## Installieren

<p align="center"><img src="docs/images/setup.gif" width="640" alt="Das Setup-Fenster: Sprache wählen, auf Installieren klicken, und der Ball trägt Süzül hinein"></p>

1. Lade **Suzul-Setup** bei den [Releases](https://github.com/mustafakayaci/suzul/releases/latest) herunter.
2. Öffne es, wähl deine Sprache und klick auf **Installieren**. Administratorrechte sind nicht nötig.
3. Süzül steht jetzt oben auf deinem Bildschirm. Drück <kbd>Strg</kbd>+<kbd>Alt</kbd>+<kbd>Leertaste</kbd> und tipp, oder <kbd>Strg</kbd>+<kbd>Alt</kbd>+<kbd>S</kbd> und sprich.

Die einfachen Befehle gehen sofort. Für alles andere klick in der Leiste auf **Verbinden**. Wie es weitergeht, steht unter [Ein Gehirn wählen](#ein-gehirn-wählen).

**Du hast einen Mac?** Für macOS 14 und neuer gibt es eine Testversion: [Süzül auf dem Mac](docs/mac.md) (Englisch).

> [!NOTE]
> Die Dateien sind nicht signiert, denn ein Zertifikat kostet jedes Jahr Geld. Windows meldet deshalb wahrscheinlich: „Der Computer wurde durch Windows geschützt“. Wenn du der Quelle vertraust, klick auf **Weitere Informationen** und dann auf **Trotzdem ausführen**. Ob jemand die Datei verändert hat, siehst du, wenn du sie mit `SHA256SUMS` auf derselben Seite vergleichst:
> `Get-FileHash .\Suzul-Setup-*.exe`

Aktualisieren, entfernen und ohne Fenster installieren: [docs/SETUP.md](docs/SETUP.md) (auf Englisch).

## Sag zum Beispiel

| Du sagst oder tippst | Was passiert |
|---|---|
| „Öffne den Rechner“, „ein bisschen leiser“, „Sperr den Bildschirm“ | Geht sofort, ohne Claude |
| „45 mal 12“, „Wie spät ist es?“, „Akkustand“ | Die Antwort steht auf der Karte |
| „Erinner mich in einer halben Stunde daran, den Herd auszumachen“ | Meldet sich, wenn es so weit ist, auch nach einem Neustart |
| „Wenn das Rendern fertig ist, schließ Premiere“ | Sieht ab und zu nach und macht es, sobald alles durch ist |
| „Öffne jeden Tag um 9 Chrome“ | Sagt es fünf Sekunden vorher an, <kbd>Esc</kbd> bricht ab |
| „Stell Chrome und Word nebeneinander“ | Ordnet die Fenster an, „rückgängig“ stellt sie zurück |
| „Öffne das PDF, das ich gestern heruntergeladen habe“ | Findet die Datei oder fragt, welche du meinst |
| „Verschieb die PDFs auf dem Desktop in den Ordner Rechnungen“, „Räum meinen Desktop auf“ | Zeigt, was es verschieben würde, und fragt vorher. „Leg die Dateien zurück“ macht es rückgängig |
| „Füg meine Unterschrift ein“ | Schreibt einen Text, den du einmal gespeichert hast |
| „Wenn ich Arbeitsmodus sage, öffne Chrome und Spotify“ | Später reicht „Arbeitsmodus“ |

<details>
<summary><b>Mehr Beispiele</b></summary>

| Du sagst oder tippst | Was passiert |
|---|---|
| „Schreib ein kurzes Dankeschön in den Editor“ | Claude plant, Süzül tippt |
| „Zeig mir, wo die Bildschirmskalierung ist“ | Öffnet die Einstellung und zeichnet einen Pfeil dorthin |
| Text markieren, dann „Übersetz das ins Türkische“ | Setzt die Übersetzung an seine Stelle |
| „Kopier den Text aus diesem Bild“ | Macht richtigen Text daraus |
| „Füg ein, was ich davor kopiert habe“ | Merkt sich deine letzten 50 Kopien, bis Süzül beendet wird |
| „Teil den Befehl Wochenbericht“ | Macht eine Datei daraus. Wer sie bekommt, sieht vorher jeden Schritt |
| „10 Sekunden vor“ bei YouTube, „hier schneiden“ in Premiere | Gibt den Befehl im Programm, in dem du gerade bist. „Was kann ich hier sagen?“ zeigt die Liste |
| „Diktat starten“ | Schreibt am Cursor mit, was du sagst |
| „Das war falsch“ | Vergisst, was es falsch gelernt hat |

</details>

## Ein Gehirn wählen

Über alles, was Süzül nicht kennt, denkt ein Gehirn nach. Solange du nichts anderes wählst, ist das deine Claude-App. Die Auswahl findest du unter **Einstellungen → Süzüls Gehirn**.

<picture><source media="(prefers-color-scheme: dark)" srcset="docs/images/brains-dark.png"><img src="docs/images/brains.png" alt="Die Einstellungsseite mit den vier Gehirnen: deine Claude-App, ChatGPT, dein eigener Schlüssel, das Modell auf deinem PC"></picture>

| Gehirn | So fängst du an | Was es kostet |
|---|---|---|
| **Deine Claude-App** (Standard) | In der Leiste auf **Verbinden** klicken | Wird auf dein Claude-Abo angerechnet |
| **ChatGPT** | Ist Codex von OpenAI auf deinem PC, wird dessen Anmeldung verwendet. Sonst klick auf **Continue with ChatGPT** | Wird auf deinen ChatGPT-Plan angerechnet. An dein Guthaben geht es nur, wenn du es erlaubst |
| **Dein eigener Schlüssel**: OpenAI, Anthropic, Gemini, OpenRouter | Schlüssel einfügen, auf **Speichern** klicken | Den Preis des Dienstes. Nach 200 Anfragen am Tag hört Süzül auf, die Zahl kannst du ändern |
| **Das Modell auf deinem PC** | Auf **Suchen** klicken, während Ollama oder LM Studio läuft | Nichts. Wie schnell es geht, hängt von deinem PC ab |

Wenn ein Dienst nicht antwortet, sagt Süzül es dir. Von sich aus wechselt es nie zu einem anderen. Du kannst auch sagen: „Wechsle zu ChatGPT“, „Wechsle zu Claude“ oder „Welches Gehirn benutzt du?“.

<details>
<summary><b>Mehr zu Claude</b></summary>

**Verbinden** öffnet Claude, der Text steht schon im Feld, und du sendest ihn. Dieser letzte Klick bleibt bei dir, denn Claude sendet nie von selbst einen Text, der von außen kommt.

Mit dem Plugin wird daraus ein einziger Satz. Installiere es im Tab **Code** der Claude-App oder in Claude Code:

```
/plugin marketplace add mustafakayaci/suzul
/plugin install suzul@suzul
```

Danach sagst du nur noch: **„Verbinde dich mit Süzül“**. Wenn der Punkt in der Leiste ausgefüllt ist, kann es losgehen.

Nach etwa fünf Minuten ohne Befehl schläft Claude: Es bleibt verbunden und verbraucht nichts von deinem Abo. Dein nächster Befehl weckt es, das dauert ein paar Sekunden. Wenn du Süzül neu startest, bleibt die Verbindung bestehen. Schließt du Claude oder diese Sitzung, ist sie zu Ende.

</details>

<details>
<summary><b>Mehr zu ChatGPT</b></summary>

Es gibt zwei Wege. Welchen du nimmst, stellst du in den Einstellungen in der Zeile **Weg** ein.

- **Mit Codex.** Süzül fragt Codex, das eigene Programm von OpenAI, und Codex bewahrt die Anmeldung auf. Ist Codex auf deinem PC, nimmt Süzül diesen Weg. Wenn nicht, lädt Süzül es nicht herunter, sondern zeigt dir [die Installationsseite von OpenAI](https://learn.chatgpt.com/docs/codex/cli). Süzül startet Codex nur, wenn es eine gültige Signatur von OpenAI trägt, und Codex kann hier nichts weiter tun als antworten. Ist Codex mit einem API-Schlüssel angemeldet, nimmt Süzül es nicht, denn das würde extra kosten. Der Schalter **Schneller** verbraucht mehr von deinem Plan und ist zuerst aus. Ist dein Plan aufgebraucht, hört Süzül auf und sagt es dir. An dein Guthaben geht es nur, wenn du **Auch mein Guthaben nutzen** einschaltest.
- **Direkt.** Süzül verbindet sich selbst mit OpenAI. OpenAI bietet das noch als Vorschau an: Vielleicht ist es nicht für jeden Plan, jedes Firmenkonto und jedes Land offen.

Gehört dein Konto einer Firma oder Schule, entscheidet dort der Administrator, ob der Plan hier verwendet werden darf.

</details>

## Datenschutz in sechs Zeilen

- **Deine Stimme bleibt auf deinem PC.** Dort wird sie zu Text, aufbewahrt wird sie nicht.
- **Was Süzül selbst kennt, geht nirgendwohin.** Nur die übrigen Befehle gehen an das Gehirn, das du gewählt hast: deine Worte, der Titel des Fensters und die Namen von allem, was zu sehen ist, ohne E-Mail-Adressen.
- **Ein Bild des Fensters** geht nur mit, wenn das Gehirn eins braucht, um deinen Befehl auszuführen.
- **Kein Server, kein Konto, keine Telemetrie.** Bevor ein neuer Dienst dein erstes Wort bekommt, nennt Süzül die Firma und wartet auf dein Ja.
- **Einmal am Tag sieht es nach einer neuen Version** auf seiner GitHub-Seite. Über dich geht nichts mit, installiert wird nichts, und du kannst es abschalten.
- **Es schaut weg** bei Passwortfeldern, bei privaten Browserfenstern, während du ihm etwas zeigst, und bei jedem Programm, das du blockierst.

Die ganze Tabelle steht in [SECURITY.md](SECURITY.md) (auf Englisch).

## Wie schnell ist das?

Gemessen auf einem Laptop mit Windows 11 (i7-13620H), vom Befehl bis zum Ende der Aufgabe.

| Aufgabe | Zeit |
|---|---|
| Was Süzül selbst kennt | 0,05–0,7 s |
| Eine Aufgabe, die es schon einmal gemacht hat | etwa 0,2 s |
| Eine neue Aufgabe, mit Claude Sonnet | 2,0–2,6 s |
| Rund zehn neue Aufgaben, mit ChatGPT über Codex | 1,4–4,6 s |
| Aufgaben, für die ein Bild des Fensters nötig ist | 10 s und mehr |

Die Zahlen stammen aus wenigen Durchläufen. Wie schnell Claude und ChatGPT sind, hängt vom Tag und von deinem Abo ab. Die anderen Gehirne sind noch nicht gemessen.

## Vier Sprachen

Süzül spricht und versteht Englisch, Türkisch, Deutsch und Chinesisch. Die Sprache wählst du beim Installieren oder später unter **Einstellungen → Allgemein**.

<picture><source media="(prefers-color-scheme: dark)" srcset="docs/images/languages-dark.png"><img src="docs/images/languages.png" alt="Dieselbe Erinnerung auf Englisch, Türkisch, Deutsch und Chinesisch"></picture>

## Fragen

<details>
<summary><b>Geht es auch ohne Claude?</b></summary>

Ja. Alles, was Süzül selbst kennt, funktioniert ganz ohne Gehirn: Programme, Fenster, Ton, Dateien, Erinnerungen, Rechnen und deine eigenen Befehle.

</details>
<details>
<summary><b>Hört es die ganze Zeit zu?</b></summary>

Nein. Es hört zu, wenn du <kbd>Strg</kbd>+<kbd>Alt</kbd>+<kbd>S</kbd> drückst oder auf das Mikrofon klickst. Soll es weiter zuhören, kannst du das einschalten, auf Wunsch so, dass es nur auf seinen Namen reagiert.

</details>
<details>
<summary><b>Und wenn es etwas falsch macht?</b></summary>

<kbd>Esc</kbd> stoppt es, „rückgängig“ nimmt zurück, was sich zurücknehmen lässt, und nach „Das war falsch“ vergisst es, was es gelernt hat.

</details>
<details>
<summary><b>Es versteht einen Namen falsch.</b></summary>

Sag: „Wenn ich ‚premier‘ sage, meine ich Premiere“. Das kleine Sprachmodell, das dabei ist, ist schnell, überhört aber manches. Ein besseres Whisper-Modell kannst du unter **Einstellungen → Spracheingabe** wählen.

</details>
<details>
<summary><b>Was kostet es?</b></summary>

Für den privaten Gebrauch ist Süzül kostenlos. Ein Gehirn läuft über dein eigenes Abo oder deinen eigenen Schlüssel.

</details>
<details>
<summary><b>Kann ich die Leiste verschieben?</b></summary>

Zieh sie, wohin du willst, oder setz sie unter **Einstellungen → Allgemein** nach unten.

</details>
<details>
<summary><b>Wie werde ich es wieder los?</b></summary>

Windows-Einstellungen → Apps → Süzül → Deinstallieren. Dabei fragt es, ob deine Einstellungen bleiben sollen. Sie liegen in `%USERPROFILE%\.suzul`.

</details>

## Was noch nicht so gut geht

- **Die Spracheingabe haben bisher kaum Menschen ausprobiert.** Mit deiner Aussprache, deinem Raum und deinem Mikrofon kann es anders laufen als bei uns.
- **Deutsch und Chinesisch sind neu.** Übersetzt und gegengelesen hat eine KI, noch kein Muttersprachler, und im Alltag hat sie noch niemand benutzt. Die Befehle bestehen die automatischen Tests. Klingt etwas schief, sag uns bitte Bescheid. Einen Satz, den Süzül nicht kennt, gibt es an das Gehirn weiter.
- **Befehle für Adobe-Programme** folgen den voreingestellten Tastenkürzeln und sind in den echten Programmen noch nicht ausprobiert. Hast du deine Kürzel geändert, schalte sie unter **Einstellungen → Maus und Tempo** aus.
- **API-Schlüssel, ein Modell auf deinem PC und die direkte Anmeldung bei ChatGPT** bestehen die automatischen Tests, liefen aber noch nicht mit echten Konten. ChatGPT über Codex wurde mit einem Business-Konto ausprobiert.
- **Die Gehirne sehen kein laufendes Bild.** Sie schauen Schritt für Schritt hin. Spiele, Zeichnen und alles, was sich schnell ändert, geht deshalb langsam.
- **Gefährliche Schaltflächen erkennt Süzül an ihrem Namen.** Ein ungewöhnlicher Name oder ein bloßes Symbol kann durchrutschen. Bleib in der Nähe, wenn es darauf ankommt.
- **Programme, die als Administrator laufen,** kann Süzül nicht bedienen. Windows lässt das nicht zu.
- **Eine vorgemachte Aufgabe** bricht ab und meldet sich, wenn sie nicht findet, was sie braucht. Welche Seite im Browser offen war, weiß sie nicht. Fang deshalb damit an, die Seite zu öffnen.
- **Wenn du Süzül beendest,** vergisst es, was es gerade beobachtet hat. Erinnerungen und geplante Befehle bleiben. Was der PC verschlafen hat, wird nicht nachgeholt, sondern nur gemeldet.
- **Entstanden ist es unter Windows 11, und dort wird es auch benutzt.** Windows 10 sollte gehen, ist aber wenig ausprobiert.

## Selbst bauen

Du brauchst nichts außer Windows. Der Compiler gehört dazu, Pakete gibt es keine. Der erste Teil der Zeile holt die Spracherkennung (224 MB).

```powershell
.\scripts\get-voice.ps1 -Download; .\build.ps1 -Tests; .\dist\Suzul.exe
```

## Mitmachen

Am meisten hilft es, wenn du meldest, was Süzül falsch verstanden hat: [Schreib uns](https://github.com/mustafakayaci/suzul/issues/new/choose), was du gesagt hast und was passiert ist.

**Bring deine Sprache mit!** Es sind drei Textdateien, programmieren musst du nicht. Wie es geht, steht in [lang/README.md](lang/README.md). Für alles andere ist [CONTRIBUTING.md](CONTRIBUTING.md) der Anfang (beides auf Englisch).

## Lizenz und Namen

[PolyForm Noncommercial 1.0.0](LICENSE): **kostenlos für den privaten Gebrauch, nicht für kommerzielle Zwecke.** Du darfst Süzül für dich selbst, zum Lernen und für Hobbyprojekte benutzen, lesen, verändern und weitergeben. Auch Schulen, gemeinnützige Vereine und öffentliche Einrichtungen dürfen es benutzen. Verkaufen, in etwas Verkauftes einbauen oder in einem Unternehmen für die Arbeit einsetzen darfst du es nicht.

Die Teile von anderen behalten ihre eigenen Lizenzen. Die Erkennung, ob jemand spricht, stammt in angepasster Form aus [Opensky](https://github.com/saadkamal/opensky), und aus Sprache wird Text mit [whisper.cpp](https://github.com/ggml-org/whisper.cpp). Mehr dazu in [THIRD-PARTY.md](THIRD-PARTY.md).

Süzül ist kein Produkt von Anthropic, OpenAI, Google, OpenRouter, Adobe oder Microsoft, und keine dieser Firmen hat es geprüft oder empfohlen. Claude, ChatGPT, Gemini, Premiere, Windows und die anderen Namen gehören ihren Inhabern.
