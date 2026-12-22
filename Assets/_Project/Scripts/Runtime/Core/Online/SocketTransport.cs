#if UNITY_EDITOR || !UNITY_WEBGL
using System;
using System.Collections.Concurrent;
using System.IO;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace BaseGame.Core.Online
{
    /// <summary>A plain WebSocket for the Editor and desktop builds, with the same messages as the browser's.</summary>
    public sealed class SocketTransport : IRoomTransport
    {
        private const int RetryMs = 2000;
        private const int CloseMs = 1000;
        private const WebSocketCloseStatus Bye = (WebSocketCloseStatus)4000;

        private readonly ConcurrentQueue<string> inbox = new ConcurrentQueue<string>();
        private readonly SemaphoreSlim sending = new SemaphoreSlim(1, 1);
        private CancellationTokenSource stop;
        private ClientWebSocket socket;

        public void Open(string server, string code, Func<string> hello)
        {
            Close();
            stop = new CancellationTokenSource();
            var url = new UriBuilder(new Uri(new Uri(server), "/api/room/" + code));
            url.Scheme = url.Scheme == "https" ? "wss" : "ws";
            _ = Run(url.Uri, hello, stop.Token);
        }

        public void Send(string json) => _ = SendTo(socket, json);

        public void Close()
        {
            if (stop == null) return;
            ClientWebSocket open = socket;
            socket = null;
            CancellationTokenSource stopping = stop;
            stop = null;
            inbox.Clear();
            _ = SayBye(open, stopping);
        }

        public bool TryRead(out string json) => inbox.TryDequeue(out json);

        // Runs on Unity's main thread between the waits, so hello and socket need no lock.
        private async Task Run(Uri url, Func<string> hello, CancellationToken token)
        {
            while (!token.IsCancellationRequested)
            {
                int reason = 0;
                using (var current = new ClientWebSocket())
                {
                    try
                    {
                        await current.ConnectAsync(url, token);
                        socket = current;
                        await SendTo(current, hello());
                        reason = await ReadAll(current, token);
                    }
                    catch (Exception error) when (error is WebSocketException or OperationCanceledException or IOException or ObjectDisposedException)
                    {
                        // Lost or never reached: try again below.
                    }
                    if (socket == current) socket = null;
                }

                if (!IsCurrent(token)) return;
                if (reason > (int)Bye)
                {
                    Report(token, "closed", reason);
                    return;
                }
                Report(token, "reconnecting", 0);
                try { await Task.Delay(RetryMs, token); }
                catch (OperationCanceledException) { return; }
            }
        }

        private async Task<int> ReadAll(ClientWebSocket current, CancellationToken token)
        {
            var buffer = new byte[8192];
            using var message = new MemoryStream();
            while (true)
            {
                WebSocketReceiveResult part = await current.ReceiveAsync(new ArraySegment<byte>(buffer), token);
                if (part.MessageType == WebSocketMessageType.Close) return (int)(part.CloseStatus ?? 0);
                message.Write(buffer, 0, part.Count);
                if (!part.EndOfMessage) continue;
                string json = Encoding.UTF8.GetString(message.GetBuffer(), 0, (int)message.Length);
                message.SetLength(0);
                if (json.StartsWith("{\"t\":\"welcome\"", StringComparison.Ordinal)) Report(token, "open", 0);
                Add(token, json);
            }
        }

        private async Task SendTo(ClientWebSocket target, string json)
        {
            if (target == null || target.State != WebSocketState.Open) return;
            // A socket takes one message at a time.
            await sending.WaitAsync();
            try
            {
                await target.SendAsync(new ArraySegment<byte>(Encoding.UTF8.GetBytes(json)), WebSocketMessageType.Text, true, CancellationToken.None);
            }
            catch (Exception error) when (error is WebSocketException or ObjectDisposedException or InvalidOperationException)
            {
                // The reading side sees the loss and reconnects.
            }
            finally
            {
                sending.Release();
            }
        }

        private static async Task SayBye(ClientWebSocket open, CancellationTokenSource stopping)
        {
            try
            {
                using var limit = new CancellationTokenSource(CloseMs);
                if (open != null && open.State == WebSocketState.Open) await open.CloseOutputAsync(Bye, string.Empty, limit.Token);
            }
            catch (Exception error) when (error is WebSocketException or OperationCanceledException or ObjectDisposedException)
            {
                // Already gone.
            }
            stopping.Cancel();
        }

        // The old room can still be closing while the next one opens: its last messages are not for the new room.
        private bool IsCurrent(CancellationToken token) => stop != null && stop.Token == token;

        private void Add(CancellationToken token, string json)
        {
            if (IsCurrent(token)) inbox.Enqueue(json);
        }

        private void Report(CancellationToken token, string state, int reason) => Add(token, "{\"t\":\"status\",\"state\":\"" + state + "\",\"reason\":" + reason + "}");
    }
}
#endif
