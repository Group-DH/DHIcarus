/**
    * @author Group DH Team
    * @see https://group-dh.com
    * @since 11/12/2026
**/

using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace DHIcarus
{
    enum LinkState { Off, Idle, Calling, Asking, Controlling, Controlled }

    sealed class Link : IDisposable
    {
        readonly Control ui;
        readonly Share share = new Share();
        readonly object gate = new object();
        readonly Queue<byte[]> outbox = new Queue<byte[]>();
        readonly AutoResetEvent outboxSignal = new AutoResetEvent(false);
        readonly Dictionary<string, DateTime> refused = new Dictionary<string, DateTime>();
        Discovery discovery;
        TcpListener listener;
        Channel channel;
        byte[] pendingMove;
        DateTime lastHeard, startedAt;
        System.Threading.Timer heartbeat;
        AcceptDialog asking;
        Banner banner;
        string lastClip;
        uint clipSeq;

        public LinkState State { get; private set; }
        public string PeerTitle { get; private set; }
        public IPAddress PeerAddress { get; private set; }
        public string Code { get; private set; }
        public string Error { get; private set; }
        public event Action Changed;
        public event Action<string> Notice;

        public Link(Control ui)
        {
            this.ui = ui;
        }

        public Peer[] Peers { get { var d = discovery; return d == null ? new Peer[0] : d.Peers; } }

        public void Start()
        {
            if (State != LinkState.Off) return;
            Error = null;
            try
            {
                discovery = new Discovery();
                discovery.Changed += Raise;
                listener = new TcpListener(IPAddress.Any, Wire.TcpPort);
                listener.Start();
                new Thread(AcceptLoop) { IsBackground = true, Name = "Icarus link" }.Start();
                heartbeat = new System.Threading.Timer(s => Beat(), null, 1000, 1000);
                State = LinkState.Idle;
            }
            catch (Exception e)
            {
                Error = Settings.T("Could not open the network: ", "Kon het netwerk niet openen: ", "Impossible d'ouvrir le réseau : ", "Netzwerk konnte nicht geöffnet werden: ") + e.Message;
                StopNetwork();
            }
            Raise();
        }

        public void Stop()
        {
            Close(false);
            StopNetwork();
            State = LinkState.Off;
            Raise();
        }

        void StopNetwork()
        {
            if (heartbeat != null) heartbeat.Dispose();
            heartbeat = null;
            if (discovery != null) discovery.Dispose();
            discovery = null;
            if (listener != null) try { listener.Stop(); } catch { }
            listener = null;
        }

        void Raise()
        {
            try { ui.BeginInvoke(new Action(() => { var handler = Changed; if (handler != null) handler(); })); } catch { }
        }

        void Say(string text)
        {
            try { ui.BeginInvoke(new Action(() => { var handler = Notice; if (handler != null) handler(text); })); } catch { }
        }

        void AcceptLoop()
        {
            var socket = listener;
            while (socket != null && socket == listener)
            {
                TcpClient client;
                try { client = socket.AcceptTcpClient(); }
                catch { return; }
                ThreadPool.QueueUserWorkItem(s => Incoming(client));
            }
        }

        void Incoming(TcpClient client)
        {
            var address = ((IPEndPoint)client.Client.RemoteEndPoint).Address;
            lock (gate)
            {
                DateTime until;
                bool blocked = refused.TryGetValue(address.ToString(), out until) && until > DateTime.UtcNow;
                if (!Wire.Private(address) || blocked || State != LinkState.Idle)
                {
                    client.Close();
                    return;
                }
                State = LinkState.Asking;
                startedAt = DateTime.UtcNow;
            }
            Channel taken;
            try { taken = Channel.Take(client); }
            catch
            {
                lock (gate) if (State == LinkState.Asking && channel == null) State = LinkState.Idle;
                return;
            }
            lock (gate)
            {
                if (State != LinkState.Asking) { taken.Dispose(); return; }
                Begin(taken);
                PeerTitle = taken.Title;
                PeerAddress = taken.Address;
                Error = null;
                Code = taken.Code;
            }
            Raise();
            ui.BeginInvoke(new Action(() =>
            {
                if (State != LinkState.Asking || channel != taken) return;
                asking = new AcceptDialog(taken.Title, taken.Code, Answer);
                asking.Show();
                asking.Activate();
            }));
        }

        void Answer(bool yes)
        {
            asking = null;
            Channel current;
            lock (gate)
            {
                current = channel;
                if (State != LinkState.Asking || current == null) return;
                if (!yes)
                {
                    refused[current.Address.ToString()] = DateTime.UtcNow.AddSeconds(30);
                    Enqueue(Msg.Make(Msg.Deny), false);
                }
            }
            if (!yes)
            {
                ThreadPool.QueueUserWorkItem(s => { Thread.Sleep(300); Close(false); });
                return;
            }
            clipSeq = Native.GetClipboardSequenceNumber();
            share.StartControlled((message, move) =>
            {
                Enqueue(message, move);
                if (message.Length > 0 && message[0] == Msg.Leave) SyncClipboard();
            }, () => Close(true));
            bool live;
            lock (gate)
            {
                live = channel == current && State == LinkState.Asking;
                if (live) State = LinkState.Controlled;
            }
            if (!live)
            {
                share.Stop();
                return;
            }
            Enqueue(Msg.Make(Msg.Accept), false);
            banner = new Banner(Settings.T("Used by ", "In gebruik door ", "Utilisé par ", "Verwendet von ") + current.Title + "  ·  " + Settings.T("press Esc 3 times to stop", "druk 3× op Esc om te stoppen", "appuyez 3 fois sur Échap pour arrêter", "drücke 3× Esc zum Beenden"));
            banner.Show();
            Say(Settings.T("Your keyboard and mouse now belong to ", "Je toetsenbord en muis zijn nu van ", "Votre clavier et votre souris sont à ", "Tastatur und Maus gehören jetzt ") + current.Title + ".");
            Raise();
        }

        public void Connect(Peer peer)
        {
            lock (gate)
            {
                if (State != LinkState.Idle) return;
                State = LinkState.Calling;
                PeerTitle = peer.Title;
                PeerAddress = peer.Address;
                Code = null;
                Error = null;
                startedAt = DateTime.UtcNow;
            }
            Raise();
            ThreadPool.QueueUserWorkItem(s =>
            {
                Channel opened;
                try { opened = Channel.Open(peer.Address, peer.Port); }
                catch
                {
                    lock (gate) if (State == LinkState.Calling && channel == null) State = LinkState.Idle;
                    Error = Settings.T("Could not reach ", "Kon niet verbinden met ", "Impossible de joindre ", "Keine Verbindung zu ") + peer.Title + ".";
                    Raise();
                    return;
                }
                lock (gate)
                {
                    if (State != LinkState.Calling) { opened.Dispose(); return; }
                    Begin(opened);
                    Code = opened.Code;
                }
                Raise();
            });
        }

        public void Disconnect()
        {
            Close(true);
        }

        void Begin(Channel opened)
        {
            channel = opened;
            lastHeard = DateTime.UtcNow;
            lock (outbox)
            {
                outbox.Clear();
                pendingMove = null;
            }
            new Thread(() => ReadLoop(opened)) { IsBackground = true, Name = "Icarus link read" }.Start();
            new Thread(() => WriteLoop(opened)) { IsBackground = true, Name = "Icarus link write" }.Start();
        }

        void Enqueue(byte[] message, bool move)
        {
            lock (outbox)
            {
                if (move && pendingMove != null)
                {
                    int dx = Msg.Int(pendingMove, 0) + Msg.Int(message, 0), dy = Msg.Int(pendingMove, 1) + Msg.Int(message, 1);
                    var merged = Msg.Make(Msg.Move, dx, dy);
                    Buffer.BlockCopy(merged, 0, pendingMove, 0, merged.Length);
                    return;
                }
                outbox.Enqueue(message);
                pendingMove = move ? message : null;
            }
            outboxSignal.Set();
        }

        void WriteLoop(Channel mine)
        {
            try
            {
                while (channel == mine)
                {
                    outboxSignal.WaitOne(500);
                    while (true)
                    {
                        byte[] next;
                        lock (outbox)
                        {
                            if (outbox.Count == 0) break;
                            next = outbox.Dequeue();
                            if (next == pendingMove) pendingMove = null;
                        }
                        mine.Send(next);
                    }
                }
            }
            catch { ThreadPool.QueueUserWorkItem(s => Close(false, mine)); }
        }

        void ReadLoop(Channel mine)
        {
            try { Native.SetThreadDpiAwarenessContext(new IntPtr(-4)); } catch { }
            try
            {
                while (channel == mine)
                {
                    byte[] message = mine.Receive();
                    lastHeard = DateTime.UtcNow;
                    if (message.Length == 0) continue;
                    switch (message[0])
                    {
                        case Msg.Ping:
                            break;
                        case Msg.Bye:
                            Close(false, mine);
                            return;
                        case Msg.Accept:
                            Accepted(mine);
                            break;
                        case Msg.Deny:
                            Error = Settings.T("The other computer said no.", "De andere computer heeft geweigerd.", "L'autre ordinateur a refusé.", "Der andere Computer hat abgelehnt.");
                            Close(false, mine);
                            return;
                        case Msg.Clip:
                            if ((State == LinkState.Controlling || State == LinkState.Controlled) && message.Length > 1 && message.Length <= 1024 * 1024 + 1)
                            {
                                string text = Encoding.UTF8.GetString(message, 1, message.Length - 1);
                                ui.BeginInvoke(new Action(() =>
                                {
                                    lastClip = text;
                                    try { Clipboard.SetText(text); } catch { }
                                }));
                            }
                            break;
                        case Msg.Leave:
                            if (State == LinkState.Controlling || State == LinkState.Controlled) share.Receive(message);
                            break;
                        default:
                            if (State == LinkState.Controlled) share.Receive(message);
                            break;
                    }
                }
            }
            catch { Close(false, mine); }
        }

        void Accepted(Channel mine)
        {
            lock (gate)
            {
                if (State != LinkState.Calling || channel != mine) return;
                State = LinkState.Controlling;
            }
            clipSeq = Native.GetClipboardSequenceNumber();
            share.StartController(Math.Max(0, Math.Min(3, Settings.LinkSide)), Enqueue, SyncClipboard);
            bool live;
            lock (gate) live = channel == mine && State == LinkState.Controlling;
            if (!live)
            {
                share.Stop();
                return;
            }
            Say(Settings.T("Connected with ", "Verbonden met ", "Connecté à ", "Verbunden mit ") + mine.Title + "! " + Settings.T("Move your mouse over the edge.", "Schuif je muis over de rand.", "Glissez la souris au-delà du bord.", "Schiebe die Maus über den Rand."));
            Raise();
        }

        void SyncClipboard()
        {
            try
            {
                ui.BeginInvoke(new Action(() =>
                {
                    uint seq = Native.GetClipboardSequenceNumber();
                    if (seq == clipSeq) return;
                    clipSeq = seq;
                    string text = null;
                    try { if (Clipboard.ContainsText()) text = Clipboard.GetText(); } catch { }
                    if (string.IsNullOrEmpty(text) || text == lastClip || Encoding.UTF8.GetByteCount(text) > 1024 * 1024) return;
                    lastClip = text;
                    if (State == LinkState.Controlling || State == LinkState.Controlled) Enqueue(Msg.Text(Msg.Clip, text), false);
                }));
            }
            catch { }
        }

        void Beat()
        {
            Channel current;
            LinkState state;
            lock (gate)
            {
                current = channel;
                state = State;
            }
            if (current == null)
            {
                if ((state == LinkState.Calling || state == LinkState.Asking) && (DateTime.UtcNow - startedAt).TotalSeconds > 20)
                    lock (gate) if (channel == null && State == state) State = LinkState.Idle;
                Raise();
                return;
            }
            Enqueue(Msg.Make(Msg.Ping), false);
            if ((DateTime.UtcNow - lastHeard).TotalSeconds > 5) Close(false, current);
            else if ((state == LinkState.Calling || state == LinkState.Asking) && (DateTime.UtcNow - startedAt).TotalSeconds > 45) Close(true, current);
            if (state == LinkState.Controlling || state == LinkState.Controlled) SyncClipboard();
            Raise();
        }

        void Close(bool polite)
        {
            Close(polite, null);
        }

        void Close(bool polite, Channel only)
        {
            Channel current;
            LinkState was;
            lock (gate)
            {
                current = channel;
                if (only != null && current != only) return;
                was = State;
                channel = null;
                if (State != LinkState.Off) State = LinkState.Idle;
            }
            share.Stop();
            if (current != null)
            {
                if (polite) try { current.Send(Msg.Make(Msg.Bye)); } catch { }
                current.Dispose();
            }
            outboxSignal.Set();
            ui.BeginInvoke(new Action(() =>
            {
                if (asking != null) { asking.Dismiss(); asking = null; }
                if (banner != null) { banner.Close(); banner = null; }
            }));
            if (was == LinkState.Controlling || was == LinkState.Controlled)
                Say(Settings.T("The connection with ", "De verbinding met ", "La connexion avec ", "Die Verbindung mit ") + PeerTitle + Settings.T(" has ended.", " is verbroken.", " est terminée.", " wurde beendet."));
            Raise();
        }

        public void Dispose()
        {
            Stop();
            share.Dispose();
        }
    }
}