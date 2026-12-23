// "Hayır, sağdaki", "bir de sesi kıs", "yok yok Chrome'da": words that belong to the command before them.
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace Suzul
{
    /// <summary>What a sentence is that comes while a command runs. No: a bare refusal, which only stops.</summary>
    public enum FollowUp { New, Adds, Corrects, No }

    public static class Correction
    {
        // On words without accents and punctuation.
        static readonly Regex Refusal = new Regex(@"^(hayir|yok|yo|olmaz|olmadi|istemiyorum|no|nope|not that)( (hayir|yok|yo|olmaz|olmadi|istemiyorum|dur|no|nope|not that|stop))*$", RegexOptions.CultureInvariant);
        static readonly Regex Starts = new Regex(@"^(hayir|yok(?! et)|yo|olmadi|(o|onu|oyle|orasi|orayi|oraya|bu|bunu|boyle) degil|yanlis( oldu| yaptin| yer(i|e|de)?| pencere(yi|de)?)?|pardon|daha dogrusu|aslinda|dur hayir|dur bir dakika|yani|no|nope|not (that|this|there|the)|actually|i mean(t)?|sorry|wait|rather|wrong (one|window|place|button)) (?=\S)", RegexOptions.CultureInvariant);
        static readonly Regex Ends = new Regex(@" (degil|demek istedim|demek istemistim|diyecektim|demistim|instead|i meant|not that( one)?)$", RegexOptions.CultureInvariant);
        static readonly Regex Other = new Regex(@"^(en )?((sagdaki|soldaki|ustteki|alttaki|ortadaki|yandaki|yanindaki|altindaki|ustundeki|bastaki|sondaki|oteki|digeri|oburu)(si|su|i|u)?(ni|nu|nin|ne|na|n)?( olan(i|a)?)?|(birinci|ikinci|ucuncu|sonuncu|buyug|kucug|kirmizi|mavi|yesil)(si|su|i|u)(ni|nu|ne|na)?|(ilk|son|buyuk|kucuk|kirmizi|mavi|yesil) olan(i|a)?)$|^(the )?(right|left|upper|lower|top|bottom|middle|other|first|second|third|last|next|big|small)(er)? one$|^the other( one)?$", RegexOptions.CultureInvariant);
        static readonly Regex More = new Regex(@"^(bir de|birde|bi de|mir de|bir te|ayrica|ek olarak|ustelik|sonra da|ondan sonra|ardindan|bunun yaninda|bununla birlikte|ve(?! ya\b)|also|and|plus|as well as|on top of that|and then|then) (?=\S)", RegexOptions.CultureInvariant);
        static readonly Regex Name = new Regex(@"^(hey |ey )?suzul ", RegexOptions.CultureInvariant);

        // "Vazgeçtim", "iptal et": while something runs they stop it. Afterwards they may be about a timer or a button.
        static readonly Regex Enough = new Regex(@"^((tamam|neyse|yok|hayir|no|ok) )?(vazgec(tim)?|iptal( et)?|bos ?ver|gerek yok|gerek kalmadi|yeter|birak|kes|cancel( (it|that))?|never ?mind|forget it|enough)$", RegexOptions.CultureInvariant);

        /// <summary>How these words relate to a command that is running or was just done.</summary>
        public static FollowUp Of(string words)
        {
            if (Foreign.Now != null) return Own(words);
            string n = Name.Replace(Regex.Replace(Regex.Replace(TextTools.Norm(words), @"[.,!?;:""…]+", " "), @"\s+", " ").Trim(), ""); if (n.Length == 0 || n.Length > 300) return FollowUp.New;
            if (Refusal.IsMatch(n) || Enough.IsMatch(n)) return FollowUp.No;
            if (Starts.IsMatch(n) || Other.IsMatch(n)) return FollowUp.Corrects;
            // "Sağdaki değil", "the left one instead": short, or it is a sentence of its own ("bilgisayarım çok hızlı değil").
            if (Ends.IsMatch(n) && n.Split(' ').Length <= 6) return FollowUp.Corrects;
            return More.IsMatch(n) ? FollowUp.Adds : FollowUp.New;
        }

        static readonly Regex Called = new Regex(@"^\s*(?:hey\s+)?s[üu]z[üu]l[\s,，:：]+", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);
        /// <summary>The same in German, Chinese ... by the lists of the language. The rules above are not asked: "also" begins half of what Germans say.</summary>
        static FollowUp Own(string words)
        {
            words = Called.Replace(words ?? "", ""); if (words.Trim().Length == 0 || words.Length > 300) return FollowUp.New; if (Foreign.Only("refuse", words)) return FollowUp.No;
            string english = Foreign.English(words); if (english == "no" || english == "cancel" || english == "never mind") return FollowUp.No;
            if (Foreign.Starts("correct", words) || Foreign.Is("correct-whole", words) || Foreign.Ends("correct-end", words) && (Han.In(words) ? words.Length <= 14 : words.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Length <= 6)) return FollowUp.Corrects;
            return Foreign.Starts("add", words) ? FollowUp.Adds : FollowUp.New;
        }
    }
}
