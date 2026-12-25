using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Threading;

namespace OllamaJine
{
    /// <summary>
    /// Fetches a model into the folder of the built-in server. It goes on while the player plays, and can be continued later: until a file
    /// is complete and its checksum is right, it is called ".part", and a small file next to it remembers the link.
    /// </summary>
    internal sealed class Download
    {
        private const int MostFailures = 6;       // without any progress in between
        private const long Reserve = 300000000;   // bytes that stay free on the disk

        private sealed class Failure : Exception
        {
            public Failure(string text, string details) : base(details) { Text = text; }
            public readonly string Text;
        }

        /// <summary>The latest one, running or not. There is never more than one at a time.</summary>
        public static Download Current { get; private set; }
        public static bool IsRunning { get { return Current != null && !Current._over; } }

        public readonly HubFile File;
        private readonly string _link, _source;
        private readonly Thread _thread;
        private readonly byte[] _buffer = new byte[1 << 17];
        private readonly object _lock = new object();
        private HttpWebRequest _open;
        private volatile bool _stopped, _over, _checking;
        private long _before, _have;               // bytes of the finished parts, and of the present one

        /// <summary>The id of a text for the player, or null if nothing has gone wrong.</summary>
        public string Error { get; private set; }
        public bool IsOver { get { return _over; } }
        public bool HasSucceeded { get { return _over && !_stopped && Error == null; } }

        /// <summary>It reads what an earlier download has left.</summary>
        public bool IsChecking { get { return _checking; } }
        public int Percent { get { return (int)Math.Min(100, 100.0 * (Interlocked.Read(ref _before) + Interlocked.Read(ref _have)) / File.Size); } }

        private static string Folder { get { return Path.Combine(BuiltInServer.Folder, "models"); } }

        private Download(HubLink link, HubFile file, string commit, Thread previous)
        {
            File = file;
            _link = link.To(file);
            _source = HubLink.Site + "/" + link.Repository + "/resolve/" + commit + "/";
            _thread = new Thread(delegate ()
            {
                if (previous != null) previous.Join(); // it may still have the file open
                Run();
            }) { IsBackground = true, Name = "Model download", Priority = ThreadPriority.BelowNormal };
        }

        /// <summary>Does nothing if there is one already. Returns false if something is in the way, which <see cref="Error"/> then says.</summary>
        public static bool Start(HubLink link, HubFile file, string commit)
        {
            if (IsRunning) return true;
            Current = new Download(link, file, commit, Current != null && Current._thread.IsAlive ? Current._thread : null);
            if (!Current.CanBegin()) return false;
            Current._thread.Start();
            return true;
        }

        private bool CanBegin()
        {
            try
            {
                foreach (HubFile.Part part in File.Parts)
                {
                    var there = new FileInfo(Path.Combine(Folder, part.Name));
                    if (there.Exists && there.Length != part.Size) throw new Failure("HubExists", "there is another " + there.Name);
                }
                CheckSpace();
                return true;
            }
            catch (Exception e)
            {
                Fail(e);
                _over = true;
                return false;
            }
        }

        private void Fail(Exception e)
        {
            var failure = e as Failure;
            Error = failure != null ? failure.Text : "HubFailed";
            BuiltInServer.Log("The download has failed: " + e.Message);
        }

        /// <summary>What has arrived so far stays, so that it can be continued.</summary>
        public void Stop()
        {
            HttpWebRequest open;
            lock (_lock) { _stopped = true; _over = true; open = _open; }
            if (open != null) ThreadPool.QueueUserWorkItem(delegate { Abort(open); }); // it can block for a moment
        }

        /// <summary>The player has seen how it ended.</summary>
        public static void Forget() { if (!IsRunning) Current = null; }

        /// <summary>The link of a download that isn't finished, by the name of the model. Null if there is none.</summary>
        public static string LinkFor(string model)
        {
            try
            {
                string file = Folder + "/" + model + ".gguf.link"; // the name may contain anything, and Path.Combine doesn't like that
                return model.Length > 0 && System.IO.File.Exists(file) ? System.IO.File.ReadAllText(file).Trim() : null;
            }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
        }

        /// <summary>The models whose download isn't finished.</summary>
        public static List<string> Unfinished()
        {
            const string end = ".gguf.link";
            try
            {
                return Directory.GetFiles(Folder, "*" + end).Select(Path.GetFileName).Where(name => name.EndsWith(end, StringComparison.OrdinalIgnoreCase))
                    .Select(name => name.Substring(0, name.Length - end.Length)).ToList();
            }
            catch (IOException) { return new List<string>(); }
            catch (UnauthorizedAccessException) { return new List<string>(); }
        }

        /// <summary>Why the model isn't there yet, or null if nobody has begun to download it.</summary>
        public static string Explain(string model)
        {
            Download current = Current;
            if (current != null && !current._over && string.Equals(current.File.Name, model, StringComparison.OrdinalIgnoreCase))
                return "The model is still being downloaded (" + current.Percent.ToString(CultureInfo.InvariantCulture) + " %)";
            return LinkFor(model) == null ? null : "The model hasn't been downloaded completely. You can continue in the chat settings.";
        }

        private void Run()
        {
            string link = Path.Combine(Folder, File.Name + ".gguf.link");
            try
            {
                Directory.CreateDirectory(Folder);
                foreach (HubFile.Part part in File.Parts)
                {
                    foreach (FileInfo old in Outdated(part)) old.Delete();
                }
                System.IO.File.WriteAllText(link, _link);
                BuiltInServer.Log("Downloading " + _link + " (" + HubFile.Gigabytes(File.Size) + ")");
                // The first part stands for the whole model, so it has to come last.
                foreach (HubFile.Part part in File.Parts.Skip(1).Concat(File.Parts.Take(1)))
                {
                    if (!System.IO.File.Exists(Path.Combine(Folder, part.Name))) Fetch(part);
                    if (_stopped) return;
                    Interlocked.Exchange(ref _have, 0);
                    Interlocked.Add(ref _before, part.Size);
                }
                System.IO.File.Delete(link);
                BuiltInServer.Log("The model has been downloaded: " + File.Name);
            }
            catch (Exception e)
            {
                if (!_stopped) Fail(e);
            }
            finally { _over = true; }
        }

        private static string Unfinished(HubFile.Part part) { return part.Name + "." + part.Hash.Substring(0, 12) + ".part"; }

        /// <summary>What is left of a download of another version of this file. It is of no use any more.</summary>
        private static IEnumerable<FileInfo> Outdated(HubFile.Part part)
        {
            if (!Directory.Exists(Folder)) return new FileInfo[0];
            return new DirectoryInfo(Folder).GetFiles(part.Name + ".*.part").Where(file => !string.Equals(file.Name, Unfinished(part), StringComparison.OrdinalIgnoreCase));
        }

        private void CheckSpace()
        {
            long needed = Reserve, free;
            foreach (HubFile.Part part in File.Parts.Where(part => !System.IO.File.Exists(Path.Combine(Folder, part.Name))))
            {
                var begun = new FileInfo(Path.Combine(Folder, Unfinished(part)));
                needed += part.Size - (begun.Exists ? Math.Min(begun.Length, part.Size) : 0) - Outdated(part).Sum(old => old.Length);
            }
            try { free = new DriveInfo(Path.GetPathRoot(Path.GetFullPath(Folder))).AvailableFreeSpace; }
            catch (Exception e) { BuiltInServer.Log("Can't find out how much space is free: " + e.Message); return; } // such as a folder in the network
            if (free < needed) throw new Failure("HubNoSpace", HubFile.Gigabytes(needed) + " needed, " + HubFile.Gigabytes(free) + " free");
        }

        private void Fetch(HubFile.Part part)
        {
            string path = Path.Combine(Folder, Unfinished(part));
            var hash = new SHA256Managed();
            using (var file = new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.Read))
            {
                if (file.Length > part.Size) file.SetLength(0);
                _checking = file.Length > 0;
                long have = 0;
                int count;
                while (!_stopped && (count = file.Read(_buffer, 0, _buffer.Length)) > 0)
                {
                    hash.TransformBlock(_buffer, 0, count, null, 0);
                    Interlocked.Exchange(ref _have, have += count);
                }
                _checking = false;

                int failures = 0;
                while (have < part.Size && !_stopped)
                {
                    long before = have;
                    string problem;
                    try
                    {
                        problem = Receive(part, file, ref hash, ref have);
                    }
                    catch (WebException e)
                    {
                        var response = e.Response as HttpWebResponse;
                        int status = response == null ? 0 : (int)response.StatusCode;
                        if (response != null) response.Close();
                        if (status == 401 || status == 403 || status == 404) throw new Failure("HubNothing", e.Message);
                        problem = e.Message;
                    }
                    catch (IOException e) { problem = e.Message; }
                    if (_stopped || have == part.Size) break;
                    failures = have > before ? 1 : failures + 1;
                    if (failures >= MostFailures) throw new Failure("HubFailed", problem);
                    for (int i = 0; i < failures * 10 && !_stopped; i++) Thread.Sleep(100);
                }
                if (_stopped) return;
                hash.TransformFinalBlock(_buffer, 0, 0);
            }
            if (BitConverter.ToString(hash.Hash).Replace("-", "").ToLowerInvariant() != part.Hash)
            {
                System.IO.File.Delete(path);
                throw new Failure("HubDamaged", "the checksum of " + part.Name + " is wrong");
            }
            System.IO.File.Move(path, Path.Combine(Folder, part.Name));
        }

        /// <summary>Adds to the file what arrives on one connection. Returns why it isn't all of it.</summary>
        private string Receive(HubFile.Part part, FileStream file, ref SHA256Managed hash, ref long have)
        {
            HttpWebRequest request = HubLink.Request(_source + HubLink.Escape(part.Path));
            if (have > 0) request.AddRange(have);
            lock (_lock)
            {
                if (_stopped) return null;
                _open = request;
            }
            try
            {
                using (var response = (HttpWebResponse)request.GetResponse())
                using (Stream stream = response.GetResponseStream())
                {
                    if (have > 0 && response.StatusCode != HttpStatusCode.PartialContent) // it sends everything again
                    {
                        hash = new SHA256Managed();
                        file.SetLength(0);
                        Interlocked.Exchange(ref _have, have = 0);
                    }
                    int count;
                    while (!_stopped && (count = stream.Read(_buffer, 0, _buffer.Length)) > 0)
                    {
                        if (have + count > part.Size) throw new Failure("HubDamaged", part.Name + " is larger than it should be");
                        try { file.Write(_buffer, 0, count); }
                        catch (IOException e) { throw new Failure("HubFailed", e.Message); } // the disk, not the connection
                        hash.TransformBlock(_buffer, 0, count, null, 0);
                        Interlocked.Exchange(ref _have, have += count);
                    }
                }
                return "the connection was closed too early";
            }
            finally
            {
                lock (_lock) _open = null;
                if (have < part.Size) Abort(request); // or it would wait for the rest
            }
        }

        private static void Abort(HttpWebRequest request)
        {
            try { request.Abort(); } catch { }
        }
    }
}
