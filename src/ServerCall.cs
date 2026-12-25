using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading;

namespace OllamaJine
{
    /// <summary>
    /// One request to the server with the model. It runs on its own thread so the game never freezes; the game's main thread collects the
    /// answer with <see cref="Read"/> once per frame.
    /// </summary>
    internal sealed class ServerCall
    {
        private static readonly HashSet<HttpWebRequest> Open = new HashSet<HttpWebRequest>();

        private const string ThoughtTooLong = "The model thought for so long that it never got to its answer. Try it with thinking off.";

        private const int LoadingMs = 120000;

        private readonly object _lock = new object();
        private readonly StringBuilder _text = new StringBuilder();
        private readonly Api _api;
        private readonly string _path;
        private readonly ChatRequest _request; // null if it isn't a question to a model
        private readonly string _body;         // what to send instead, or null for a GET request
        private readonly int _timeoutMs;
        private HttpWebRequest _open;          // what Cancel has to close, if anything
        private bool _arrived;                 // the model has written something
        private bool _done;
        private bool _cancelled;
        private string _error;

        /// <summary>What the server said, such as 404. 0 if it didn't answer at all. Only valid when the request is over.</summary>
        public int Status { get; private set; }

        private ServerCall(Api api, string path, ChatRequest request, string body, int timeoutMs)
        {
            _api = api;
            _path = path;
            _request = request;
            _body = body;
            _timeoutMs = timeoutMs;
        }

        /// <summary>Asks a model to write something. <see cref="Read"/> hands it over piece by piece, as soon as it is written.</summary>
        public static ServerCall Chat(Api api, ChatRequest request, int timeoutMs)
        {
            return new ServerCall(api, api.ChatPath, request, null, timeoutMs).Start();
        }

        /// <summary>Asks the server itself for something. <see cref="Read"/> hands over the answer as JSON text.</summary>
        /// <param name="body">Null for a GET request.</param>
        public static ServerCall Query(Api api, string path, string body, int timeoutMs)
        {
            return new ServerCall(api, path, null, body, timeoutMs).Start();
        }

        private ServerCall Start()
        {
            new Thread(Run) { IsBackground = true, Name = "Model request" }.Start();
            return this;
        }

        /// <summary>
        /// Hands over the text that arrived since the last call. Returns true once the request is over;
        /// <paramref name="error"/> then says what went wrong, or is null if nothing did.
        /// </summary>
        public bool Read(out string newText, out string error)
        {
            lock (_lock)
            {
                newText = _text.ToString();
                _text.Length = 0;
                error = _error;
                return _done;
            }
        }

        /// <summary>Like <see cref="Read"/>, but for an answer that is only of use as a whole: until it is complete, there is no text.</summary>
        public bool ReadAll(out string text, out string error)
        {
            lock (_lock)
            {
                text = _done ? _text.ToString() : null;
                error = _error;
                return _done;
            }
        }

        /// <summary>
        /// Drops the request and makes the model stop writing. If Ollama hasn't begun to answer, the connection stays open until
        /// it does, see <see cref="Api.StopsAtOnce"/>.
        /// </summary>
        public void Cancel()
        {
            HttpWebRequest open;
            lock (_lock)
            {
                if (_done) return;
                _cancelled = true;
                _done = true;
                open = _open;
            }
            // Abort can block for a moment, so keep it off the game's main thread.
            if (open != null) ThreadPool.QueueUserWorkItem(delegate { Abort(open); });
        }

        /// <summary>Closes every connection. For when the game quits, because a thread that still waits could hold it up.</summary>
        public static void CloseAll()
        {
            HttpWebRequest[] open;
            lock (Open) open = Open.ToArray();
            foreach (HttpWebRequest request in open) Abort(request);
        }

        private static void Abort(HttpWebRequest request)
        {
            try { request.Abort(); } catch { }
        }

        private void Run()
        {
            string error;
            Stopwatch time = Stopwatch.StartNew();
            while (true)
            {
                try
                {
                    error = Send();
                    if (error == null && _arrived) _api.Answered();
                    break;
                }
                catch (WebException e)
                {
                    bool again;
                    if (e.Response == null && e.Status != WebExceptionStatus.Timeout && IsWorthRepeating()) continue;
                    error = Explain(e, time, out again);
                    if (!again) break;
                }
                catch (UriFormatException)
                {
                    error = "The address in the settings is not valid: " + _api.Url;
                    break;
                }
                catch (FormatException)
                {
                    error = "Something answers at " + _api.Url + ", but it isn't " + (_api is OllamaApi ? "Ollama" : "a server for language models");
                    break;
                }
                catch (Exception e)
                {
                    if (e is IOException && IsWorthRepeating()) continue;
                    error = e.GetType().Name + ": " + e.Message;
                    break;
                }
            }
            lock (_lock)
            {
                if (!_cancelled) _error = error;
                _done = true;
                _open = null;
            }
        }

        private bool IsWorthRepeating()
        {
            lock (_lock) if (_cancelled || _arrived) return false;
            return _api.TryAgain();
        }

        /// <summary>Returns what went wrong, or null.</summary>
        private string Send()
        {
            var address = new Uri(_api.Url + _path);
            if (address.Scheme != "http" && address.Scheme != "https") throw new UriFormatException();
            if (_api.Key.Length > 0 && address.Scheme != "https" && !Api.IsNear(_api.Url)) return "The API key is only sent to addresses that start with https://";
            string problem = _api.Prepare(_timeoutMs, () => { lock (_lock) return _cancelled; });
            if (problem != null) return problem;
            string content = _request != null ? _api.BuildBody(_request) : _body;

            var request = (HttpWebRequest)WebRequest.Create(address);
            lock (Open) Open.Add(request);
            try
            {
                lock (_lock)
                {
                    if (_cancelled) return null;
                    if (_api.StopsAtOnce) _open = request;
                }
                request.Proxy = null; // never look up system proxy settings for a local server
                request.KeepAlive = false;
                request.Timeout = _timeoutMs; // covers loading the model and reading the prompt
                request.ReadWriteTimeout = _timeoutMs;
                request.ServicePoint.Expect100Continue = false;
                request.ServicePoint.ConnectionLimit = 100; // with the default of 2, new requests get stuck behind cancelled ones
                if (_api.Key.Length > 0)
                {
                    request.Headers[HttpRequestHeader.Authorization] = "Bearer " + _api.Key;
                    request.AllowAutoRedirect = false; // or the key could end up somewhere else
                }
                if (content != null)
                {
                    byte[] body = Encoding.UTF8.GetBytes(content);
                    request.Method = "POST";
                    request.ContentType = "application/json";
                    request.ContentLength = body.Length;
                    using (Stream upload = request.GetRequestStream()) upload.Write(body, 0, body.Length);
                }
                using (var response = (HttpWebResponse)request.GetResponse())
                {
                    bool unwanted;
                    lock (_lock)
                    {
                        Status = (int)response.StatusCode;
                        unwanted = _cancelled;
                        if (!unwanted) _open = request;
                    }
                    if (unwanted) { Abort(request); return null; }
                    if (Status >= 300) return _api.Name + " answered with HTTP " + Status + " and wants to send you somewhere else";
                    using (var reader = new StreamReader(response.GetResponseStream(), Encoding.UTF8))
                    {
                        if (_request == null) { ReadWhole(reader, request, Add); return null; }
                        bool whole = _request.Quiet && !(_api is OllamaApi) && (response.ContentType ?? "").IndexOf("event-stream", StringComparison.OrdinalIgnoreCase) < 0;
                        return whole ? ReadAtOnce(reader, request) : ReadPieces(reader);
                    }
                }
            }
            finally
            {
                lock (Open) Open.Remove(request);
            }
        }

        /// <summary>There is a limit for the whole time, because something else than Ollama may send an answer without an end.</summary>
        private void ReadWhole(StreamReader reader, HttpWebRequest request, Action<string> add)
        {
            Stopwatch time = Stopwatch.StartNew();
            var part = new char[4096];
            int count;
            while ((count = reader.Read(part, 0, part.Length)) > 0)
            {
                add(new string(part, 0, count));
                if (time.ElapsedMilliseconds < _timeoutMs) continue;
                Abort(request);
                throw new WebException(null, WebExceptionStatus.Timeout);
            }
        }

        /// <summary>The whole answer is one JSON object. Returns what went wrong, or null.</summary>
        private string ReadAtOnce(StreamReader reader, HttpWebRequest request)
        {
            var answer = new StringBuilder();
            ReadWhole(reader, request, part => answer.Append(part));
            object json = Json.Parse(answer.ToString());
            string error = Api.ErrorIn(json), end;
            if (error != null) return _api.Name + ": " + error;
            string text = _api.ReadPiece(json, out end);
            Add(text);
            return text.Length == 0 && end == "length" ? ThoughtTooLong : null;
        }

        /// <summary>
        /// A streamed answer has one JSON object per line. With the language of OpenAI, "data:" stands in front of it, and there are
        /// other lines in between that only keep the connection alive. Returns what went wrong, or null.
        /// </summary>
        private string ReadPieces(StreamReader reader)
        {
            bool empty = true;
            string line;
            Stopwatch silence = Stopwatch.StartNew();
            while ((line = reader.ReadLine()) != null)
            {
                if (silence.ElapsedMilliseconds > _timeoutMs) return TooSlow; // some send signs of life although nothing happens any more
                if (line.StartsWith("data:", StringComparison.Ordinal)) line = line.Substring(5);
                line = line.Trim();
                if (line == "[DONE]") return null;
                if (line.Length == 0 || line[0] == ':' || line.StartsWith("event:", StringComparison.Ordinal)
                    || line.StartsWith("id:", StringComparison.Ordinal) || line.StartsWith("retry:", StringComparison.Ordinal)) continue;
                object json = Json.Parse(line);
                string error = Api.ErrorIn(json), end;
                if (error != null) return _api.Name + ": " + error;
                silence.Reset();
                silence.Start();

                string piece = _api.ReadPiece(json, out end);
                if (piece.Length > 0)
                {
                    Add(piece);
                    empty = false;
                }
                if (end == null) continue;
                return empty && end == "length" ? ThoughtTooLong : end == "error" ? _api.Name + " stopped because of an error" : null;
            }
            return null;
        }

        private void Add(string text)
        {
            lock (_lock)
            {
                _text.Append(text);
                _arrived |= text.Length > 0;
            }
        }

        private string TooSlow { get { return _api.Name + " took longer than " + _timeoutMs / 1000 + " seconds to answer"; } }

        /// <param name="again">Whether to send the request again.</param>
        private string Explain(WebException e, Stopwatch time, out bool again)
        {
            again = false;
            var response = e.Response as HttpWebResponse;
            if (response == null)
            {
                if (e.Status == WebExceptionStatus.Timeout) return TooSlow;
                if (e.Status == WebExceptionStatus.TrustFailure || e.Status == WebExceptionStatus.SecureChannelFailure)
                    return "No secure connection to " + _api.Url + " - is its certificate valid?";
                if (_api is BuiltInApi) return "The built-in server has stopped. The reason may be in BepInEx/llama-server.log";
                return "Can't reach " + (_api is OllamaApi ? "Ollama at " : "the server at ") + _api.Url + " - is it running?";
            }

            string body = "", message = null;
            using (response)
            {
                Status = (int)response.StatusCode;
                try { using (var reader = new StreamReader(response.GetResponseStream(), Encoding.UTF8)) body = reader.ReadToEnd(); } catch { }
            }
            try { message = Api.ErrorIn(Json.Parse(body)); } catch (FormatException) { }
            bool cancelled;
            lock (_lock) cancelled = _cancelled;
            if (!cancelled)
            {
                // llama.cpp refuses everything until the model is loaded, even questions that have nothing to do with it.
                again = Status == 503 && body.IndexOf("loading", StringComparison.OrdinalIgnoreCase) >= 0 && time.ElapsedMilliseconds < Math.Max(_timeoutMs, LoadingMs);
                if (again) Thread.Sleep(500);
                else if (_request != null) again = _api.Adapt(_request, Status, body);
            }
            if (Status == 401 || Status == 403) return _api.Name + " doesn't accept the API key in the settings" + (message == null ? "" : ": " + message);
            return message != null ? _api.Name + ": " + message : _api.Name + " answered with HTTP " + Status;
        }
    }
}
