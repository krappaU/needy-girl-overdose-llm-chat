using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace OllamaJine
{
    /// <summary>A tiny web server for the tests. It answers every request with what the test wants.</summary>
    internal sealed class FakeServer : IDisposable
    {
        public sealed class Request
        {
            public string Path, Key, Body, Range = "";
            public int Missing; // the test sets it: how many bytes less than announced arrive before the connection breaks
            // Path: the path starts with the method, for example "GET /v1/models"
            public object Json { get { return OllamaJine.Json.Parse(Body); } }
        }

        public readonly List<Request> Requests = new List<Request>();
        public readonly string Url;
        private readonly TcpListener _listener = new TcpListener(IPAddress.Loopback, 0);
        private readonly Func<Request, string> _answer;

        /// <param name="answer">Returns the status, the content type and the body, see <see cref="Reply"/>. Null keeps the caller waiting.</param>
        public FakeServer(Func<Request, string> answer)
        {
            _answer = answer;
            _listener.Start();
            Url = "http://127.0.0.1:" + ((IPEndPoint)_listener.LocalEndpoint).Port;
            new Thread(Listen) { IsBackground = true }.Start();
        }

        public static string Reply(int status, string type, string body) { return status + "\n" + type + "\n" + body; }
        public static string Json200(string body) { return Reply(200, "application/json", body); }
        public static string Stream(string body) { return Reply(200, "text/event-stream; charset=utf-8", body); }

        public void Dispose() { _listener.Stop(); }

        private void Listen()
        {
            try
            {
                while (true)
                {
                    TcpClient client = _listener.AcceptTcpClient();
                    ThreadPool.QueueUserWorkItem(delegate { try { Serve(client); } catch (IOException) { } catch (SocketException) { } });
                }
            }
            catch (SocketException) { } // the test is over
            catch (ObjectDisposedException) { }
        }

        private void Serve(TcpClient client)
        {
            using (client)
            {
                NetworkStream stream = client.GetStream();
                var head = new StringBuilder();
                while (!head.ToString().EndsWith("\r\n\r\n", StringComparison.Ordinal))
                {
                    int next = stream.ReadByte();
                    if (next < 0) return;
                    head.Append((char)next);
                }
                string[] lines = head.ToString().Split(new[] { "\r\n" }, StringSplitOptions.None);
                var request = new Request { Path = lines[0].Substring(0, lines[0].LastIndexOf(' ')), Key = "" };
                int length = 0;
                foreach (string line in lines)
                {
                    if (line.StartsWith("Content-Length: ", StringComparison.OrdinalIgnoreCase)) length = int.Parse(line.Substring(16), CultureInfo.InvariantCulture);
                    if (line.StartsWith("Range: ", StringComparison.OrdinalIgnoreCase)) request.Range = line.Substring(7);
                    if (line.StartsWith("Authorization: ", StringComparison.OrdinalIgnoreCase)) request.Key = line.Substring(15);
                }
                var body = new byte[length];
                for (int read = 0; read < length;) read += stream.Read(body, read, length - read);
                request.Body = Encoding.UTF8.GetString(body);
                lock (Requests) Requests.Add(request);

                string answer = _answer(request);
                if (answer == null) { stream.ReadByte(); return; } // until the other side hangs up
                string[] parts = answer.Split(new[] { '\n' }, 3);
                byte[] content = Encoding.UTF8.GetBytes(parts[2]);
                string location = parts[0][0] == '3' ? "Location: " + Url + "/elsewhere\r\n" : "";
                byte[] start = Encoding.ASCII.GetBytes("HTTP/1.1 " + parts[0] + " x\r\nContent-Type: " + parts[1] + "\r\n" + location + "Content-Length: " + (content.Length + request.Missing) + "\r\nConnection: close\r\n\r\n");
                stream.Write(start, 0, start.Length);
                stream.Write(content, 0, content.Length);
            }
        }
    }
}
