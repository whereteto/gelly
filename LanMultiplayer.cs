using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using FontStashSharp;

namespace gelly;

public class LanNotification
{
    public string Text;
    public Color TextColor;
    public float Timer;
}

public class LanMultiplayer
{
    private UdpClient _udp;
    private const int LanPort = 24642;
    private const float ConnectionTimeout = 5.0f;
    private const int MaxPacketsPerFrame = 20; // ESTO EVITA QUE SE TRABE CON 3+ JUGADORES
    private const int MaxConnections = 10;

    private Dictionary<IPEndPoint, PlayerData> _connections = new Dictionary<IPEndPoint, PlayerData>();
    public bool IsActive { get; private set; } = false;
    public bool IsHost { get; private set; } = false;

    public Vector2 FriendPosition => _connections.Count > 0 ? _connections.Values.First().Position : new Vector2(-200, -200);
    public float FriendStretch => _connections.Count > 0 ? _connections.Values.First().Stretch : 0f;
    public int MyPingMs { get; private set; } = 0;
    public int FriendPingMs => _connections.Count > 0 ? _connections.Values.First().FriendPingMs : 0;

    private long _lastReceivedFriendTimestamp = 0;
    private List<LanNotification> _notifications = new List<LanNotification>();
    private Dictionary<string, string> _texts = new Dictionary<string, string>();

    private class PlayerData
    {
        public Vector2 Position { get; set; } = new Vector2(-200, -200);
        public float Stretch { get; set; } = 0f;
        public long LastReceivedTimestamp { get; set; } = 0;
        public long EchoedTimestamp { get; set; } = 0;
        public int PingMs { get; set; } = 0;
        public int FriendPingMs { get; set; } = 0;
        public bool Connected { get; set; } = false;
        public float TimeSinceLastPacket { get; set; } = 0f;
    }

    public void SetTexts(Dictionary<string, string> texts) => _texts = texts ?? new();
    private string T(string key, string fallback) => _texts.TryGetValue(key, out string val) ? val : fallback;

    public void AddNotification(string text, Color color)
    {
        _notifications.Add(new LanNotification { Text = text, TextColor = color, Timer = 4.0f });
        if (_notifications.Count > 5) _notifications.RemoveAt(0);
    }

    public void StartHost()
    {
        if (IsActive) return;
        try
        {
            _udp = new UdpClient();
            _udp.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
            _udp.Client.Bind(new IPEndPoint(IPAddress.Any, LanPort));
            _udp.Client.Blocking = false;
            IsHost = true;
            IsActive = true;
            AddNotification(T("lan_host_opened", "Servidor LAN abierto (Esperando jugadores...)"), Color.LimeGreen);
        }
        catch (Exception ex)
        {
            AddNotification("Error al abrir LAN: " + ex.Message, Color.OrangeRed);
        }
    }

    public void JoinLanGame()
    {
        if (IsActive) return;
        _udp = new UdpClient();
        _udp.EnableBroadcast = true;
        _udp.Client.Blocking = false;
        IsHost = false;
        IsActive = true;
        AddNotification(T("lan_searching", "Buscando partida LAN en la red..."), Color.Cyan);
    }

    public void Update(Player localPlayer, float deltaTime)
    {
        for (int i = _notifications.Count - 1; i >= 0; i--)
        {
            _notifications[i].Timer -= deltaTime;
            if (_notifications[i].Timer <= 0f) _notifications.RemoveAt(i);
        }
        if (!IsActive || _udp == null) return;

        // ENVIAR DATOS
        long nowTicks = DateTime.UtcNow.Ticks;
        string msg = $"{localPlayer.Position.X:F1}|{localPlayer.Position.Y:F1}|{localPlayer.Stretch:F1}|{nowTicks}|{_lastReceivedFriendTimestamp}|{MyPingMs}";
        byte[] data = Encoding.UTF8.GetBytes(msg);
        foreach (var endpoint in _connections.Keys.ToList())
        {
            try { _udp.Send(data, data.Length, endpoint); } catch { }
        }

        // RECIBIR DATOS (CON LÍMITE PARA QUE NO SE TRABE)
        int packetsProcessed = 0;
        while (_udp.Available > 0 && packetsProcessed < MaxPacketsPerFrame)
        {
            packetsProcessed++;
            IPEndPoint sender = new IPEndPoint(IPAddress.Any, 0);
            try
            {
                byte[] bytes = _udp.Receive(ref sender);
                if (IsHost && sender.Port == LanPort) continue;

                if (_connections.Count >= MaxConnections && !_connections.ContainsKey(sender)) continue;

                if (!_connections.ContainsKey(sender))
                {
                    _connections[sender] = new PlayerData();
                    _connections[sender].Connected = true;
                    string joinMsg = IsHost ? T("lan_player_joined", "Un jugador se unio a la partida!") : T("lan_connected", "Conectado al servidor LAN!");
                    AddNotification(joinMsg, Color.Gold);
                }

                PlayerData playerData = _connections[sender];
                playerData.TimeSinceLastPacket = 0f;
                string[] parts = Encoding.UTF8.GetString(bytes).Split('|');

                if (parts.Length == 6)
                {
                    if (float.TryParse(parts[0], out float px) && float.TryParse(parts[1], out float py) && float.TryParse(parts[2], out float stretch) && long.TryParse(parts[3], out long ticks) && long.TryParse(parts[4], out long echoedTicks) && int.TryParse(parts[5], out int ping))
                    {
                        playerData.Position = new Vector2(px, py);
                        playerData.Stretch = stretch;
                        playerData.LastReceivedTimestamp = ticks;
                        playerData.EchoedTimestamp = echoedTicks;
                        playerData.FriendPingMs = ping;

                        if (echoedTicks > 0)
                        {
                            double rttMs = (DateTime.UtcNow.Ticks - echoedTicks) / (double)TimeSpan.TicksPerMillisecond;
                            MyPingMs = Math.Max(1, (int)Math.Round(rttMs));
                        }
                    }
                }
            }
            catch { }
        }

        // ELIMINAR DESCONECTADOS
        List<IPEndPoint> toRemove = new List<IPEndPoint>();
        foreach (var kvp in _connections)
        {
            kvp.Value.TimeSinceLastPacket += deltaTime;
            if (kvp.Value.TimeSinceLastPacket > ConnectionTimeout) toRemove.Add(kvp.Key);
        }
        foreach (var endpoint in toRemove)
        {
            _connections.Remove(endpoint);
            AddNotification(T("lan_player_left", "El jugador salio de la partida."), Color.OrangeRed);
        }
    }

    public void DrawFriend(SpriteBatch sb, Texture2D pixel, int width, int height)
    {
        if (!IsActive || _connections.Count == 0) return;
        foreach (var playerData in _connections.Values)
        {
            int stretchY = (int)playerData.Stretch;
            int stretchX = (int)(playerData.Stretch * 0.6f);
            int drawW = width - stretchX;
            int drawH = height + stretchY;
            int drawX = (int)playerData.Position.X + (stretchX / 2);
            int drawY = (int)(playerData.Position.Y + height) - drawH;
            sb.Draw(pixel, new Rectangle(drawX, drawY, drawW, drawH), Color.Cyan);
        }
    }

    public void DrawNotifications(SpriteBatch sb, Texture2D pixel, SpriteFontBase font)
    {
        if (font == null || _notifications.Count == 0) return;
        int startY = 50;
        foreach (var note in _notifications)
        {
            float alpha = Math.Min(1f, note.Timer);
            Vector2 size = font.MeasureString(note.Text);
            sb.Draw(pixel, new Rectangle(12, startY - 2, (int)size.X + 12, (int)size.Y + 4), Color.Black * (0.65f * alpha));
            sb.DrawString(font, note.Text, new Vector2(18, startY), note.TextColor * alpha);
            startY += (int)size.Y + 8;
        }
    }

    public void DrawPingOverlay(SpriteBatch sb, Texture2D pixel, SpriteFontBase smallFont, int screenWidth)
    {
        if (!IsActive || smallFont == null || _connections.Count == 0) return;
        string myLabel = T("ping_you", "Tu Ping");
        string friendLabel = T("ping_friend", "Amigo");
        string myText = $"{myLabel}: {MyPingMs} ms";
        string friendText = $"{friendLabel}: {_connections.Values.First().FriendPingMs} ms";
        
        Vector2 mySize = smallFont.MeasureString(myText);
        Vector2 friendSize = smallFont.MeasureString(friendText);
        int boxWidth = (int)Math.Max(mySize.X, friendSize.X) + 16;
        int boxHeight = (int)(mySize.Y + friendSize.Y) + 12;
        int boxX = screenWidth - boxWidth - 10;
        int boxY = 10;
        
        sb.Draw(pixel, new Rectangle(boxX, boxY, boxWidth, boxHeight), Color.Black * 0.65f);
        Color myColor = MyPingMs < 60 ? Color.LimeGreen : (MyPingMs < 130 ? Color.Yellow : Color.OrangeRed);
        sb.DrawString(smallFont, myText, new Vector2(boxX + 8, boxY + 4), myColor);
        sb.DrawString(smallFont, friendText, new Vector2(boxX + 8, boxY + 6 + mySize.Y), Color.Cyan);
    }
}