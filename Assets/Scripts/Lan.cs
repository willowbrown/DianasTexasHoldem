using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using UnityEngine;

namespace HoldEm
{
    /// <summary>
    /// Finding each other with no server in between. A player looking for a table asks every computer on
    /// the home network, and every Tailscale peer if Tailscale is running; a hosting game answers. Any
    /// other table is joined by typing its address. The game itself is UDP on <see cref="GamePort"/>.
    /// </summary>
    public static class Lan
    {
        public const ushort GamePort = 7779;
        private const int FindPort = 7780;
        private const string Query = "HOLDEM?";
        private const string Answer = "HOLDEM!"; // followed by the number of free seats

        /// <summary>A browser cannot open the sockets this needs.</summary>
        public static bool Supported => Application.platform != RuntimePlatform.WebGLPlayer;

        /// <summary>Kept by the host, so that players looking for a table can find it.</summary>
        public sealed class Beacon : IDisposable
        {
            private readonly UdpClient socket;

            public Beacon()
            {
                try
                {
                    socket = Open();
                    socket.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                    socket.Client.Bind(new IPEndPoint(IPAddress.Any, FindPort));
                }
                catch (SocketException problem)
                {
                    // The table still works for anyone who types the address.
                    UnityEngine.Debug.LogWarning("The table cannot be listed: " + problem.Message);
                    socket?.Close();
                    socket = null;
                }
            }

            /// <summary>Call every frame.</summary>
            public void Tick(int freeSeats)
            {
                while (socket != null && socket.Available > 0)
                {
                    if (!Receive(socket, out string text, out IPEndPoint from) || text != Query)
                        continue;
                    Send(socket, Answer + freeSeats, from);
                }
            }

            public void Dispose() => socket?.Close();
        }

        /// <summary>The address of a table with a free seat, or null if none answered in time.</summary>
        public static async Task<IPAddress> Find(float seconds)
        {
            bool mac = Application.platform == RuntimePlatform.OSXPlayer;
            Task<List<IPAddress>> peers = Task.Run(() => TailscalePeers(mac));
            using (UdpClient socket = Open())
            {
                socket.EnableBroadcast = true;
                socket.Client.Bind(new IPEndPoint(IPAddress.Any, 0));
                var clock = Stopwatch.StartNew();
                long askAt = 0;

                while (clock.Elapsed.TotalSeconds < seconds)
                {
                    if (clock.ElapsedMilliseconds >= askAt)
                    {
                        askAt += 500;
                        IEnumerable<IPAddress> targets = BroadcastAddresses();
                        if (peers.Status == TaskStatus.RanToCompletion)
                            targets = targets.Concat(peers.Result);
                        foreach (IPAddress target in targets)
                            Send(socket, Query, new IPEndPoint(target, FindPort));
                    }

                    while (socket.Available > 0)
                    {
                        if (Receive(socket, out string text, out IPEndPoint from) && text.StartsWith(Answer, StringComparison.Ordinal)
                            && int.TryParse(text.Substring(Answer.Length), out int free) && free > 0)
                            return from.Address;
                    }

                    await Task.Delay(50);
                }
            }

            return null;
        }

        /// <summary>A typed address or computer name, as an IPv4 address; null if it is neither.</summary>
        public static IPAddress Resolve(string typed)
        {
            if (IPAddress.TryParse(typed, out IPAddress address))
                return address.AddressFamily == AddressFamily.InterNetwork ? address : null;
            try { return Dns.GetHostAddresses(typed).FirstOrDefault(a => a.AddressFamily == AddressFamily.InterNetwork); }
            catch (Exception problem) when (problem is SocketException || problem is ArgumentException) { return null; }
        }

        /// <summary>This computer's own addresses, for a host to read out to a friend.</summary>
        public static List<string> Addresses() => Cards()
            .Where(card => card.GetIPProperties().GatewayAddresses.Count > 0 || card.Name.Contains("Tailscale"))
            .SelectMany(card => card.GetIPProperties().UnicastAddresses)
            .Where(a => a.Address.AddressFamily == AddressFamily.InterNetwork)
            .Select(a => a.Address.ToString())
            .Where(a => !a.StartsWith("169.254.", StringComparison.Ordinal))
            .Distinct().Take(2).ToList();

        private static UdpClient Open()
        {
            var socket = new UdpClient(AddressFamily.InterNetwork);
            // Windows otherwise reports an unanswered message as an error on the next read.
            try { socket.Client.IOControl(-1744830452, new byte[] { 0 }, null); }
            catch (Exception problem) when (problem is SocketException || problem is PlatformNotSupportedException) { }
            return socket;
        }

        private static void Send(UdpClient socket, string text, IPEndPoint to)
        {
            byte[] bytes = Encoding.ASCII.GetBytes(text);
            try { socket.Send(bytes, bytes.Length, to); }
            catch (SocketException) { } // a network card that cannot reach there
        }

        private static bool Receive(UdpClient socket, out string text, out IPEndPoint from)
        {
            from = null;
            try
            {
                text = Encoding.ASCII.GetString(socket.Receive(ref from));
                return true;
            }
            catch (SocketException)
            {
                text = null;
                return false;
            }
        }

        private static IEnumerable<NetworkInterface> Cards() => NetworkInterface.GetAllNetworkInterfaces()
            .Where(c => c.OperationalStatus == OperationalStatus.Up && c.NetworkInterfaceType != NetworkInterfaceType.Loopback);

        private static List<IPAddress> BroadcastAddresses()
        {
            // Loopback finds a table hosted by another window on this computer.
            var found = new List<IPAddress> { IPAddress.Loopback, IPAddress.Broadcast };
            foreach (UnicastIPAddressInformation a in Cards().SelectMany(c => c.GetIPProperties().UnicastAddresses))
            {
                if (a.Address.AddressFamily != AddressFamily.InterNetwork || a.IPv4Mask == null)
                    continue;
                byte[] address = a.Address.GetAddressBytes(), mask = a.IPv4Mask.GetAddressBytes();
                for (int i = 0; i < 4; i++)
                    address[i] |= (byte)~mask[i];
                found.Add(new IPAddress(address));
            }

            return found.Distinct().ToList();
        }

        /// <summary>Empty if Tailscale is not installed or not running.</summary>
        private static List<IPAddress> TailscalePeers(bool mac)
        {
            var peers = new List<IPAddress>();
            try
            {
                string tool = mac
                    ? "/Applications/Tailscale.app/Contents/MacOS/Tailscale"
                    : @"C:\Program Files\Tailscale\tailscale.exe";
                var start = new ProcessStartInfo(tool, "status --json")
                {
                    UseShellExecute = false, RedirectStandardOutput = true, CreateNoWindow = true
                };
                using (Process process = Process.Start(start))
                {
                    string json = process.StandardOutput.ReadToEnd();
                    foreach (Match match in Regex.Matches(json, "\"(100\\.\\d{1,3}\\.\\d{1,3}\\.\\d{1,3})\""))
                        if (IPAddress.TryParse(match.Groups[1].Value, out IPAddress address) && !peers.Contains(address) && peers.Count < 64)
                            peers.Add(address);
                }
            }
            catch (Exception) { } // no Tailscale here
            return peers;
        }
    }
}
