using System;

namespace Yunjian.Network
{
    /// <summary>
    /// Cross-platform real-time transport interface supporting PC, Android, iOS, WebGL, and WeChat MiniGame.
    /// All callbacks are dispatched on the Unity main thread during Pump().
    /// </summary>
    public interface IRealtimeTransport : IDisposable
    {
        bool IsConnected { get; }
        event Action OnOpen;
        event Action<string> OnMessage;
        event Action<string> OnError;
        event Action<string> OnClose;

        void Connect(string wsUrl);
        bool SendText(string text);
        void Close();
        void Pump();
    }
}
