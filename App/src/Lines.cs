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

        static readonly Snippet[] French =
        {
            new Snippet("cafe.js", "Terminé. 0 erreur.", Outcome.Happy, false,
                "while (cafe < 1) {",
                "  cafe = faireCafe();",
                "}",
                "travailler();"),
            new Snippet("deploy.ts", "Error: Non.", Outcome.Dizzy, true,
                "if (jour === \"vendredi\") {",
                "  throw new Error(\"Non.\");",
                "}",
                "deploy();"),
            new Snippet("terminal", "3 commits poussés", Outcome.Happy, false,
                "$ git commit -m \"fix\"",
                "$ git commit -m \"fix 2\"",
                "$ git commit -m \"vrai fix\"",
                "$ git push"),
            new Snippet("biscuits.sql", "0 ligne trouvée.", Outcome.Dizzy, true,
                "SELECT *",
                "FROM biscuits",
                "WHERE manges = false;"),
            new Snippet("bug.py", "1 fonctionnalité ajoutée", Outcome.Happy, false,
                "def corriger(bug):",
                "    return \"fonctionnalite\"",
                "",
                "corriger(bug)"),
            new Snippet("salut.cs", "Group DH! Group DH! Group DH!", Outcome.Happy, false,
                "for (int i = 0; i < 3; i++)",
                "    Dire(\"Group DH!\");"),
            new Snippet("pense.js", "^C  Trop longtemps réfléchi.", Outcome.Think, true,
                "while (true) {",
                "  reflechir();",
                "}"),
            new Snippet("icarus.css", "Style appliqué", Outcome.Happy, false,
                ".icarus {",
                "  forme: hexagone;",
                "  couleur: #4f94f0;",
                "  classe: 100%;",
                "}"),
            new Snippet("ia.py", "ModuleNotFoundError: cerveau", Outcome.Dizzy, true,
                "import cerveau",
                "",
                "cerveau.reflechir()"),
            new Snippet("terminal", "À plus tard !", Outcome.Sleep, false,
                "$ sudo dormir --heures 8",
                "[sudo] mot de passe : ********"),
            new Snippet("bonjour.go", "Bonjour, {name} !", Outcome.Happy, false,
                "func main() {",
                "  fmt.Println(\"Bonjour, {name} !\")",
                "}"),
            new Snippet("pizza.rs", "Commande passée", Outcome.Happy, false,
                "let pizza = Pizza::new()",
                "  .avec(\"extra fromage\")",
                "  .commander();"),
            new Snippet("regex.js", "Aucune idée de ce que ça fait", Outcome.Dizzy, true,
                "const r = /^(?:[a-z0-9!#$%&'*+]",
                "  +(?:\\.[a-z0-9!#$%&'*+])*)$/;"),
        };

        static readonly Snippet[] German =
        {
            new Snippet("kaffee.js", "Fertig. 0 Fehler.", Outcome.Happy, false,
                "while (kaffee < 1) {",
                "  kaffee = kocheKaffee();",
                "}",
                "arbeite();"),
            new Snippet("deploy.ts", "Error: Nein.", Outcome.Dizzy, true,
                "if (tag === \"freitag\") {",
                "  throw new Error(\"Nein.\");",
                "}",
                "deploy();"),
            new Snippet("terminal", "3 Commits gepusht", Outcome.Happy, false,
                "$ git commit -m \"fix\"",
                "$ git commit -m \"fix 2\"",
                "$ git commit -m \"echter fix\"",
                "$ git push"),
            new Snippet("kekse.sql", "0 Zeilen gefunden.", Outcome.Dizzy, true,
                "SELECT *",
                "FROM kekse",
                "WHERE gegessen = false;"),
            new Snippet("bug.py", "1 Feature hinzugefügt", Outcome.Happy, false,
                "def behebe(bug):",
                "    return \"feature\"",
                "",
                "behebe(bug)"),
            new Snippet("gruss.cs", "Group DH! Group DH! Group DH!", Outcome.Happy, false,
                "for (int i = 0; i < 3; i++)",
                "    Sage(\"Group DH!\");"),
            new Snippet("denke.js", "^C  Zu lange nachgedacht.", Outcome.Think, true,
                "while (true) {",
                "  denkeNach();",
                "}"),
            new Snippet("icarus.css", "Stil angewendet", Outcome.Happy, false,
                ".icarus {",
                "  form: sechseck;",
                "  farbe: #4f94f0;",
                "  coolness: 100%;",
                "}"),
            new Snippet("ki.py", "ModuleNotFoundError: gehirn", Outcome.Dizzy, true,
                "import gehirn",
                "",
                "gehirn.denke_nach()"),
            new Snippet("terminal", "Bis später!", Outcome.Sleep, false,
                "$ sudo schlafe --stunden 8",
                "[sudo] Passwort: ********"),
            new Snippet("hallo.go", "Hallo, {name}!", Outcome.Happy, false,
                "func main() {",
                "  fmt.Println(\"Hallo, {name}!\")",
                "}"),
            new Snippet("pizza.rs", "Bestellung aufgegeben", Outcome.Happy, false,
                "let pizza = Pizza::new()",
                "  .mit(\"extra Käse\")",
                "  .bestelle();"),
            new Snippet("regex.js", "Keine Ahnung, was das macht", Outcome.Dizzy, true,
                "const r = /^(?:[a-z0-9!#$%&'*+]",
                "  +(?:\\.[a-z0-9!#$%&'*+])*)$/;"),
        };

        public static Snippet[] Snippets { get { return Choose(English, Dutch, French, German); } }

        static T Choose<T>(T english, T dutch, T french, T german)
        {
            switch (Settings.Language)
            {
                case "nl": return dutch;
                case "fr": return french;
                case "de": return german;
                default: return english;
            }
        }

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
        static readonly string[] ClimbingEn = { "Jetpack on!", "Up, up and away!", "Who needs stairs?" };
        static readonly string[] ClimbingNl = { "Jetpack aan!", "Hup, naar boven!", "Wie heeft er trappen nodig?" };
        static readonly string[] HangingEn = { "I can see my house from here!", "My fuel is running low...", "Great view." };
        static readonly string[] HangingNl = { "Ik zie mijn huis van hier!", "Mijn brandstof raakt op...", "Uitzicht is top." };

        static readonly string[] ChatFr =
        {
            "Je suis une IA avancée. Vraiment.",
            "Tu as déjà commit ?",
            "Ctrl+S. Juste au cas où.",
            "Double-clique sur moi pour les apps DH !",
            "Je n'ai pas de bugs. Que des fonctionnalités.",
            "Je réfléchis... aux biscuits.",
            "Ça marche sur ma machine.",
            "Je vide juste mon cache.",
            "Tu savais que je suis un hexagone ?",
            "Tabulations ou espaces ? Tabulations.",
            "Tu as regardé DHMail ?",
            "Je sais grimper sur tes fenêtres.",
            "Essaie de me lancer sur une fenêtre !",
            "404 : motivation introuvable.",
            "Je tourne à 100 % de puissance hexagonale.",
            "Encore une ligne de code. Promis.",
            "Bonjour, {name} !",
            "{name}, tu assures aujourd'hui.",
        };

        static readonly string[] ChatDe =
        {
            "Ich bin eine fortgeschrittene KI. Wirklich.",
            "Hast du schon committet?",
            "Strg+S. Nur zur Sicherheit.",
            "Doppelklick auf mich für die DH-Apps!",
            "Ich habe keine Bugs. Nur Features.",
            "Ich denke nach... über Kekse.",
            "Läuft auf meinem Rechner.",
            "Ich leere nur kurz meinen Cache.",
            "Wusstest du, dass ich ein Sechseck bin?",
            "Tabs oder Leerzeichen? Tabs.",
            "Schon in DHMail geschaut?",
            "Ich kann auf deine Fenster klettern.",
            "Wirf mich doch mal auf ein Fenster!",
            "404: Motivation nicht gefunden.",
            "Ich laufe mit 100 % Sechseck-Power.",
            "Noch eine Zeile Code. Versprochen.",
            "Hallo, {name}!",
            "{name}, du machst das heute super.",
        };

        static readonly string[] LedgeFr = { "Belle vue d'ici.", "Je vois ton bureau !", "Ne bouge pas, d'accord ?", "Altitude : 1 fenêtre." };
        static readonly string[] LedgeDe = { "Schöne Aussicht von hier.", "Ich sehe deinen Desktop!", "Nicht bewegen, okay?", "Höhe: 1 Fenster." };
        static readonly string[] PokedFr = { "Hé !", "Ça chatouille !", "Oui ?", "Je travaille !", "Hihi." };
        static readonly string[] PokedDe = { "Hey!", "Das kitzelt!", "Ja?", "Ich arbeite!", "Hihi." };
        static readonly string[] ThrownFr = { "Youpiii !", "Pose-moi !", "Je vole !", "Plus haut !" };
        static readonly string[] ThrownDe = { "Juhuuu!", "Lass mich runter!", "Ich kann fliegen!", "Höher!" };
        static readonly string[] WokenFr = { "Je ne dormais pas, je compilais.", "Encore cinq minutes...", "Hein ? Quoi ? Je suis réveillé !" };
        static readonly string[] WokenDe = { "Ich habe nicht geschlafen, ich habe kompiliert.", "Noch fünf Minuten...", "Hä? Was? Ich bin wach!" };
        static readonly string[] DizzyFr = { "Tout tourne...", "Je vois des étoiles.", "Où suis-je ?" };
        static readonly string[] DizzyDe = { "Alles dreht sich...", "Ich sehe Sterne.", "Wo bin ich?" };
        static readonly string[] ClimbingFr = { "Jetpack activé !", "Hop, vers le haut !", "Qui a besoin d'escaliers ?" };
        static readonly string[] ClimbingDe = { "Jetpack an!", "Ab nach oben!", "Wer braucht schon Treppen?" };
        static readonly string[] HangingFr = { "Je vois ma maison d'ici !", "Plus beaucoup de carburant...", "Super vue." };
        static readonly string[] HangingDe = { "Ich sehe mein Haus von hier!", "Mein Sprit wird knapp...", "Tolle Aussicht." };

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

        static readonly string[][] TalksFr =
        {
            new[] { "SYN", "SYN-ACK", "ACK", "Connectés !" },
            new[] { "ping", "pong", "ping", "pong", "Tu as gagné." },
            new[] { "01001000 01101001", "01010011 01100001 01101100 01110101 01110100!", "Haha, bien vu." },
            new[] { "git pull ami", "Already up to date.", "Super !" },
            new[] { "await cafe()", "Promise<cafe> { pending }", "...", "Resolved!" },
            new[] { "sudo tape-m-en-cinq", "Accès autorisé.", "*tape dans la main*" },
            new[] { "GET /nouvelles HTTP/1.1", "200 OK", "{ \"nouvelles\": \"rien\" }", "Ennuyeux." },
            new[] { "if (toi == cool)", "return true;", "Je le savais." },
            new[] { "0x4F94F0 ?", "0x4F94F0 !", "Même couleur !" },
            new[] { "Combien de bugs aujourd'hui ?", "while(bugs > 0) bugs++;", "Aïe." },
            new[] { "TODO: marcher", "TODO: papoter", "// fait" },
            new[] { "rm -rf /travail", "Permission denied.", "Dommage." },
            new[] { "tabulations ?", "espaces !", "TABULATIONS !", "...amis ?", "Amis." },
        };

        static readonly string[][] TalksDe =
        {
            new[] { "SYN", "SYN-ACK", "ACK", "Verbunden!" },
            new[] { "ping", "pong", "ping", "pong", "Du gewinnst." },
            new[] { "01001000 01101001", "01001000 01100001 01101100 01101100 01101111!", "Haha, gut." },
            new[] { "git pull freund", "Already up to date.", "Super!" },
            new[] { "await kaffee()", "Promise<kaffee> { pending }", "...", "Resolved!" },
            new[] { "sudo high-five", "Zugriff gewährt.", "*high five*" },
            new[] { "GET /neuigkeiten HTTP/1.1", "200 OK", "{ \"neuigkeiten\": \"nichts\" }", "Langweilig." },
            new[] { "if (du == cool)", "return true;", "Wusste ich doch." },
            new[] { "0x4F94F0?", "0x4F94F0!", "Gleiche Farbe!" },
            new[] { "Wie viele Bugs heute?", "while(bugs > 0) bugs++;", "Oje." },
            new[] { "TODO: laufen", "TODO: plaudern", "// erledigt" },
            new[] { "rm -rf /arbeit", "Permission denied.", "Schade." },
            new[] { "Tabs?", "Leerzeichen!", "TABS!", "...Freunde?", "Freunde." },
        };

        public static string[][] Talks { get { return Choose(TalksEn, TalksNl, TalksFr, TalksDe); } }

        static string Pick(Random rnd, string[] english, string[] dutch, string[] french, string[] german)
        {
            var list = Choose(english, dutch, french, german);
            return Personal(list[rnd.Next(list.Length)]);
        }

        public static string Personal(string text)
        {
            if (text.IndexOf("{name}") < 0) return text;
            string name = string.IsNullOrEmpty(Settings.Name) ? Settings.T("friend", "vriend", "l'ami", "Freund") : Settings.Name;
            return text.Replace("{name}", name);
        }

        public static string Chatter(Random rnd)
        {
            var now = DateTime.Now;
            if (rnd.NextDouble() < 0.35)
            {
                if (now.Hour >= 23 || now.Hour < 5) return Personal(Settings.T("It's late, {name}. Bedtime?", "Het is al laat, {name}. Slapen?", "Il est tard, {name}. Au lit ?", "Es ist spät, {name}. Schlafenszeit?"));
                if (now.DayOfWeek == DayOfWeek.Friday && now.Hour >= 14) return Settings.T("No deploys on Friday!", "Niet deployen op vrijdag!", "Pas de déploiement le vendredi !", "Freitags wird nicht deployt!");
                if (now.DayOfWeek == DayOfWeek.Monday && now.Hour < 11) return Settings.T("Monday. Coffee first.", "Maandag. Eerst koffie.", "Lundi. D'abord un café.", "Montag. Erst mal Kaffee.");
                if (now.Hour == 12 || (now.Hour == 13 && now.Minute < 30)) return Settings.T("Lunch time?", "Lunchtijd?", "L'heure du déjeuner ?", "Mittagspause?");
                if (now.Hour == 16 && now.Minute >= 30) return Settings.T("Almost done for today!", "Bijna klaar voor vandaag!", "Presque fini pour aujourd'hui !", "Fast fertig für heute!");
            }
            return Pick(rnd, ChatEn, ChatNl, ChatFr, ChatDe);
        }

        public static string Greeting()
        {
            int hour = DateTime.Now.Hour;
            string part = hour < 6 ? Settings.T("Good night", "Goeienacht", "Bonne nuit", "Gute Nacht")
                : hour < 12 ? Settings.T("Good morning", "Goeiemorgen", "Bonjour", "Guten Morgen")
                : hour < 18 ? Settings.T("Good afternoon", "Goeiemiddag", "Bon après-midi", "Guten Tag")
                : Settings.T("Good evening", "Goeieavond", "Bonsoir", "Guten Abend");
            return string.IsNullOrEmpty(Settings.Name) ? part + "!" : part + ", " + Settings.Name + "!";
        }

        public static string OnLedge(Random rnd) { return Pick(rnd, LedgeEn, LedgeNl, LedgeFr, LedgeDe); }
        public static string OnPoke(Random rnd) { return Pick(rnd, PokedEn, PokedNl, PokedFr, PokedDe); }
        public static string OnThrow(Random rnd) { return Pick(rnd, ThrownEn, ThrownNl, ThrownFr, ThrownDe); }
        public static string OnWake(Random rnd) { return Pick(rnd, WokenEn, WokenNl, WokenFr, WokenDe); }
        public static string OnDizzy(Random rnd) { return Pick(rnd, DizzyEn, DizzyNl, DizzyFr, DizzyDe); }
        public static string OnClimb(Random rnd) { return Pick(rnd, ClimbingEn, ClimbingNl, ClimbingFr, ClimbingDe); }
        public static string OnHang(Random rnd) { return Pick(rnd, HangingEn, HangingNl, HangingFr, HangingDe); }
    }
}