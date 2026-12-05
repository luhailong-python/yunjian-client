using System;
using System.Collections.Concurrent;
using System.Text;
using UnityEngine;

#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#else
using System.IO;
using System.Net.WebSockets;
using System.Threading;
using System.Threading.Tasks;
#endif

namespace Yunjian.Network
{
    /// <summary>
    /// Unified WebSocket transport:
    ///   - WebGL / WeChat MiniGame: bridges to YunjianWebSocket.jslib (supports WebSocket & wx.connectSocket)
    ///   - PC / Android / iOS / Editor: uses built-in .NET ClientWebSocket (zero native plugin dependencies)
    /// </summary>
    public class WebSocketTransport : IRealtimeTransport
    {
        public bool IsConnected { get; private set; }
        public event Action OnOpen;
        public event Action<string> OnMessage;
        public event Action<string> OnError;
        public event Action<string> OnClose;

        private readonly ConcurrentQueue<Action> _mainThreadQueue = new ConcurrentQueue<Action>();

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] private static extern void YunjianWS_Init(string goName);
        [DllImport("__Internal")] private static extern int YunjianWS_Connect(string url);
        [DllImport("__Internal")] private static extern int YunjianWS_Send(int id, string msg);
        [DllImport("__Internal")] private static extern void YunjianWS_Close(int id);

        private static WebSocketJsBridge _bridge;
        private int _socketId = -1;

        private sealed class WebSocketJsBridge : MonoBehaviour
        {
            public readonly System.Collections.Generic.Dictionary<int, WebSocketTransport> Active =
                new System.Collections.Generic.Dictionary<int, WebSocketTransport>();

            public void OnJsWebSocketOpen(string idStr)
            {
                if (int.TryParse(idStr, out int id) && Active.TryGetValue(id, out var t))
                    t.HandleJsOpen();
            }

            public void OnJsWebSocketMessage(string packed)
            {
                int sep = packed.IndexOf('|');
                if (sep <= 0) return;
                if (int.TryParse(packed.Substring(0, sep), out int id) && Active.TryGetValue(id, out var t))
                    t.HandleJsMessage(packed.Substring(sep + 1));
            }

            public void OnJsWebSocketError(string packed)
            {
                int sep = packed.IndexOf('|');
                if (sep <= 0) return;
                if (int.TryParse(packed.Substring(0, sep), out int id) && Active.TryGetValue(id, out var t))
                    t.HandleJsError(packed.Substring(sep + 1));
            }

            public void OnJsWebSocketClose(string packed)
            {
                int sep = packed.IndexOf('|');
                if (sep <= 0) return;
                if (int.TryParse(packed.Substring(0, sep), out int id) && Active.TryGetValue(id, out var t))
                {
                    Active.Remove(id);
                    t.HandleJsClose(packed.Substring(sep + 1));
                }
            }
        }

        private static void EnsureBridge()
        {
            if (_bridge != null) return;
            var go = new GameObject("__YunjianWebSocketBridge");
            UnityEngine.Object.DontDestroyOnLoad(go);
            _bridge = go.AddComponent<WebSocketJsBridge>();
            YunjianWS_Init(go.name);
        }

        private void HandleJsOpen() { IsConnected = true; _mainThreadQueue.Enqueue(() => OnOpen?.Invoke()); }
        private void HandleJsMessage(string m) { _mainThreadQueue.Enqueue(() => OnMessage?.Invoke(m)); }
        private void HandleJsError(string e) { _mainThreadQueue.Enqueue(() => OnError?.Invoke(e)); }
        private void HandleJsClose(string r) { IsConnected = false; _socketId = -1; _mainThreadQueue.Enqueue(() => OnClose?.Invoke(r)); }

        public void Connect(string wsUrl)
        {
            Close();
            EnsureBridge();
            _socketId = YunjianWS_Connect(wsUrl);
            _bridge.Active[_socketId] = this;
        }

        public bool SendText(string text)
        {
            if (!IsConnected || _socketId < 0) return false;
            return YunjianWS_Send(_socketId, text) == 1;
        }

        public void Close()
        {
            if (_socketId >= 0)
            {
                int old = _socketId;
                _socketId = -1;
                IsConnected = false;
                if (_bridge != null) _bridge.Active.Remove(old);
                YunjianWS_Close(old);
            }
        }
#else
        private ClientWebSocket _ws;
        private CancellationTokenSource _cts;
        private readonly SemaphoreSlim _sendLock = new SemaphoreSlim(1, 1);

        public void Connect(string wsUrl)
        {
            Close();
            _cts = new CancellationTokenSource();
            var token = _cts.Token;
            var ws = new ClientWebSocket();
            _ws = ws;

            Task.Run(async () =>
            {
                try
                {
                    await ws.ConnectAsync(new Uri(wsUrl), token);
                    IsConnected = true;
                    _mainThreadQueue.Enqueue(() => OnOpen?.Invoke());
                    await ReceiveLoop(ws, token);
                }
                catch (OperationCanceledException)
                {
                    // intentional close
                }
                catch (Exception ex)
                {
                    IsConnected = false;
                    string msg = ex.Message;
                    _mainThreadQueue.Enqueue(() => OnError?.Invoke(msg));
                }
                finally
                {
                    bool wasConnected = IsConnected;
                    IsConnected = false;
                    if (wasConnected || ws.State == WebSocketState.Closed || ws.State == WebSocketState.Aborted)
                    {
                        string reason = ws.CloseStatusDescription ?? ws.State.ToString();
                        _mainThreadQueue.Enqueue(() => OnClose?.Invoke(reason));
                    }
                }
            }, token);
        }

        private async Task ReceiveLoop(ClientWebSocket ws, CancellationToken token)
        {
            var buffer = new byte[16 * 1024];
            using (var ms = new MemoryStream(32 * 1024))
            {
                while (ws.State == WebSocketState.Open && !token.IsCancellationRequested)
                {
                    ms.SetLength(0);
                    WebSocketReceiveResult result;
                    do
                    {
                        result = await ws.ReceiveAsync(new ArraySegment<byte>(buffer), token);
                        if (result.MessageType == WebSocketMessageType.Close)
                        {
                            await ws.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "bye", CancellationToken.None);
                            return;
                        }
                        if (result.MessageType == WebSocketMessageType.Text && result.Count > 0)
                        {
                            ms.Write(buffer, 0, result.Count);
                        }
                    } while (!result.EndOfMessage);

                    if (ms.Length > 0)
                    {
                        string message = Encoding.UTF8.GetString(ms.GetBuffer(), 0, (int)ms.Length);
                        _mainThreadQueue.Enqueue(() => OnMessage?.Invoke(message));
                    }
                }
            }
        }

        public bool SendText(string text)
        {
            var ws = _ws;
            var cts = _cts;
            if (!IsConnected || ws == null || ws.State != WebSocketState.Open || cts == null)
                return false;

            byte[] bytes = Encoding.UTF8.GetBytes(text);
            Task.Run(async () =>
            {
                await _sendLock.WaitAsync(cts.Token);
                try
                {
                    if (ws.State == WebSocketState.Open)
                    {
                        await ws.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, cts.Token);
                    }
                }
                catch (Exception ex)
                {
                    string msg = ex.Message;
                    _mainThreadQueue.Enqueue(() => OnError?.Invoke(msg));
                }
                finally
                {
                    _sendLock.Release();
                }
            });
            return true;
        }

        public void Close()
        {
            IsConnected = false;
            try { _cts?.Cancel(); } catch { }
            try { _ws?.Dispose(); } catch { }
            _ws = null;
            _cts = null;
        }
#endif

        public void Pump()
        {
            int guard = 0;
            while (guard < 64 && _mainThreadQueue.TryDequeue(out var act))
            {
                guard++;
                try
                {
                    act?.Invoke();
                }
                catch (Exception ex)
                {
                    Debug.LogException(ex);
                }
            }
        }

        public void Dispose()
        {
            Close();
        }
    }
}
