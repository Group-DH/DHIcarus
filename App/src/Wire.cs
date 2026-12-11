/**
    * @author Group DH Team
    * @see https://group-dh.com
    * @since 11/12/2026
**/

using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace DHIcarus
{
    sealed class Peer
    {
        public string Id, Machine, User;
        public IPAddress Address;
        public int Port;
        public DateTime Seen;

        public string Title { get { return Wire.Title(User, Machine); } }
    }

    static class Wire
    {
        public const string Magic = "DHICARUS1";
        public const int UdpPort = 47811, TcpPort = 47812;

        public static bool Private(IPAddress address)
        {
            if (address == null || address.AddressFamily != AddressFamily.InterNetwork) return false;
            var b = address.GetAddressBytes();
            return b[0] == 10 || (b[0] == 172 && b[1] >= 16 && b[1] <= 31) || (b[0] == 192 && b[1] == 168) || (b[0] == 169 && b[1] == 254);
        }

        public static string Clean(string text, int max)
        {
            var sb = new StringBuilder();
            foreach (char c in text ?? "") if (!char.IsControl(c)) sb.Append(c);
            string s = sb.ToString().Trim();
            return s.Length > max ? s.Substring(0, max) : s;
        }

        public static string Title(string user, string machine)
        {
            return string.IsNullOrEmpty(user) ? machine : user + " · " + machine;
        }
    }

    sealed class Discovery : IDisposable
    {
        public readonly string Id = Guid.NewGuid().ToString("N");
        readonly Dictionary<string, Peer> peers = new Dictionary<string, Peer>();
        readonly UdpClient udp;
        readonly Thread listener;
        readonly Timer announcer;
        volatile bool stopped;
        public event Action Changed;

        public Discovery()
        {
            udp = new UdpClient();
            udp.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
            udp.EnableBroadcast = true;
            udp.Client.Bind(new IPEndPoint(IPAddress.Any, Wire.UdpPort));
            listener = new Thread(Listen) { IsBackground = true, Name = "Icarus discovery" };
            listener.Start();
            announcer = new Timer(s => Announce(false), null, 0, 2000);
        }

        public Peer[] Peers
        {
            get
            {
                lock (peers)
                {
                    var now = DateTime.UtcNow;
                    var list = new List<Peer>();
                    foreach (var p in peers.Values) if ((now - p.Seen).TotalSeconds < 7) list.Add(p);
                    list.Sort((a, b) => string.Compare(a.Title, b.Title, StringComparison.OrdinalIgnoreCase));
                    return list.ToArray();
                }
            }
        }

        void Announce(bool bye)
        {
            if (stopped && !bye) return;
            string text = Wire.Magic + "\n" + (bye ? "bye" : "here") + "\n" + Id + "\n" + Wire.Clean(Environment.MachineName, 32) + "\n" + Wire.Clean(Settings.Name, 32) + "\n" + Wire.TcpPort;
            byte[] data = Encoding.UTF8.GetBytes(text);
            foreach (var target in Targets())
            {
                try { udp.Send(data, data.Length, new IPEndPoint(target, Wire.UdpPort)); } catch { }
            }
        }

        static List<IPAddress> Targets()
        {
            var list = new List<IPAddress> { IPAddress.Broadcast };
            try
            {
                foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (nic.OperationalStatus != OperationalStatus.Up || nic.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                    foreach (var unicast in nic.GetIPProperties().UnicastAddresses)
                    {
                        if (unicast.IPv4Mask == null || !Wire.Private(unicast.Address)) continue;
                        byte[] a = unicast.Address.GetAddressBytes(), m = unicast.IPv4Mask.GetAddressBytes();
                        if (m.Length != 4) continue;
                        for (int i = 0; i < 4; i++) a[i] = (byte)(a[i] | ~m[i]);
                        var broadcast = new IPAddress(a);
                        if (!list.Contains(broadcast)) list.Add(broadcast);
                    }
                }
            }
            catch { }
            return list;
        }

        void Listen()
        {
            var from = new IPEndPoint(IPAddress.Any, 0);
            while (!stopped)
            {
                byte[] data;
                try { data = udp.Receive(ref from); }
                catch
                {
                    if (stopped) return;
                    Thread.Sleep(200);
                    continue;
                }
                if (data.Length > 512 || !Wire.Private(from.Address)) continue;
                string[] parts = Encoding.UTF8.GetString(data).Split('\n');
                if (parts.Length != 6 || parts[0] != Wire.Magic || parts[2] == Id || parts[2].Length != 32) continue;
                int port;
                if (!int.TryParse(parts[5], out port) || port < 1 || port > 65535) continue;
                bool changed = false;
                lock (peers)
                {
                    if (parts[1] == "bye") changed = peers.Remove(parts[2]);
                    else if (parts[1] == "here")
                    {
                        Peer peer;
                        if (!peers.TryGetValue(parts[2], out peer))
                        {
                            peer = new Peer { Id = parts[2] };
                            peers[parts[2]] = peer;
                            changed = true;
                        }
                        peer.Machine = Wire.Clean(parts[3], 32);
                        peer.User = Wire.Clean(parts[4], 32);
                        peer.Address = from.Address;
                        peer.Port = port;
                        peer.Seen = DateTime.UtcNow;
                    }
                }
                var handler = Changed;
                if (changed && handler != null) handler();
            }
        }

        public void Dispose()
        {
            stopped = true;
            announcer.Dispose();
            Announce(true);
            try { udp.Close(); } catch { }
        }
    }

    sealed class Channel : IDisposable
    {
        const int MaxFrame = 4 * 1024 * 1024;
        readonly TcpClient client;
        readonly NetworkStream stream;
        readonly object sendLock = new object();
        readonly RNGCryptoServiceProvider random = new RNGCryptoServiceProvider();
        readonly AesCryptoServiceProvider aesOut = new AesCryptoServiceProvider { Mode = CipherMode.CBC, Padding = PaddingMode.PKCS7 };
        readonly AesCryptoServiceProvider aesIn = new AesCryptoServiceProvider { Mode = CipherMode.CBC, Padding = PaddingMode.PKCS7 };
        HMACSHA256 macOut, macIn;
        byte[] keyOut, keyIn;
        ulong sendSeq, receiveSeq;

        public string Code { get; private set; }
        public string RemoteUser { get; private set; }
        public string RemoteMachine { get; private set; }
        public IPAddress Address { get; private set; }
        public string Title { get { return Wire.Title(RemoteUser, RemoteMachine); } }

        Channel(TcpClient client)
        {
            this.client = client;
            client.NoDelay = true;
            stream = client.GetStream();
            Address = ((IPEndPoint)client.Client.RemoteEndPoint).Address;
        }

        public static Channel Open(IPAddress address, int port)
        {
            var client = new TcpClient(AddressFamily.InterNetwork);
            try
            {
                var result = client.BeginConnect(address, port, null, null);
                if (!result.AsyncWaitHandle.WaitOne(5000)) throw new IOException("No answer");
                client.EndConnect(result);
            }
            catch
            {
                client.Close();
                throw;
            }
            var channel = new Channel(client);
            try { channel.Handshake(true); }
            catch
            {
                channel.Dispose();
                throw;
            }
            return channel;
        }

        public static Channel Take(TcpClient client)
        {
            var channel = new Channel(client);
            try { channel.Handshake(false); }
            catch
            {
                channel.Dispose();
                throw;
            }
            return channel;
        }

        void Handshake(bool initiator)
        {
            client.ReceiveTimeout = client.SendTimeout = 10000;
            using (var ecdh = new ECDiffieHellmanCng(256))
            {
                ecdh.KeyDerivationFunction = ECDiffieHellmanKeyDerivationFunction.Hash;
                ecdh.HashAlgorithm = CngAlgorithm.Sha256;
                byte[] nonce = new byte[32];
                random.GetBytes(nonce);
                byte[] mine = Hello(ecdh.PublicKey.ToByteArray(), nonce);
                byte[] theirs;
                using (var sha = SHA256.Create())
                {
                    if (initiator)
                    {
                        WriteFrame(sha.ComputeHash(mine));
                        theirs = ReadFrame(1024);
                        WriteFrame(mine);
                    }
                    else
                    {
                        byte[] promise = ReadFrame(32);
                        WriteFrame(mine);
                        theirs = ReadFrame(1024);
                        byte[] check = sha.ComputeHash(theirs);
                        int diff = promise.Length ^ check.Length;
                        for (int i = 0; i < Math.Min(promise.Length, check.Length); i++) diff |= promise[i] ^ check[i];
                        if (diff != 0) throw new InvalidDataException();
                    }
                }
                string user, machine;
                byte[] theirKey = ParseHello(theirs, out user, out machine);
                byte[] secret;
                using (var key = ECDiffieHellmanCngPublicKey.FromByteArray(theirKey, CngKeyBlobFormat.EccPublicBlob))
                    secret = ecdh.DeriveKeyMaterial(key);
                byte[] transcript;
                using (var sha = SHA256.Create())
                    transcript = sha.ComputeHash(Join(initiator ? mine : theirs, initiator ? theirs : mine));
                byte[] a2bKey = Derive(secret, "a2b key", transcript), a2bMac = Derive(secret, "a2b mac", transcript);
                byte[] b2aKey = Derive(secret, "b2a key", transcript), b2aMac = Derive(secret, "b2a mac", transcript);
                keyOut = initiator ? a2bKey : b2aKey;
                keyIn = initiator ? b2aKey : a2bKey;
                macOut = new HMACSHA256(initiator ? a2bMac : b2aMac);
                macIn = new HMACSHA256(initiator ? b2aMac : a2bMac);
                byte[] code = Derive(secret, "code", transcript);
                uint number = (((uint)code[0] << 24) | ((uint)code[1] << 16) | ((uint)code[2] << 8) | code[3]) % 1000000;
                string digits = number.ToString("000000");
                Code = digits.Substring(0, 3) + " " + digits.Substring(3);
                RemoteUser = user;
                RemoteMachine = machine;
                Array.Clear(secret, 0, secret.Length);
            }
            client.ReceiveTimeout = 0;
            client.SendTimeout = 5000;
        }

        static byte[] Hello(byte[] key, byte[] nonce)
        {
            byte[] magic = Encoding.ASCII.GetBytes(Wire.Magic);
            byte[] name = Encoding.UTF8.GetBytes(Wire.Clean(Settings.Name, 32) + "\n" + Wire.Clean(Environment.MachineName, 32));
            using (var ms = new MemoryStream())
            {
                ms.Write(magic, 0, magic.Length);
                ms.WriteByte((byte)key.Length);
                ms.Write(key, 0, key.Length);
                ms.Write(nonce, 0, nonce.Length);
                ms.WriteByte((byte)name.Length);
                ms.Write(name, 0, name.Length);
                return ms.ToArray();
            }
        }

        static byte[] ParseHello(byte[] data, out string user, out string machine)
        {
            int magic = Wire.Magic.Length;
            if (data.Length < magic + 1 + 72 + 32 + 1 || Encoding.ASCII.GetString(data, 0, magic) != Wire.Magic) throw new InvalidDataException();
            int keyLength = data[magic];
            if (keyLength != 72 || data.Length < magic + 1 + keyLength + 32 + 1) throw new InvalidDataException();
            var key = new byte[keyLength];
            Buffer.BlockCopy(data, magic + 1, key, 0, keyLength);
            int at = magic + 1 + keyLength + 32;
            int nameLength = data[at];
            if (data.Length != at + 1 + nameLength) throw new InvalidDataException();
            string[] name = Encoding.UTF8.GetString(data, at + 1, nameLength).Split('\n');
            user = Wire.Clean(name[0], 32);
            machine = name.Length > 1 ? Wire.Clean(name[1], 32) : "";
            return key;
        }

        static byte[] Derive(byte[] secret, string label, byte[] transcript)
        {
            using (var hmac = new HMACSHA256(secret)) return hmac.ComputeHash(Join(Encoding.ASCII.GetBytes(label), transcript));
        }

        static byte[] Join(byte[] a, byte[] b)
        {
            var result = new byte[a.Length + b.Length];
            Buffer.BlockCopy(a, 0, result, 0, a.Length);
            Buffer.BlockCopy(b, 0, result, a.Length, b.Length);
            return result;
        }

        public void Send(byte[] message)
        {
            lock (sendLock)
            {
                byte[] iv = new byte[16];
                random.GetBytes(iv);
                byte[] cipher;
                using (var encryptor = aesOut.CreateEncryptor(keyOut, iv)) cipher = encryptor.TransformFinalBlock(message, 0, message.Length);
                var body = new byte[24 + cipher.Length + 32];
                ulong seq = sendSeq++;
                for (int i = 0; i < 8; i++) body[i] = (byte)(seq >> (56 - 8 * i));
                Buffer.BlockCopy(iv, 0, body, 8, 16);
                Buffer.BlockCopy(cipher, 0, body, 24, cipher.Length);
                byte[] mac = macOut.ComputeHash(body, 0, 24 + cipher.Length);
                Buffer.BlockCopy(mac, 0, body, 24 + cipher.Length, 32);
                WriteFrame(body);
            }
        }

        public byte[] Receive()
        {
            byte[] body = ReadFrame(MaxFrame + 64);
            int cipherLength = body.Length - 56;
            if (cipherLength < 16 || cipherLength % 16 != 0) throw new InvalidDataException();
            byte[] mac = macIn.ComputeHash(body, 0, 24 + cipherLength);
            int diff = 0;
            for (int i = 0; i < 32; i++) diff |= mac[i] ^ body[24 + cipherLength + i];
            if (diff != 0) throw new InvalidDataException();
            ulong seq = 0;
            for (int i = 0; i < 8; i++) seq = (seq << 8) | body[i];
            if (seq != receiveSeq) throw new InvalidDataException();
            receiveSeq++;
            var iv = new byte[16];
            Buffer.BlockCopy(body, 8, iv, 0, 16);
            using (var decryptor = aesIn.CreateDecryptor(keyIn, iv)) return decryptor.TransformFinalBlock(body, 24, cipherLength);
        }

        void WriteFrame(byte[] data)
        {
            var frame = new byte[4 + data.Length];
            frame[0] = (byte)(data.Length >> 24);
            frame[1] = (byte)(data.Length >> 16);
            frame[2] = (byte)(data.Length >> 8);
            frame[3] = (byte)data.Length;
            Buffer.BlockCopy(data, 0, frame, 4, data.Length);
            stream.Write(frame, 0, frame.Length);
        }

        byte[] ReadFrame(int max)
        {
            byte[] head = ReadExactly(4);
            int length = (head[0] << 24) | (head[1] << 16) | (head[2] << 8) | head[3];
            if (length <= 0 || length > max) throw new InvalidDataException();
            return ReadExactly(length);
        }

        byte[] ReadExactly(int count)
        {
            var buffer = new byte[count];
            int read = 0;
            while (read < count)
            {
                int n = stream.Read(buffer, read, count - read);
                if (n <= 0) throw new EndOfStreamException();
                read += n;
            }
            return buffer;
        }

        public void Dispose()
        {
            try { client.Close(); } catch { }
            aesOut.Dispose();
            aesIn.Dispose();
            if (macOut != null) macOut.Dispose();
            if (macIn != null) macIn.Dispose();
            random.Dispose();
        }
    }
}