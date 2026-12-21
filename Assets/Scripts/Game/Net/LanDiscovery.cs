using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using Offgrid.Core;

namespace Offgrid.Game
{
    /// <summary>A room announcement received over the local network.</summary>
    public sealed class DiscoveredRoom
    {
        public string RoomCode = "";
        public string RoomName = "";
        public string HostName = "";
        public int Port = MultiplayerSession.DefaultPort;
        public int Mode;
        public int Difficulty;
        public int Players;
        public int MaxPlayers = MultiplayerSession.MaxPlayers;
        public float FieldWidth = 5f;
        public float FieldDepth = 5f;

        // Filled in locally on the browser device, never sent by the host.
        public string HostAddress = "";
        public long LastSeenTicks;
    }

    /// <summary>
    /// LAN discovery over UDP broadcast, kept completely separate from the Netcode transport.
    /// Hosts answer "who is there?" broadcasts with a small JSON announcement. If a hotspot blocks broadcast
    /// or client-to-client traffic, players join by typing the host IP address shown in the host lobby.
    /// </summary>
    public sealed class LanDiscovery : IDisposable
    {
        public const int DiscoveryPort = 47777;
        public const string DiscoverMessage = "OFFGRID_AR_DISCOVER_V1";
        private const string ReplyPrefix = "OFFGRID_AR_HOST_V1|";
        public const float RoomTimeoutSeconds = 5f;

        private UdpClient _listener;
        private UdpClient _sender;
        private Thread _hostThread;
        private Thread _listenThread;
        private Thread _broadcastThread;
        private volatile bool _running;
        private volatile bool _hostMode;
        private Func<DiscoveredRoom> _announceProvider;
        private readonly ConcurrentQueue<DiscoveredRoom> _found = new ConcurrentQueue<DiscoveredRoom>();
        private readonly Dictionary<string, DiscoveredRoom> _roomsByKey = new Dictionary<string, DiscoveredRoom>();
        public string LastError = "";
        public bool IsRunning { get { return _running; } }

        // ------------------------------------------------------------------ host beacon

        public bool StartHostBeacon(Func<DiscoveredRoom> announceProvider, out string error)
        {
            Stop();
            error = "";
            _announceProvider = announceProvider;
            try
            {
                _listener = new UdpClient();
                _listener.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                _listener.ExclusiveAddressUse = false;
                _listener.Client.Bind(new IPEndPoint(IPAddress.Any, DiscoveryPort));
                _hostMode = true;
                _running = true;
                _hostThread = new Thread(HostLoop) { IsBackground = true };
                _hostThread.Start();
                return true;
            }
            catch (Exception ex)
            {
                error = "LAN discovery port " + DiscoveryPort + " is not available: " + ex.Message;
                Stop();
                return false;
            }
        }

        private void HostLoop()
        {
            var remote = new IPEndPoint(IPAddress.Any, 0);
            while (_running && _hostMode)
            {
                try
                {
                    UdpClient listener = _listener;
                    if (listener == null) break;
                    byte[] data = listener.Receive(ref remote);
                    string text = Encoding.UTF8.GetString(data);
                    if (text != DiscoverMessage) continue;
                    Func<DiscoveredRoom> provider = _announceProvider;
                    DiscoveredRoom info = provider != null ? provider() : null;
                    if (info == null) continue;
                    string json = Json.Serialize(info);
                    byte[] reply = Encoding.UTF8.GetBytes(ReplyPrefix + json);
                    listener.Send(reply, reply.Length, remote);
                }
                catch (SocketException) { if (!_running) break; }
                catch (ObjectDisposedException) { break; }
                catch (Exception) { if (!_running) break; }
            }
        }

        // ------------------------------------------------------------------ browser

        public bool StartBrowsing(out string error)
        {
            Stop();
            error = "";
            try
            {
                _listener = new UdpClient();
                _listener.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                _listener.ExclusiveAddressUse = false;
                _listener.Client.Bind(new IPEndPoint(IPAddress.Any, DiscoveryPort));
                _sender = new UdpClient();
                _sender.EnableBroadcast = true;
                _hostMode = false;
                _running = true;
                _listenThread = new Thread(ClientListenLoop) { IsBackground = true };
                _listenThread.Start();
                _broadcastThread = new Thread(ClientBroadcastLoop) { IsBackground = true };
                _broadcastThread.Start();
                return true;
            }
            catch (Exception ex)
            {
                error = "LAN discovery is not available: " + ex.Message;
                Stop();
                return false;
            }
        }

        private void ClientListenLoop()
        {
            var remote = new IPEndPoint(IPAddress.Any, 0);
            while (_running && !_hostMode)
            {
                try
                {
                    UdpClient listener = _listener;
                    if (listener == null) break;
                    byte[] data = listener.Receive(ref remote);
                    string text = Encoding.UTF8.GetString(data);
                    if (!text.StartsWith(ReplyPrefix, StringComparison.Ordinal)) continue;
                    DiscoveredRoom room;
                    try { room = Json.FromJson<DiscoveredRoom>(text.Substring(ReplyPrefix.Length)); }
                    catch (Exception) { continue; }
                    if (room == null) continue;
                    room.HostAddress = remote.Address.ToString();
                    if (room.Port <= 0 || room.Port > 65535) room.Port = MultiplayerSession.DefaultPort;
                    room.LastSeenTicks = DateTime.UtcNow.Ticks;
                    _found.Enqueue(room);
                }
                catch (SocketException) { if (!_running) break; }
                catch (ObjectDisposedException) { break; }
                catch (Exception) { if (!_running) break; }
            }
        }

        private void ClientBroadcastLoop()
        {
            byte[] query = Encoding.UTF8.GetBytes(DiscoverMessage);
            var endpoint = new IPEndPoint(IPAddress.Broadcast, DiscoveryPort);
            while (_running && !_hostMode)
            {
                try
                {
                    UdpClient sender = _sender;
                    if (sender == null) break;
                    sender.Send(query, query.Length, endpoint);
                    LastError = "";
                }
                catch (Exception ex)
                {
                    LastError = ex.Message;
                }
                Thread.Sleep(1100);
            }
        }

        /// <summary>Call every frame while browsing. Returns the rooms seen recently (newest first is not guaranteed).</summary>
        public void CollectRooms(List<DiscoveredRoom> results)
        {
            DiscoveredRoom incoming;
            while (_found.TryDequeue(out incoming))
            {
                string key = incoming.HostAddress + ":" + incoming.Port;
                _roomsByKey[key] = incoming;
            }
            long now = DateTime.UtcNow.Ticks;
            long timeout = (long)(RoomTimeoutSeconds * TimeSpan.TicksPerSecond);
            results.Clear();
            List<string> stale = null;
            foreach (KeyValuePair<string, DiscoveredRoom> kv in _roomsByKey)
            {
                if (now - kv.Value.LastSeenTicks > timeout)
                {
                    if (stale == null) stale = new List<string>();
                    stale.Add(kv.Key);
                    continue;
                }
                results.Add(kv.Value);
            }
            if (stale != null)
            {
                for (int i = 0; i < stale.Count; i++) _roomsByKey.Remove(stale[i]);
            }
        }

        public void Stop()
        {
            _running = false;
            _hostMode = false;
            _announceProvider = null;
            try { if (_listener != null) _listener.Close(); } catch (Exception) { }
            try { if (_sender != null) _sender.Close(); } catch (Exception) { }
            _listener = null;
            _sender = null;
            JoinThread(_hostThread);
            JoinThread(_listenThread);
            JoinThread(_broadcastThread);
            _hostThread = null;
            _listenThread = null;
            _broadcastThread = null;
            while (_found.TryDequeue(out _)) { }
            _roomsByKey.Clear();
        }

        private static void JoinThread(Thread thread)
        {
            if (thread == null) return;
            try { if (thread.IsAlive) thread.Join(150); } catch (Exception) { }
        }

        public void Dispose()
        {
            Stop();
        }

        /// <summary>Best-effort local IPv4 address for display in the host lobby.</summary>
        public static string GetLocalIPv4()
        {
            try
            {
                System.Net.NetworkInformation.NetworkInterface[] interfaces = System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces();
                string fallback = "";
                for (int i = 0; i < interfaces.Length; i++)
                {
                    var ni = interfaces[i];
                    if (ni.OperationalStatus != System.Net.NetworkInformation.OperationalStatus.Up) continue;
                    if (ni.NetworkInterfaceType == System.Net.NetworkInformation.NetworkInterfaceType.Loopback) continue;
                    var props = ni.GetIPProperties();
                    for (int a = 0; a < props.UnicastAddresses.Count; a++)
                    {
                        var addr = props.UnicastAddresses[a].Address;
                        if (addr.AddressFamily != AddressFamily.InterNetwork) continue;
                        string s = addr.ToString();
                        if (s.StartsWith("169.254.")) continue; // link-local
                        if (s.StartsWith("192.168.") || s.StartsWith("10.") || s.StartsWith("172.")) return s;
                        if (fallback == "") fallback = s;
                    }
                }
                return fallback;
            }
            catch (Exception)
            {
                return "";
            }
        }
    }
}
