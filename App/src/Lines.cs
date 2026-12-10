/**
    * @author Group DH Team
    * @see https://group-dh.com
    * @since 10/12/2026
**/

using System;

namespace DHIcarus
{
    enum Outcome { Happy, Dizzy, Think, Sleep }

    sealed class Snippet
    {
        public string File, Result;
        public string[] Lines;
        public Outcome Outcome;
        public bool Failed;

        public Snippet(string file, string result, Outcome outcome, bool failed, params string[] lines)
        {
            File = file;
            Result = result;
            Outcome = outcome;
            Failed = failed;
            Lines = lines;
        }
    }

    // A snippet being typed out, character by character.
    sealed class CodeRun
    {
        public readonly Snippet Snippet;
        public readonly string Text;
        public double Typed, Running = -1;
        public bool Finished;
        double pause;

        public CodeRun(Snippet snippet)
        {
            Snippet = snippet;
            Text = Lines.Personal(string.Join("\n", snippet.Lines));
        }

        public bool Typing { get { return Running < 0 && pause <= 0; } }
        public bool ShowResult { get { return Running >= 0.7; } }

        public void Advance(double dt, Random rnd)
        {
            if (Running >= 0)
            {
                Running += dt;
                if (Running > 3.2) Finished = true;
                return;
            }
            if (pause > 0) { pause -= dt; return; }
            int before = (int)Typed;
            Typed += dt * (11 + rnd.NextDouble() * 12);
            int after = Math.Min((int)Typed, Text.Length);
            for (int i = before; i < after; i++)
            {
                if (Text[i] == '\n') { pause = 0.25 + rnd.NextDouble() * 0.35; Typed = i + 1; break; }
                if (rnd.NextDouble() < 0.015) { pause = 0.5 + rnd.NextDouble() * 0.6; Typed = i + 1; break; }
            }
            if (Typed >= Text.Length)
            {
                Typed = Text.Length;
                Running = 0;
            }
        }
    }

    static class Lines
    {
        static readonly Snippet[] English =
        {
            new Snippet("coffee.js", "Done. 0 errors.", Outcome.Happy, false,
                "while (coffee < 1) {",
                "  coffee = brewCoffee();",
                "}",
                "work();"),
            new Snippet("deploy.ts", "Error: No.", Outcome.Dizzy, true,
                "if (day === \"friday\") {",
                "  throw new Error(\"No.\");",
                "}",
                "deploy();"),
            new Snippet("terminal", "3 commits pushed", Outcome.Happy, false,
                "$ git commit -m \"fix\"",
                "$ git commit -m \"fix 2\"",
                "$ git commit -m \"real fix\"",
                "$ git push"),
            new Snippet("cookies.sql", "0 rows found.", Outcome.Dizzy, true,
                "SELECT *",
                "FROM cookies",
                "WHERE eaten = false;"),
            new Snippet("bug.py", "1 feature added", Outcome.Happy, false,
                "def fix(bug):",
                "    return \"feature\"",
                "",
                "fix(bug)"),
            new Snippet("greet.cs", "Group DH! Group DH! Group DH!", Outcome.Happy, false,
                "for (int i = 0; i < 3; i++)",
                "    Say(\"Group DH!\");"),
            new Snippet("think.js", "^C  Thought for too long.", Outcome.Think, true,
                "while (true) {",
                "  think();",
                "}"),
            new Snippet("icarus.css", "Style applied", Outcome.Happy, false,
                ".icarus {",
                "  shape: hexagon;",
                "  color: #4f94f0;",
                "  coolness: 100%;",
                "}"),
            new Snippet("ai.py", "ModuleNotFoundError: brain", Outcome.Dizzy, true,
                "import brain",
                "",
                "brain.think()"),
            new Snippet("terminal", "See you later!", Outcome.Sleep, false,
                "$ sudo sleep --hours 8",
                "[sudo] password: ********"),
            new Snippet("hello.go", "Hello, {name}!", Outcome.Happy, false,
                "func main() {",
                "  fmt.Println(\"Hello, {name}!\")",
                "}"),
            new Snippet("pizza.rs", "Order placed", Outcome.Happy, false,
                "let pizza = Pizza::new()",
                "  .with(\"extra cheese\")",
                "  .order();"),
            new Snippet("regex.js", "No idea what this does", Outcome.Dizzy, true,
                "const r = /^(?:[a-z0-9!#$%&'*+]",
                "  +(?:\\.[a-z0-9!#$%&'*+])*)$/;"),
        };

        static readonly Snippet[] Dutch =
        {
            new Snippet("koffie.js", "Klaar. 0 fouten.", Outcome.Happy, false,
                "while (koffie < 1) {",
                "  koffie = zetKoffie();",
                "}",
                "werk();"),
            new Snippet("deploy.ts", "Error: Nee.", Outcome.Dizzy, true,
                "if (dag === \"vrijdag\") {",
                "  throw new Error(\"Nee.\");",
                "}",
                "deploy();"),
            new Snippet("terminal", "3 commits gepusht", Outcome.Happy, false,
                "$ git commit -m \"fix\"",
                "$ git commit -m \"fix 2\"",
                "$ git commit -m \"echt fix\"",
                "$ git push"),
            new Snippet("koekjes.sql", "0 rijen gevonden.", Outcome.Dizzy, true,
                "SELECT *",
                "FROM koekjes",
                "WHERE op = false;"),
            new Snippet("bug.py", "1 feature toegevoegd", Outcome.Happy, false,
                "def los_op(bug):",
                "    return \"feature\"",
                "",
                "los_op(bug)"),
            new Snippet("groet.cs", "Group DH! Group DH! Group DH!", Outcome.Happy, false,
                "for (int i = 0; i < 3; i++)",
                "    Zeg(\"Group DH!\");"),
            new Snippet("denk.js", "^C  Te lang nagedacht.", Outcome.Think, true,
                "while (true) {",
                "  denkNa();",
                "}"),
            new Snippet("icarus.css", "Stijl toegepast", Outcome.Happy, false,
                ".icarus {",
                "  vorm: zeshoek;",
                "  kleur: #4f94f0;",
                "  coolheid: 100%;",
                "}"),
            new Snippet("ai.py", "ModuleNotFoundError: brein", Outcome.Dizzy, true,
                "import brein",
                "",
                "brein.denk_na()"),
            new Snippet("terminal", "Tot straks!", Outcome.Sleep, false,
                "$ sudo slaap --uren 8",
                "[sudo] wachtwoord: ********"),
            new Snippet("hallo.go", "Hallo, {name}!", Outcome.Happy, false,
                "func main() {",
                "  fmt.Println(\"Hallo, {name}!\")",
                "}"),
            new Snippet("pizza.rs", "Bestelling geplaatst", Outcome.Happy, false,
                "let pizza = Pizza::new()",
                "  .met(\"extra kaas\")",
                "  .bestel();"),
            new Snippet("regex.js", "Geen idee wat dit doet", Outcome.Dizzy, true,
                "const r = /^(?:[a-z0-9!#$%&'*+]",
                "  +(?:\\.[a-z0-9!#$%&'*+])*)$/;"),
        };

        public static Snippet[] Snippets { get { return Settings.Dutch ? Dutch : English; } }

        static readonly string[] ChatEn =
        {
            "I'm an advanced AI. Really.",
            "Have you committed yet?",
            "Ctrl+S. Just to be sure.",
            "Double-click me for the DH apps!",
            "I don't have bugs. Only features.",
            "I'm thinking... about cookies.",
            "Works on my machine.",
            "Just clearing my cache.",
            "Did you know I'm a hexagon?",
            "Tabs or spaces? Tabs.",
            "Checked DHMail yet?",
            "I can climb on your windows.",
            "Try throwing me onto a window!",
            "404: motivation not found.",
            "Running at 100% hexagon power.",
            "One more line of code. Promise.",
            "Hello, {name}!",
            "{name}, you're doing great today.",
        };

        static readonly string[] ChatNl =
        {
            "Ik ben een geavanceerde AI. Echt waar.",
            "Heb je al gecommit?",
            "Ctrl+S. Gewoon voor de zekerheid.",
            "Dubbelklik op mij voor de DH apps!",
            "Ik heb geen bugs. Alleen features.",
            "Ik denk na... over koekjes.",
            "Werkt op mijn machine.",
            "Even mijn cache legen.",
            "Wist je dat ik zeskantig ben?",
            "Tabs of spaties? Tabs.",
            "Al DHMail gecheckt?",
            "Ik kan op je vensters klimmen.",
            "Gooi me maar eens op een venster!",
            "404: motivatie niet gevonden.",
            "Ik draai op 100% zeshoek-kracht.",
            "Eén regel code nog. Beloofd.",
            "Hallo, {name}!",
            "{name}, je doet het goed vandaag.",
        };

        static readonly string[] LedgeEn = { "Nice view from up here.", "I can see your desktop!", "Don't move, okay?", "Altitude: 1 window." };
        static readonly string[] LedgeNl = { "Mooi uitzicht van hier.", "Ik zie je bureaublad!", "Niet bewegen, hè.", "Hoogteverschil: 1 venster." };
        static readonly string[] PokedEn = { "Hey!", "That tickles!", "Yes?", "I'm working!", "Hehe." };
        static readonly string[] PokedNl = { "Hé!", "Dat kietelt!", "Ja?", "Ik werk!", "Hihi." };
        static readonly string[] ThrownEn = { "Wheeee!", "Put me down!", "I can fly!", "Higher!" };
        static readonly string[] ThrownNl = { "Wieeee!", "Zet me neer!", "Ik kan vliegen!", "Hoger!" };
        static readonly string[] WokenEn = { "I wasn't sleeping, I was compiling.", "Five more minutes...", "Huh? What? I'm awake!" };
        static readonly string[] WokenNl = { "Ik sliep niet, ik was aan het compileren.", "Vijf minuutjes nog...", "Huh? Wat? Ik ben wakker!" };
        static readonly string[] DizzyEn = { "Everything is spinning...", "I'm seeing stars.", "Where am I?" };
        static readonly string[] DizzyNl = { "Alles draait...", "Ik zie sterretjes.", "Waar ben ik?" };
        static readonly string[] ClimbingEn = { "Hup!", "Almost there...", "Climbing is cardio." };
        static readonly string[] ClimbingNl = { "Hup!", "Bijna boven...", "Klimmen is cardio." };
        static readonly string[] HangingEn = { "I can see my house from here!", "Who's getting me down?", "Great view." };
        static readonly string[] HangingNl = { "Ik zie mijn huis van hier!", "Wie haalt me hier af?", "Uitzicht is top." };

        // Two Icarus talking to each other in code.
        static readonly string[][] TalksEn =
        {
            new[] { "SYN", "SYN-ACK", "ACK", "Connected!" },
            new[] { "ping", "pong", "ping", "pong", "You win." },
            new[] { "01001000 01101001", "01001000 01100101 01111001!", "Haha, nice." },
            new[] { "git pull friend", "Already up to date.", "Great!" },
            new[] { "await coffee()", "Promise<coffee> { pending }", "...", "Resolved!" },
            new[] { "sudo high-five", "Access granted.", "*high five*" },
            new[] { "GET /news HTTP/1.1", "200 OK", "{ \"news\": \"nothing\" }", "Boring." },
            new[] { "if (you == cool)", "return true;", "Knew it." },
            new[] { "0x4F94F0?", "0x4F94F0!", "Same color!" },
            new[] { "How many bugs today?", "while(bugs > 0) bugs++;", "Uh oh." },
            new[] { "TODO: walk", "TODO: chat", "// done" },
            new[] { "rm -rf /work", "Permission denied.", "Too bad." },
            new[] { "tabs?", "spaces!", "TABS!", "...friends?", "Friends." },
        };

        static readonly string[][] TalksNl =
        {
            new[] { "SYN", "SYN-ACK", "ACK", "Verbonden!" },
            new[] { "ping", "pong", "ping", "pong", "Jij wint." },
            new[] { "01001000 01101001", "01001000 01101111 01101001!", "Haha, goeie." },
            new[] { "git pull vriend", "Already up to date.", "Top!" },
            new[] { "await koffie()", "Promise<koffie> { pending }", "...", "Resolved!" },
            new[] { "sudo high-five", "Toegang verleend.", "*high five*" },
            new[] { "GET /nieuws HTTP/1.1", "200 OK", "{ \"nieuws\": \"niks\" }", "Saai." },
            new[] { "if (jij == cool)", "return true;", "Wist ik al." },
            new[] { "0x4F94F0?", "0x4F94F0!", "Zelfde kleur!" },
            new[] { "Hoeveel bugs vandaag?", "while(bugs > 0) bugs++;", "Oei." },
            new[] { "TODO: wandelen", "TODO: babbelen", "// klaar" },
            new[] { "rm -rf /werk", "Permission denied.", "Jammer." },
            new[] { "tabs?", "spaties!", "TABS!", "...vrienden?", "Vrienden." },
        };

        public static string[][] Talks { get { return Settings.Dutch ? TalksNl : TalksEn; } }

        static string Pick(Random rnd, string[] english, string[] dutch)
        {
            var list = Settings.Dutch ? dutch : english;
            return Personal(list[rnd.Next(list.Length)]);
        }

        public static string Personal(string text)
        {
            if (text.IndexOf("{name}") < 0) return text;
            string name = string.IsNullOrEmpty(Settings.Name) ? Settings.T("friend", "vriend") : Settings.Name;
            return text.Replace("{name}", name);
        }

        public static string Chatter(Random rnd)
        {
            var now = DateTime.Now;
            if (rnd.NextDouble() < 0.35)
            {
                if (now.Hour >= 23 || now.Hour < 5) return Personal(Settings.T("It's late, {name}. Bedtime?", "Het is al laat, {name}. Slapen?"));
                if (now.DayOfWeek == DayOfWeek.Friday && now.Hour >= 14) return Settings.T("No deploys on Friday!", "Niet deployen op vrijdag!");
                if (now.DayOfWeek == DayOfWeek.Monday && now.Hour < 11) return Settings.T("Monday. Coffee first.", "Maandag. Eerst koffie.");
                if (now.Hour == 12 || (now.Hour == 13 && now.Minute < 30)) return Settings.T("Lunch time?", "Lunchtijd?");
                if (now.Hour == 16 && now.Minute >= 30) return Settings.T("Almost done for today!", "Bijna klaar voor vandaag!");
            }
            return Pick(rnd, ChatEn, ChatNl);
        }

        public static string Greeting()
        {
            int hour = DateTime.Now.Hour;
            string part = hour < 6 ? Settings.T("Good night", "Goeienacht")
                : hour < 12 ? Settings.T("Good morning", "Goeiemorgen")
                : hour < 18 ? Settings.T("Good afternoon", "Goeiemiddag")
                : Settings.T("Good evening", "Goeieavond");
            return string.IsNullOrEmpty(Settings.Name) ? part + "!" : part + ", " + Settings.Name + "!";
        }

        public static string OnLedge(Random rnd) { return Pick(rnd, LedgeEn, LedgeNl); }
        public static string OnPoke(Random rnd) { return Pick(rnd, PokedEn, PokedNl); }
        public static string OnThrow(Random rnd) { return Pick(rnd, ThrownEn, ThrownNl); }
        public static string OnWake(Random rnd) { return Pick(rnd, WokenEn, WokenNl); }
        public static string OnDizzy(Random rnd) { return Pick(rnd, DizzyEn, DizzyNl); }
        public static string OnClimb(Random rnd) { return Pick(rnd, ClimbingEn, ClimbingNl); }
        public static string OnHang(Random rnd) { return Pick(rnd, HangingEn, HangingNl); }
    }
}