/**
    * @author Group DH Team
    * @see https://group-dh.com
    * @since 10/12/2026
**/

using System;
using System.Text.RegularExpressions;

namespace DHIcarus
{
    static class Quips
    {
        static string T(string english, string dutch, string french, string german)
        {
            return Lines.Personal(Settings.T(english, dutch, french, german));
        }

        static string Pick(Random rnd, params string[] options)
        {
            return options[rnd.Next(options.Length)];
        }

        public static string NewMail(int count)
        {
            return count == 1 ? T("You've got mail!", "Je hebt mail!", "Vous avez du courrier !", "Du hast Post!") : T("You've got " + count + " new mails!", "Je hebt " + count + " nieuwe mails!", "Vous avez " + count + " nouveaux mails !", "Du hast " + count + " neue Mails!");
        }

        public static string Meeting(string title, int minutes)
        {
            string when = minutes <= 1 ? Settings.T("Now", "Nu", "Maintenant", "Jetzt") : Settings.T("In " + minutes + " minutes", "Over " + minutes + " minuten", "Dans " + minutes + " minutes", "In " + minutes + " Minuten");
            return string.IsNullOrWhiteSpace(title) ? when + Settings.T(": an appointment!", ": een afspraak!", " : un rendez-vous !", ": ein Termin!") : when + ": " + title.Trim();
        }

        public static string CommandDone(bool ok, double seconds, Random rnd)
        {
            string took = Duration(seconds);
            if (ok) return Pick(rnd, T("Done after " + took + "!", "Klaar na " + took + "!", "Terminé après " + took + " !", "Fertig nach " + took + "!"), T("Your command is done, {name}!", "Je commando is klaar, {name}!", "Votre commande est terminée, {name} !", "Dein Befehl ist fertig, {name}!"));
            return Pick(rnd, T("Oops, that went wrong.", "Oei, dat liep mis.", "Oups, ça a mal tourné.", "Hoppla, das ging schief."), T("Hmm, I see errors in the terminal.", "Hmm, ik zie fouten in de terminal.", "Hmm, je vois des erreurs dans le terminal.", "Hmm, ich sehe Fehler im Terminal."));
        }

        static string Duration(double seconds)
        {
            int s = (int)Math.Round(seconds);
            if (s < 60) return s + "s";
            if (s < 3600) return (s / 60) + "m " + (s % 60).ToString("00") + "s";
            return (s / 3600) + Settings.T("h ", "u ", "h ", "h ") + ((s / 60) % 60).ToString("00") + "m";
        }

        public static string OpenInFile() { return T("Opening it in DHFile!", "Ik open het in DHFile!", "Je l'ouvre dans DHFile !", "Ich öffne es in DHFile!"); }
        public static string OpenInTerminal() { return T("A terminal right here, coming up!", "Een terminal hier, komt eraan!", "Un terminal ici, ça arrive !", "Ein Terminal genau hier, kommt sofort!"); }
        public static string Missing(string app) { return T("Install " + app + " first: double-click me.", "Installeer eerst " + app + ": dubbelklik op mij.", "Installez d'abord " + app + " : double-cliquez sur moi.", "Installiere zuerst " + app + ": Doppelklick auf mich."); }
        public static string Summoned(Random rnd) { return Pick(rnd, T("Here I am!", "Hier ben ik!", "Me voilà !", "Da bin ich!"), T("You called, {name}?", "Je riep, {name}?", "Tu m'as appelé, {name} ?", "Du hast gerufen, {name}?"), T("Wheeee!", "Wieeee!", "Youpiii !", "Juhuuu!")); }
        public static string DropHint() { return T("Drop it on me!", "Laat maar vallen!", "Lâchez-le sur moi !", "Lass es auf mich fallen!"); }

        public static string LowBattery(Random rnd) { return Pick(rnd, T("My battery is almost empty...", "Mijn batterij is bijna leeg...", "Ma batterie est presque vide...", "Mein Akku ist fast leer..."), T("I need a charger, {name}.", "Ik heb een oplader nodig, {name}.", "J'ai besoin d'un chargeur, {name}.", "Ich brauche ein Ladegerät, {name}.")); }
        public static string Charging() { return T("Ahh, power!", "Ahh, stroom!", "Ahh, du courant !", "Ahh, Strom!"); }
        public static string Busy(Random rnd) { return Pick(rnd, T("Phew, your computer is working hard!", "Pfoe, je computer werkt hard!", "Ouf, votre ordinateur travaille dur !", "Puh, dein Computer arbeitet hart!"), T("It's getting warm in here.", "Het wordt hier warm.", "Il commence à faire chaud ici.", "Hier wird es warm.")); }
        public static string Offline(Random rnd) { return Pick(rnd, T("Hey, where did the internet go?", "Hé, waar is het internet?", "Hé, où est passé Internet ?", "Hey, wo ist das Internet hin?"), T("No internet... who pulled the cable?", "Geen internet... wie trok de kabel uit?", "Pas d'Internet... qui a débranché le câble ?", "Kein Internet... wer hat das Kabel gezogen?")); }
        public static string Online() { return T("The internet is back!", "Het internet is terug!", "Internet est de retour !", "Das Internet ist zurück!"); }
        public static string CopyStart() { return T("I'll keep an eye on those files.", "Ik hou die bestanden in de gaten.", "Je surveille ces fichiers.", "Ich behalte die Dateien im Auge."); }
        public static string CopyDone() { return T("Your files have arrived, {name}!", "Je bestanden zijn aangekomen, {name}!", "Vos fichiers sont arrivés, {name} !", "Deine Dateien sind angekommen, {name}!"); }
        public static string Music(Random rnd) { return Pick(rnd, T("Nice tune, {name}!", "Lekker muziekje, {name}!", "Joli morceau, {name} !", "Schöner Song, {name}!"), T("Turn it up!", "Zet maar wat luider!", "Monte le son !", "Mach lauter!")); }
        public static string Writing() { return T("Writing a mail? I'll write along.", "Een mail aan het schrijven? Ik schrijf mee.", "Un mail en cours ? J'écris avec vous.", "Schreibst du eine Mail? Ich schreibe mit."); }
        public static string SocialCaught(string site, Random rnd) { return Pick(rnd, T(site + "? Not now, {name}!", site + "? Nu even niet, {name}!", site + " ? Pas maintenant, {name} !", site + "? Jetzt nicht, {name}!"), T("Caught you on " + site + "! I'll close it.", "Betrapt op " + site + "! Ik sluit het.", "Pris sur " + site + " ! Je le ferme.", "Erwischt auf " + site + "! Ich mache es zu."), T("Hey, " + site + " again? Let me get that.", "Hé, alweer " + site + "? Ik regel het.", "Hé, encore " + site + " ? Je m'en occupe.", "Hey, schon wieder " + site + "? Ich kümmere mich darum.")); }
        public static string SocialClosed(Random rnd) { return Pick(rnd, T("Closed! Back to work, {name}.", "Gesloten! Terug aan het werk, {name}.", "Fermé ! Au travail, {name}.", "Zu! Zurück an die Arbeit, {name}."), T("There, much better.", "Zo, veel beter.", "Voilà, c'est mieux.", "So, viel besser."), T("Gone! You can thank me later.", "Weg! Je mag me later bedanken.", "Disparu ! Tu me remercieras plus tard.", "Weg! Du kannst mir später danken.")); }
        public static string SocialSeen(string site, Random rnd) { return Pick(rnd, T("Still on " + site + ", {name}?", "Nog altijd op " + site + ", {name}?", "Toujours sur " + site + ", {name} ?", "Immer noch auf " + site + ", {name}?"), T("I see you scrolling on " + site + "...", "Ik zie je wel scrollen op " + site + "...", "Je te vois défiler sur " + site + "...", "Ich sehe dich auf " + site + " scrollen...")); }
        public static string Parachute(Random rnd) { return Pick(rnd, T("Parachute!", "Parachute!", "Parachute !", "Fallschirm!"), T("I'm floating!", "Ik zweef!", "Je plane !", "Ich schwebe!")); }

        public static string Welcome(Random rnd)
        {
            int hour = DateTime.Now.Hour;
            if (hour >= 5 && hour < 11 && rnd.Next(2) == 0) return Lines.Greeting();
            return Pick(rnd, T("Welcome back, {name}!", "Welkom terug, {name}!", "Bon retour, {name} !", "Willkommen zurück, {name}!"), T("There you are again, {name}!", "Daar ben je weer, {name}!", "Te revoilà, {name} !", "Da bist du ja wieder, {name}!"), T("I kept your desktop warm.", "Ik heb je bureaublad warm gehouden.", "J'ai gardé votre bureau au chaud.", "Ich habe deinen Desktop warm gehalten."));
        }

        public static string Birthday() { return T("Happy birthday, {name}!", "Gelukkige verjaardag, {name}!", "Joyeux anniversaire, {name} !", "Alles Gute zum Geburtstag, {name}!"); }

        public static string TagStart() { return T("Tag, you're it!", "Tikkie, jij bent 'm!", "Chat, c'est toi !", "Fangen, du bist dran!"); }
        public static string Tagged(Random rnd) { return Pick(rnd, T("Tag!", "Tikkie!", "Touché !", "Abgeschlagen!"), T("Got you!", "Hebbes!", "Je t'ai eu !", "Hab dich!"), T("You're it!", "Jij bent 'm!", "C'est toi le chat !", "Du bist dran!")); }
        public static string TagOver() { return T("Okay, break time.", "Oké, even pauze.", "Bon, petite pause.", "Okay, Pause."); }
        public static string AskRide() { return T("Can I climb on you?", "Mag ik even op jou?", "Je peux grimper sur toi ?", "Darf ich auf dich klettern?"); }
        public static string RideThanks() { return T("Thanks for the lift!", "Bedankt voor de lift!", "Merci pour le coup de pouce !", "Danke fürs Hochheben!"); }
        public static string RideView() { return T("Nice view from up here!", "Mooi uitzicht van hier!", "Belle vue d'ici !", "Schöne Aussicht von hier oben!"); }

        public static string Code(string text, Random rnd)
        {
            string lang = Language(text);
            if (lang == null) return null;
            int missing = MissingSemicolon(lang, text);
            if (missing > 0 && rnd.Next(2) == 0) return T("Line " + missing + ": isn't a semicolon missing there?", "Lijn " + missing + ": mist daar geen puntkomma?", "Ligne " + missing + " : il ne manque pas un point-virgule ?", "Zeile " + missing + ": fehlt da nicht ein Semikolon?");
            switch (lang)
            {
                case "C#": return Pick(rnd, T("C#! That's my mother tongue.", "C#! Dat is mijn moedertaal.", "C# ! C'est ma langue maternelle.", "C#! Das ist meine Muttersprache."), T("Ah, C#. Nice and tidy.", "Ah, C#. Lekker netjes.", "Ah, C#. Propre et net.", "Ah, C#. Schön ordentlich."));
                case "TypeScript": return Pick(rnd, T("Ah, TypeScript! Types make me feel safe.", "Ah, TypeScript! Types geven me een veilig gevoel.", "Ah, TypeScript ! Les types me rassurent.", "Ah, TypeScript! Typen geben mir Sicherheit."), T("TypeScript! No any, I hope?", "TypeScript! Toch geen any, hoop ik?", "TypeScript ! Pas de any, j'espère ?", "TypeScript! Hoffentlich kein any?"));
                case "JavaScript": return Pick(rnd, T("JavaScript! Did you mean ===?", "JavaScript! Bedoelde je ===?", "JavaScript ! Vous vouliez dire === ?", "JavaScript! Meintest du ===?"), T("Ah, JavaScript. Mind the undefined.", "Ah, JavaScript. Pas op voor undefined.", "Ah, JavaScript. Attention aux undefined.", "Ah, JavaScript. Vorsicht vor undefined."));
                case "Python": return Pick(rnd, T("Python! Mind the indentation.", "Python! Let op je inspringing.", "Python ! Attention à l'indentation.", "Python! Achte auf die Einrückung."), T("Ah, Python. Very readable.", "Ah, Python. Goed leesbaar.", "Ah, Python. Très lisible.", "Ah, Python. Sehr gut lesbar."));
                case "JSON": return T("Ooh, JSON. Is every comma in place?", "Ooh, JSON. Staat elke komma goed?", "Ooh, du JSON. Chaque virgule est à sa place ?", "Ooh, JSON. Sitzt jedes Komma?");
                case "SQL": return text.IndexOf("WHERE", StringComparison.OrdinalIgnoreCase) < 0 && Regex.IsMatch(text, @"\b(UPDATE|DELETE)\b", RegexOptions.IgnoreCase)
                    ? T("SQL without a WHERE? Careful!", "SQL zonder WHERE? Voorzichtig!", "Du SQL sans WHERE ? Prudence !", "SQL ohne WHERE? Vorsicht!")
                    : T("SQL! Don't forget the WHERE.", "SQL! Vergeet de WHERE niet.", "SQL ! N'oubliez pas le WHERE.", "SQL! Vergiss das WHERE nicht.");
                case "HTML": return T("HTML! Is every tag closed?", "HTML! Is elke tag gesloten?", "HTML ! Chaque balise est fermée ?", "HTML! Ist jedes Tag geschlossen?");
                case "CSS": return Pick(rnd, T("CSS! Centering a div again?", "CSS! Weer een div centreren?", "CSS ! Encore centrer une div ?", "CSS! Schon wieder ein div zentrieren?"), T("Ah, CSS. Looking good.", "Ah, CSS. Ziet er goed uit.", "Ah, CSS. Ça a de l'allure.", "Ah, CSS. Sieht gut aus."));
                case "PowerShell": return T("PowerShell! Verb-Noun, very neat.", "PowerShell! Werkwoord-Zelfstandig naamwoord, heel netjes.", "PowerShell ! Verbe-Nom, très soigné.", "PowerShell! Verb-Substantiv, sehr ordentlich.");
                case "Bash": return T("Bash! Careful with that rm.", "Bash! Voorzichtig met die rm.", "Bash ! Attention avec ce rm.", "Bash! Vorsicht mit dem rm.");
                case "Java": return T("Java! So many semicolons.", "Java! Zoveel puntkomma's.", "Java ! Que de points-virgules.", "Java! So viele Semikolons.");
                case "Go": return T("Go! if err != nil...", "Go! if err != nil...", "Go ! if err != nil...", "Go! if err != nil...");
                case "Rust": return T("Rust! The borrow checker is watching.", "Rust! De borrow checker kijkt mee.", "Rust ! Le borrow checker vous surveille.", "Rust! Der Borrow-Checker schaut zu.");
                case "C++": return T("C++! Don't forget to free your memory.", "C++! Vergeet je geheugen niet vrij te geven.", "C++ ! N'oubliez pas de libérer la mémoire.", "C++! Vergiss nicht, den Speicher freizugeben.");
                case "PHP": return T("PHP! Respect.", "PHP! Respect.", "PHP ! Respect.", "PHP! Respekt.");
                default: return T("Ah, " + lang + "! Nice code.", "Ah, " + lang + "! Mooie code.", "Ah, " + lang + " ! Beau code.", "Ah, " + lang + "! Schöner Code.");
            }
        }

        public static string Language(string text)
        {
            if (string.IsNullOrWhiteSpace(text) || text.Length > 20000) return null;
            string s = text.Trim();
            int lines = s.Split('\n').Length;
            int symbols = Regex.Matches(s, @"[{}();=<>\[\]$:]").Count;
            if (lines < 2 && symbols < 4) return null;
            if (Regex.IsMatch(s, @"^https?://\S+$")) return null;
            if (s.StartsWith("<?php")) return "PHP";
            if ((s.StartsWith("{") && s.EndsWith("}") || s.StartsWith("[") && s.EndsWith("]")) && Regex.IsMatch(s, "\"[^\"\\n]+\"\\s*:") && !Regex.IsMatch(s, @"\b(function|const|let|var|return)\b")) return "JSON";
            if (Regex.IsMatch(s, @"<(html|head|body|div|span|section|button|ul|li|img|a|p|table|form|input|template)\b[^>]*>", RegexOptions.IgnoreCase) && !Regex.IsMatch(s, @"\b(import|export|class)\b")) return "HTML";
            if (Regex.IsMatch(s, @"^\s*(SELECT\s.+\sFROM\s|INSERT\s+INTO\s|UPDATE\s+\w+\s+SET\s|DELETE\s+FROM\s|CREATE\s+TABLE\s)", RegexOptions.IgnoreCase | RegexOptions.Singleline)) return "SQL";
            if (Regex.IsMatch(s, @"^#!.*\b(ba|z)?sh\b") || Regex.IsMatch(s, @"^\s*(sudo |apt(-get)? |chmod |export \w+=|echo \$|fi\s*$|done\s*$)", RegexOptions.Multiline)) return "Bash";
            if (Regex.IsMatch(s, @"\b(Get|Set|New|Remove|Write|Start|Stop|Invoke|Test)-[A-Z]\w+") || Regex.IsMatch(s, @"\$\w+\s*=.*\|\s*(Where|Select|ForEach)-Object")) return "PowerShell";
            if (Regex.IsMatch(s, @"\b(public static void main|System\.out\.println)\b")) return "Java";
            if (Regex.IsMatch(s, @"^\s*#include\s*[<""]|std::|\bcout\s*<<", RegexOptions.Multiline)) return "C++";
            if (Regex.IsMatch(s, @"^package \w+", RegexOptions.Multiline) && Regex.IsMatch(s, @"\bfunc\b")) return "Go";
            if (Regex.IsMatch(s, @"\bfn \w+\s*\(|\blet mut\b|\bprintln!\(")) return "Rust";
            if (Regex.IsMatch(s, @"^\s*(def \w+\(.*\)\s*(->.*)?:|class \w+(\(.*\))?:|from [\w.]+ import |import \w+\s*$|elif .*:|print\()", RegexOptions.Multiline) && !s.Contains(";")) return "Python";
            if (Regex.IsMatch(s, @"\b(namespace \w+|using System|Console\.Write|public (sealed |static |abstract )*(class|record|interface) \w+|\bvar \w+ = new )")) return "C#";
            if (Regex.IsMatch(s, @"\binterface \w+\s*\{|:\s*(string|number|boolean|void)\b|\bimport .+ from ['""]|\bexport (default |const |function |class )|\bprivate readonly\b|<\w+>\(")) return "TypeScript";
            if (Regex.IsMatch(s, @"\b(const|let|var) \w+\s*=|=>|console\.log|document\.|function \w*\s*\(")) return "JavaScript";
            if (Regex.IsMatch(s, @"[.#]?[\w-]+(\s*[,>+~]\s*[.#]?[\w-]+)*\s*\{[^}]*[\w-]+\s*:\s*[^;{}]+;", RegexOptions.Singleline)) return "CSS";
            return null;
        }

        static int MissingSemicolon(string lang, string text)
        {
            if (lang != "C#" && lang != "Java" && lang != "C++" && lang != "JavaScript" && lang != "TypeScript") return 0;
            var lines = text.Replace("\r", "").Split('\n');
            int statements = 0, missing = 0;
            for (int i = 0; i < lines.Length; i++)
            {
                string l = lines[i].Trim();
                if (l.Length == 0 || l.StartsWith("//") || l.StartsWith("/*") || l.StartsWith("*") || l.StartsWith("#") || l.StartsWith("[") || l.StartsWith("@")) continue;
                if (Regex.IsMatch(l, @"^(if|for|foreach|while|else|try|catch|finally|do|switch|case|default|public|private|protected|internal|static|class|namespace|interface|function|export|import\s*\{|return\s*\(|get|set)\b") && !Regex.IsMatch(l, @"^(return|import .+ from)")) continue;
                char last = l[l.Length - 1];
                if (";{}(,:[".IndexOf(last) >= 0 || l.EndsWith("=>") || l.EndsWith("&&") || l.EndsWith("||") || l.EndsWith("+")) { if (last == ';') statements++; continue; }
                if (i + 1 < lines.Length)
                {
                    string next = lines[i + 1].Trim();
                    if (next.StartsWith(".") || next.StartsWith("?") || next.StartsWith(":") || next.StartsWith("&&") || next.StartsWith("||") || next.StartsWith("+")) continue;
                }
                if (Regex.IsMatch(l, @"^(\w[\w.<>\[\]]*\s+)?\w[\w.]*\s*(=|\+=|-=|\(.*\)$)") || l.StartsWith("return ")) { if (missing == 0) missing = i + 1; }
            }
            return statements >= 1 && missing > 0 ? missing : 0;
        }
    }
}