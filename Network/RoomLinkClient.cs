using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net.Http;
using System.Net.WebSockets;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace lcshmod
{
    internal sealed class RoomLinkClient : IDisposable
    {
        private const int PingIntervalMs = 25000;
        private const int MaxPendingEvents = 20;

        private readonly HttpClient _http;
        private readonly SemaphoreSlim _sendLock = new(1, 1);
        private readonly Queue<string> _pendingEvents = new();
        private readonly object _queueLock = new();

        private ClientWebSocket? _ws;
        private CancellationTokenSource? _cts;

        private string? _savedServerUrl;
        private string? _savedToken;
        private string? _savedNick;
        private volatile bool _manualDisconnect;
        private volatile bool _isReconnecting;

        public bool IsConnected => _ws?.State == WebSocketState.Open;
        public bool IsReconnecting => _isReconnecting;
        public string? ActiveRoomId { get; private set; }
        public string? ActiveRoomCode { get; private set; }
        public string? ActivePlayerNick { get; private set; }
        public string LastSyncedSummary { get; private set; } = "No events yet";

        public event Action<string>? OnStatusChanged;
        public event Action<string>? OnMessageReceived;

        public RoomLinkClient()
        {
            _http = new HttpClient
            {
                Timeout = TimeSpan.FromSeconds(8)
            };
        }

        internal void SetLastSyncedSummary(string summary)
        {
            LastSyncedSummary = summary;
        }

        public async Task LinkToRoomAsync(string serverUrl, string roomToken, string playerNick)
        {
            var cleanUrl = serverUrl.Trim().TrimEnd('/');
            var cleanToken = roomToken.Trim();
            var cleanNick = string.IsNullOrWhiteSpace(playerNick) ? "Host" : playerNick.Trim();

            if (string.IsNullOrEmpty(cleanUrl))
                throw new ArgumentException("Server URL is required.");

            if (string.IsNullOrEmpty(cleanToken))
                throw new ArgumentException("Room token is required.");

            await DisconnectAsync();

            _manualDisconnect = false;
            _savedServerUrl = cleanUrl;
            _savedToken = cleanToken;
            _savedNick = cleanNick;

            SetStatus("Verifying room token...");
            var (roomId, roomCode) = await ResolveRoomByTokenAsync(cleanUrl, cleanToken);

            ActiveRoomId = roomId;
            ActiveRoomCode = roomCode;
            ActivePlayerNick = cleanNick;

            await ConnectWebSocketAsync(cleanUrl, roomId, cleanToken, cleanNick);
        }

        private async Task ConnectWebSocketAsync(string serverUrl, string roomId, string token, string nick)
        {
            var wsUrl = BuildWebSocketUrl(serverUrl, roomId, token);
            _cts = new CancellationTokenSource();
            _ws = new ClientWebSocket();
            _ws.Options.SetRequestHeader("X-Mod-Token", token);

            SetStatus($"Connecting WS to room {ActiveRoomCode ?? roomId}...");
            await _ws.ConnectAsync(new Uri(wsUrl), _cts.Token);

            SetStatus($"Linked to {ActiveRoomCode ?? roomId}");

            var socket = _ws;
            var ct = _cts.Token;
            _ = Task.Run(() => ReceiveLoopAsync(socket, ct));
            _ = Task.Run(() => HeartbeatLoopAsync(socket, ct));

            await SendEventAsync("client_hello", new
            {
                roomCode = ActiveRoomCode ?? "",
                roomId,
                playerNick = nick
            });

            await FlushPendingEventsAsync();
            Plugin.Telemetry?.ReportQuotaState("RoomLinked");
        }

        private async Task<(string roomId, string roomCode)> ResolveRoomByTokenAsync(string baseUrl, string token)
        {
            var endpoint = $"{baseUrl}/api/rooms/mod-resolve/";
            var payload = $"{{\"token\":\"{EscapeJson(token)}\"}}";
            using var content = new StringContent(payload, Encoding.UTF8, "application/json");
            using var response = await _http.PostAsync(endpoint, content);
            var body = await response.Content.ReadAsStringAsync();

            if (!response.IsSuccessStatusCode)
            {
                throw new Exception($"Token verification failed ({(int)response.StatusCode}): {body}");
            }

            var idMatch = Regex.Match(body, "\"id\"\\s*:\\s*\"?([^\",}\\s]+)\"?");
            if (!idMatch.Success)
            {
                throw new Exception("Could not parse room id from server response.");
            }

            var codeMatch = Regex.Match(body, "\"code\"\\s*:\\s*\"([^\"]+)\"");
            var roomCode = codeMatch.Success ? codeMatch.Groups[1].Value : idMatch.Groups[1].Value;

            return (idMatch.Groups[1].Value, roomCode);
        }

        private static string BuildWebSocketUrl(string httpBaseUrl, string roomId, string token)
        {
            var uri = new Uri(httpBaseUrl);
            var wsScheme = uri.Scheme.Equals("https", StringComparison.OrdinalIgnoreCase) ? "wss" : "ws";
            var portPart = uri.IsDefaultPort ? "" : $":{uri.Port}";
            var encodedToken = Uri.EscapeDataString(token);
            return $"{wsScheme}://{uri.Host}{portPart}/ws/rooms/{roomId}/?mod_token={encodedToken}";
        }

        public async Task SendEventAsync(string eventType, object data)
        {
            try
            {
                var payloadJson = BuildEnvelopeJson(eventType, data);
                Plugin.Log?.LogInfo($"[Telemetry] {payloadJson}");

                if (!IsConnected)
                {
                    if (!_manualDisconnect && !string.IsNullOrEmpty(_savedToken) && eventType != "client_hello")
                    {
                        EnqueuePending(payloadJson);
                    }
                    return;
                }

                await SendJsonAsync(payloadJson);
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"[WS] Failed to send '{eventType}': {ex.Message}");
            }
        }

        private void EnqueuePending(string payloadJson)
        {
            lock (_queueLock)
            {
                while (_pendingEvents.Count >= MaxPendingEvents)
                {
                    _pendingEvents.Dequeue();
                }
                _pendingEvents.Enqueue(payloadJson);
            }
        }

        private async Task FlushPendingEventsAsync()
        {
            while (IsConnected)
            {
                string? nextPayload = null;
                lock (_queueLock)
                {
                    if (_pendingEvents.Count > 0)
                    {
                        nextPayload = _pendingEvents.Dequeue();
                    }
                }

                if (nextPayload == null)
                    break;

                await SendJsonAsync(nextPayload);
            }
        }

        private string BuildEnvelopeJson(string eventType, object data)
        {
            var timestamp = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture);
            var roomCode = EscapeJson(ActiveRoomCode ?? "");
            var roomId = EscapeJson(ActiveRoomId ?? "");
            var nick = EscapeJson(ActivePlayerNick ?? "");
            var ev = EscapeJson(eventType);
            var dataJson = SerializeObjectToJson(data);

            return $"{{\"type\":\"{ev}\",\"timestamp\":\"{timestamp}\",\"roomCode\":\"{roomCode}\",\"roomId\":\"{roomId}\",\"playerNick\":\"{nick}\",\"data\":{dataJson}}}";
        }

        private static string SerializeObjectToJson(object? obj)
        {
            if (obj == null) return "null";
            if (obj is string s) return $"\"{EscapeJson(s)}\"";
            if (obj is bool b) return b ? "true" : "false";
            if (obj is byte or sbyte or short or ushort or int or uint or long or ulong)
                return Convert.ToString(obj, CultureInfo.InvariantCulture) ?? "0";
            if (obj is float f)
                return float.IsFinite(f) ? f.ToString(CultureInfo.InvariantCulture) : "0";
            if (obj is double d)
                return double.IsFinite(d) ? d.ToString(CultureInfo.InvariantCulture) : "0";

            var type = obj.GetType();
            var props = type.GetProperties();
            var sb = new StringBuilder();
            sb.Append('{');
            bool first = true;
            foreach (var prop in props)
            {
                if (!prop.CanRead) continue;
                if (!first) sb.Append(',');
                first = false;
                sb.Append('"').Append(EscapeJson(prop.Name)).Append("\":");
                sb.Append(SerializeObjectToJson(prop.GetValue(obj)));
            }
            sb.Append('}');
            return sb.ToString();
        }

        private static string EscapeJson(string value)
        {
            return value
                .Replace("\\", "\\\\")
                .Replace("\"", "\\\"")
                .Replace("\n", "\\n")
                .Replace("\r", "\\r")
                .Replace("\t", "\\t");
        }

        public async Task SendJsonAsync(string jsonPayload)
        {
            await _sendLock.WaitAsync();
            try
            {
                if (_ws == null || _ws.State != WebSocketState.Open)
                    throw new InvalidOperationException("WebSocket is not connected.");

                var bytes = Encoding.UTF8.GetBytes(jsonPayload);
                var segment = new ArraySegment<byte>(bytes);
                var token = _cts?.Token ?? CancellationToken.None;
                await _ws.SendAsync(segment, WebSocketMessageType.Text, endOfMessage: true, cancellationToken: token);
            }
            finally
            {
                _sendLock.Release();
            }
        }

        private async Task HeartbeatLoopAsync(ClientWebSocket socket, CancellationToken token)
        {
            try
            {
                while (!token.IsCancellationRequested && socket.State == WebSocketState.Open)
                {
                    await Task.Delay(PingIntervalMs, token);
                    if (token.IsCancellationRequested || socket.State != WebSocketState.Open)
                        break;

                    await SendJsonAsync("{\"type\":\"PING\"}");
                }
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"[WS] Heartbeat error: {ex.Message}");
            }
        }

        private async Task ReceiveLoopAsync(ClientWebSocket socket, CancellationToken token)
        {
            var buffer = new byte[4096];
            var sb = new StringBuilder();

            try
            {
                while (!token.IsCancellationRequested && socket.State == WebSocketState.Open)
                {
                    sb.Clear();
                    WebSocketReceiveResult result;
                    do
                    {
                        var seg = new ArraySegment<byte>(buffer);
                        result = await socket.ReceiveAsync(seg, token);
                        if (result.MessageType == WebSocketMessageType.Close)
                        {
                            var code = (int)(result.CloseStatus ?? 0);
                            SetStatus($"Disconnected by server (code: {code}).");

                            if (code == 4001 || code == 4003)
                            {
                                _manualDisconnect = true;
                                return;
                            }

                            TriggerReconnect();
                            return;
                        }
                        sb.Append(Encoding.UTF8.GetString(buffer, 0, result.Count));
                    } while (!result.EndOfMessage);

                    if (result.MessageType == WebSocketMessageType.Text)
                    {
                        OnMessageReceived?.Invoke(sb.ToString());
                    }
                }
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                SetStatus($"WS error: {ex.Message}");
                TriggerReconnect();
            }
        }

        private void TriggerReconnect()
        {
            if (_manualDisconnect || _isReconnecting)
                return;

            if (string.IsNullOrEmpty(_savedServerUrl) || string.IsNullOrEmpty(ActiveRoomId) || string.IsNullOrEmpty(_savedToken))
                return;

            _ = Task.Run(ReconnectLoopAsync);
        }

        private async Task ReconnectLoopAsync()
        {
            if (_isReconnecting) return;
            _isReconnecting = true;

            try
            {
                for (int attempt = 1; attempt <= 10; attempt++)
                {
                    if (_manualDisconnect) return;

                    var delayMs = Math.Min(2000 * (1 << Math.Min(attempt - 1, 4)), 30000);
                    SetStatus($"Reconnecting ({attempt}/10) in {delayMs / 1000}s...");
                    await Task.Delay(delayMs);

                    if (_manualDisconnect) return;

                    try
                    {
                        _cts?.Cancel();
                        _ws?.Dispose();
                        _ws = null;
                        _cts?.Dispose();
                        _cts = null;

                        await ConnectWebSocketAsync(_savedServerUrl!, ActiveRoomId!, _savedToken!, _savedNick ?? "Host");
                        return;
                    }
                    catch (Exception ex)
                    {
                        Plugin.Log?.LogWarning($"[WS] Reconnect attempt #{attempt} failed: {ex.Message}");
                    }
                }

                SetStatus("Reconnect failed. Click Re-link Room.");
            }
            finally
            {
                _isReconnecting = false;
            }
        }

        public async Task DisconnectAsync()
        {
            _manualDisconnect = true;

            try
            {
                _cts?.Cancel();
                if (_ws != null && (_ws.State == WebSocketState.Open || _ws.State == WebSocketState.CloseReceived))
                {
                    await _ws.CloseAsync(WebSocketCloseStatus.NormalClosure, "Closing", CancellationToken.None);
                }
            }
            catch
            {
            }
            finally
            {
                _ws?.Dispose();
                _ws = null;
                _cts?.Dispose();
                _cts = null;
                ActiveRoomId = null;
                ActiveRoomCode = null;
                ActivePlayerNick = null;
                _savedServerUrl = null;
                _savedToken = null;
                _savedNick = null;
                LastSyncedSummary = "No events yet";

                lock (_queueLock)
                {
                    _pendingEvents.Clear();
                }

                SetStatus("Disconnected");
            }
        }

        private void SetStatus(string status)
        {
            OnStatusChanged?.Invoke(status);
        }

        public void Dispose()
        {
            _ = DisconnectAsync();
            _http.Dispose();
            _sendLock.Dispose();
        }
    }
}