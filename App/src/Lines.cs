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
        public static readonly Snippet[] Snippets =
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
            new Snippet("hallo.go", "Hallo, {naam}!", Outcome.Happy, false,
                "func main() {",
                "  fmt.Println(\"Hallo, {naam}!\")",
                "}"),
            new Snippet("pizza.rs", "Bestelling geplaatst", Outcome.Happy, false,
                "let pizza = Pizza::new()",
                "  .met(\"extra kaas\")",
                "  .bestel();"),
            new Snippet("regex.js", "Geen idee wat dit doet", Outcome.Dizzy, true,
                "const r = /^(?:[a-z0-9!#$%&'*+]",
                "  +(?:\\.[a-z0-9!#$%&'*+])*)$/;"),
        };

        static readonly string[] Chat =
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
            "Hallo, {naam}!",
            "{naam}, je doet het goed vandaag.",
        };

        static readonly string[] Ledge =
        {
            "Mooi uitzicht van hier.",
            "Ik zie je bureaublad!",
            "Niet bewegen, hè.",
            "Hoogteverschil: 1 venster.",
        };

        static readonly string[] Poked = { "Hé!", "Dat kietelt!", "Ja?", "Ik werk!", "Hihi." };
        static readonly string[] Thrown = { "Wieeee!", "Zet me neer!", "Ik kan vliegen!", "Hoger!" };
        static readonly string[] Woken = { "Ik sliep niet, ik was aan het compileren.", "Vijf minuutjes nog...", "Huh? Wat? Ik ben wakker!" };
        static readonly string[] Dizzy = { "Alles draait...", "Ik zie sterretjes.", "Waar ben ik?" };
        static readonly string[] Climbing = { "Hup!", "Bijna boven...", "Klimmen is cardio." };
        static readonly string[] Hanging = { "Ik zie mijn huis van hier!", "Wie haalt me hier af?", "Uitzicht is top." };

        // Two Icarus talking to each other in code.
        public static readonly string[][] Talks =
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

        public static string Pick(Random rnd, string[] list)
        {
            return Personal(list[rnd.Next(list.Length)]);
        }

        public static string Personal(string text)
        {
            if (text.IndexOf("{naam}") < 0) return text;
            string name = string.IsNullOrEmpty(Settings.Name) ? "vriend" : Settings.Name;
            return text.Replace("{naam}", name);
        }

        public static string Chatter(Random rnd)
        {
            var now = DateTime.Now;
            double r = rnd.NextDouble();
            if (r < 0.35)
            {
                if (now.Hour >= 23 || now.Hour < 5) return Personal("Het is al laat, {naam}. Slapen?");
                if (now.DayOfWeek == DayOfWeek.Friday && now.Hour >= 14) return "Niet deployen op vrijdag!";
                if (now.DayOfWeek == DayOfWeek.Monday && now.Hour < 11) return "Maandag. Eerst koffie.";
                if (now.Hour == 12 || (now.Hour == 13 && now.Minute < 30)) return "Lunchtijd?";
                if (now.Hour == 16 && now.Minute >= 30) return "Bijna klaar voor vandaag!";
            }
            return Pick(rnd, Chat);
        }

        public static string Greeting()
        {
            int hour = DateTime.Now.Hour;
            string part = hour < 6 ? "Goeienacht" : hour < 12 ? "Goeiemorgen" : hour < 18 ? "Goeiemiddag" : "Goeieavond";
            return string.IsNullOrEmpty(Settings.Name) ? part + "!" : part + ", " + Settings.Name + "!";
        }

        public static string OnLedge(Random rnd) { return Pick(rnd, Ledge); }
        public static string OnPoke(Random rnd) { return Pick(rnd, Poked); }
        public static string OnThrow(Random rnd) { return Pick(rnd, Thrown); }
        public static string OnWake(Random rnd) { return Pick(rnd, Woken); }
        public static string OnDizzy(Random rnd) { return Pick(rnd, Dizzy); }
        public static string OnClimb(Random rnd) { return Pick(rnd, Climbing); }
        public static string OnHang(Random rnd) { return Pick(rnd, Hanging); }
    }
}