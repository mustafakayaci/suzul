// What Windows itself has to know of a language: a voice that reads aloud, letters in pictures, spelling. It has them for the languages that were added in its settings;
// where one is missing, the user is told where to get it, instead of an English voice that reads German.
using System;
using System.Runtime.InteropServices;
using Windows.Globalization;
using Windows.Media.Ocr;
using Windows.Media.SpeechSynthesis;

namespace Suzul
{
    static class WindowsParts
    {
        // The tests put their own answers here. The argument is a region such as "de-DE".
        internal static Func<string, bool> HasVoice = delegate(string region) { try { return Speaker.VoiceFor(region) != null; } catch (COMException e) { ErrorLog.Write("voices", e); return false; } };
        internal static Func<string, bool> HasReading = delegate(string region) { try { return OcrEngine.IsLanguageSupported(new Language(region)); } catch (COMException) { return false; } catch (TypeLoadException) { return false; } };

        /// <summary>Does this language need letters of its own, so that a recognition made for another one sees nothing but wrong ones?</summary>
        internal static bool OwnLetters { get { foreach (TongueInfo t in Tongue.All) if (t.Code == Settings.Current.Language) foreach (char c in t.Name) if (c > 0x24F) return true; return false; } }

        /// <summary>null: there is a voice for the chosen language.</summary>
        public static string NoVoice
        {
            get { return HasVoice(Settings.Culture.Name) ? null : Settings.L("Windows'ta bu dil için bir okuma sesi yok, o yüzden cevaplar sessiz kalır. Ayarlar > Zaman ve dil > Konuşma sayfasından ekleyebilirsin.", "Windows has no voice for this language, so answers stay silent. You can add one in Settings > Time & language > Speech."); }
        }
        /// <summary>null: Windows reads this language in pictures.</summary>
        public static string NoReading
        {
            get { return HasReading(Settings.Culture.Name) ? null : Settings.L("Windows resimlerdeki yazıyı bu dili tanıyınca en doğru okur. Ayarlar > Zaman ve dil > Dil ve bölge sayfasından ekleyebilirsin.", "Windows reads text in pictures best when it knows the language. You can add this one in Settings > Time & language > Language & region."); }
        }
    }
}
