using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading;

namespace OllamaJine
{
    /// <summary>
    /// One request to Ollama. It runs on its own thread so the game never freezes; the game's main thread collects the
    /// answer with <see cref="Read"/> once per frame.
    /// </summary>
    internal sealed class OllamaCall
    {
        private static readonly HashSet<HttpWebRequest> Open = new HashSet<HttpWebRequest>();

        private readonly object _lock = new object();
        private readonly StringBuilder _text = new StringBuilder();
        private readonly string _baseUrl;
        private readonly string _path;
        private readonly byte[] _body;       // null for a GET request
        private readonly bool _streamed;
        private readonly int _timeoutMs;
        private HttpWebRequest _answering;   // set while Ollama is sending its answer
        private bool _done;
        private bool _cancelled;
        private string _error;

        private OllamaCall(string baseUrl, string path, string body, bool streamed, int timeoutMs)
        {
            _baseUrl = Complete(baseUrl);
            _path = path;
            _body = body == null ? null : Encoding.UTF8.GetBytes(body);
            _streamed = streamed;
            _timeoutMs = timeoutMs;
        }

        /// <summary>Asks a model to write something. <see cref="Read"/> hands it over piece by piece, as soon as it is written.</summary>
        /// <param name="body">See <see cref="BuildBody"/>.</param>
        public static OllamaCall Chat(string baseUrl, string body, int timeoutMs)
        {
            return new OllamaCall(baseUrl, "/api/chat", body, true, timeoutMs).Start();
        }

        /// <summary>Asks Ollama itself for something. <see cref="Read"/> hands over the answer as JSON text.</summary>
        /// <param name="body">Null for a GET request.</param>
        public static OllamaCall Query(string baseUrl, string path, string body, int timeoutMs)
        {
            return new OllamaCall(baseUrl, path, body, false, timeoutMs).Start();
        }

        private static string Complete(string baseUrl)
        {
            return (baseUrl.Contains("://") ? baseUrl : "http://" + baseUrl).TrimEnd('/');
        }

        public static bool IsOnThisComputer(string baseUrl)
        {
            Uri uri;
            return Uri.TryCreate(Complete(baseUrl), UriKind.Absolute, out uri) && uri.IsLoopback;
        }

        private OllamaCall Start()
        {
            new Thread(Run) { IsBackground = true, Name = "Ollama request" }.Start();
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
        /// Drops the request and makes Ollama stop writing. If Ollama hasn't begun to answer, the connection stays open until
        /// it does: it may still be loading the model, and would have to start all over again for the next request.
        /// </summary>
        public void Cancel()
        {
            HttpWebRequest answering;
            lock (_lock)
            {
                if (_done) return;
                _cancelled = true;
                _done = true;
                answering = _answering;
            }
            // Abort can block for a moment, so keep it off the game's main thread.
            if (answering != null) ThreadPool.QueueUserWorkItem(delegate { Abort(answering); });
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
            string error = null;
            HttpWebRequest request = null;
            try
            {
                var address = new Uri(_baseUrl + _path);
                if (address.Scheme != "http" && address.Scheme != "https") throw new UriFormatException();
                request = (HttpWebRequest)WebRequest.Create(address);
                lock (Open) Open.Add(request);
                request.Proxy = null; // never look up system proxy settings for a local server
                request.KeepAlive = false;
                request.Timeout = _timeoutMs; // covers loading the model and reading the prompt
                request.ReadWriteTimeout = _timeoutMs;
                request.ServicePoint.Expect100Continue = false;
                request.ServicePoint.ConnectionLimit = 100; // with the default of 2, new requests get stuck behind cancelled ones
                if (_body != null)
                {
                    request.Method = "POST";
                    request.ContentType = "application/json";
                    request.ContentLength = _body.Length;
                    using (Stream upload = request.GetRequestStream()) upload.Write(_body, 0, _body.Length);
                }
                using (WebResponse response = request.GetResponse())
                {
                    bool unwanted;
                    lock (_lock)
                    {
                        unwanted = _cancelled;
                        if (!unwanted) _answering = request;
                    }
                    if (unwanted) { Abort(request); return; }
                    using (var reader = new StreamReader(response.GetResponseStream(), Encoding.UTF8))
                    {
                        if (_streamed) error = ReadPieces(reader);
                        else ReadWhole(reader, request);
                    }
                }
            }
            catch (WebException e)
            {
                error = Explain(e);
            }
            catch (UriFormatException)
            {
                error = "The address in the settings is not valid: " + _baseUrl;
            }
            catch (FormatException)
            {
                error = "Something answers at " + _baseUrl + ", but it isn't Ollama";
            }
            catch (Exception e)
            {
                error = e.GetType().Name + ": " + e.Message;
            }
            finally
            {
                lock (Open) Open.Remove(request);
                lock (_lock)
                {
                    if (!_cancelled) _error = error;
                    _done = true;
                    _answering = null;
                }
            }
        }

        /// <summary>There is a limit for the whole time, because something else than Ollama may send an answer without an end.</summary>
        private void ReadWhole(StreamReader reader, HttpWebRequest request)
        {
            Stopwatch time = Stopwatch.StartNew();
            var part = new char[4096];
            int count;
            while ((count = reader.Read(part, 0, part.Length)) > 0)
            {
                Add(new string(part, 0, count));
                if (time.ElapsedMilliseconds < _timeoutMs) continue;
                Abort(request);
                throw new WebException(null, WebExceptionStatus.Timeout);
            }
        }

        /// <summary>A streamed answer has one JSON object per line. Returns what went wrong, or null.</summary>
        private string ReadPieces(StreamReader reader)
        {
            bool empty = true;
            string line;
            while ((line = reader.ReadLine()) != null)
            {
                if (line.Length == 0) continue;
                object json = Json.Parse(line);
                var error = Json.Get(json, "error") as string;
                if (error != null) return "Ollama: " + error;

                var piece = Json.Get(json, "message", "content") as string;
                if (!string.IsNullOrEmpty(piece))
                {
                    Add(piece);
                    empty = false;
                }
                if (!Equals(Json.Get(json, "done"), true)) continue;
                return empty && Equals(Json.Get(json, "done_reason"), "length")
                    ? "The model thought for so long that it never got to its answer. Try it with thinking off." : null;
            }
            return null;
        }

        private void Add(string text)
        {
            lock (_lock) _text.Append(text);
        }

        private string Explain(WebException e)
        {
            var response = e.Response as HttpWebResponse;
            if (response != null)
            {
                string body = "";
                try { using (var reader = new StreamReader(response.GetResponseStream(), Encoding.UTF8)) body = reader.ReadToEnd(); } catch { }
                string message = null;
                try { message = Json.Get(Json.Parse(body), "error") as string; } catch (FormatException) { }
                return message != null ? "Ollama: " + message : "Ollama answered with HTTP " + (int)response.StatusCode;
            }
            if (e.Status == WebExceptionStatus.Timeout)
                return "Ollama took longer than " + _timeoutMs / 1000 + " seconds to answer";
            if (e.Status == WebExceptionStatus.TrustFailure || e.Status == WebExceptionStatus.SecureChannelFailure)
                return "No secure connection to " + _baseUrl + " - is its certificate valid?";
            return "Can't reach Ollama at " + _baseUrl + " - is it running?";
        }

        /// <summary>One entry of the conversation that is sent to the model.</summary>
        internal struct Message
        {
            public string Role;
            public string Content;
            public Message(string role, string content) { Role = role; Content = content; }
        }

        /// <param name="think">"off", "on", "low", "medium", "high", or "default" to leave it to the model.</param>
        /// <param name="keepAlive">A time such as "30m", a number of seconds (-1 = for ever), or empty for Ollama's own setting.</param>
        /// <param name="options">Raw "name": value pairs for Ollama's options object, already formatted as JSON.</param>
        /// <param name="format">A JSON schema that the answer has to follow, or null.</param>
        public static string BuildBody(string model, string think, string keepAlive, IList<Message> messages, IDictionary<string, string> options, string format = null)
        {
            var sb = new StringBuilder("{\"model\":").Append(Json.Quote(model)).Append(",\"stream\":true");
            if (think == "off") sb.Append(",\"think\":false");
            else if (think == "on") sb.Append(",\"think\":true");
            else if (think != "default") sb.Append(",\"think\":").Append(Json.Quote(think));
            long seconds;
            if (long.TryParse(keepAlive, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out seconds))
                sb.Append(",\"keep_alive\":").Append(seconds.ToString(CultureInfo.InvariantCulture)); // as text, Ollama would insist on a unit
            else if (!string.IsNullOrEmpty(keepAlive)) sb.Append(",\"keep_alive\":").Append(Json.Quote(keepAlive));
            if (format != null) sb.Append(",\"format\":").Append(format);

            sb.Append(",\"options\":{");
            string separator = "";
            foreach (var option in options)
            {
                sb.Append(separator).Append(Json.Quote(option.Key)).Append(':').Append(option.Value);
                separator = ",";
            }
            sb.Append("},\"messages\":[");
            separator = "";
            foreach (Message message in messages)
            {
                sb.Append(separator).Append("{\"role\":").Append(Json.Quote(message.Role))
                  .Append(",\"content\":").Append(Json.Quote(message.Content)).Append('}');
                separator = ",";
            }
            return sb.Append("]}").ToString();
        }
    }
}
