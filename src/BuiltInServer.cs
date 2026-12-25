using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace OllamaJine
{
    /// <summary>
    /// The server that the mod brings along: llama.cpp's llama-server.exe, for players who don't want to install anything else. It is a
    /// program of its own, because a model that crashes must not take the game with it. The first request starts it, and it ends with the game.
    /// </summary>
    internal static class BuiltInServer
    {
        /// <summary>What to write in the settings instead of an address.</summary>
        public const string Address = "built-in";

        private const int MissingLibrary = unchecked((int)0xC0000135);

        /// <summary>Where the folders "llama" with the program and "models" are.</summary>
        public static string Folder = "";
        public static Action<string> Log = delegate { };

        /// <summary>How much of the graphics memory that is free at the start has to stay free, in megabytes.</summary>
        public static int Spare = 2000;

        // The address stays the same while the game runs. The key keeps out web pages, which could otherwise talk to the server through the browser.
        private static readonly int Port = FreePort();
        private static readonly string Key = Guid.NewGuid().ToString("N");

        private static readonly object Lock = new object();
        private static Process _process;
        private static string _arguments;     // of the running program
        private static bool _ready;
        private static bool _withoutCard;     // with these arguments, it doesn't get along with the graphics card
        private static int _crashes;          // since the last answer
        private static int _count, _newest;   // the settings can change while requests are waiting; the newest ones count
        private static IntPtr _job;

        private static string Program { get { return Path.Combine(Path.Combine(Folder, "llama"), "llama-server.exe"); } }
        private static string Models { get { return Path.Combine(Folder, "models"); } }
        private static string LogFile { get { return Path.Combine(Folder, "llama-server.log"); } }

        public static bool IsInstalled { get { return File.Exists(Program); } }

        public static bool IsMeantBy(string address) { return string.Equals(address.Trim(), Address, StringComparison.OrdinalIgnoreCase); }

        /// <summary>The name of a model as the mod writes it. Players also paste a whole path in quotation marks, or the name with its ending.</summary>
        public static string NameOf(string model)
        {
            model = model.Trim().Trim('"').Trim();
            model = model.Substring(model.LastIndexOfAny(new[] { '/', '\\' }) + 1);
            return model.EndsWith(".gguf", StringComparison.OrdinalIgnoreCase) ? model.Substring(0, model.Length - 5) : model;
        }

        /// <summary>The models in the folder. Null if there is no server to run them.</summary>
        public static List<ModelInfo> Find()
        {
            if (!IsInstalled) return null;
            try
            {
                Directory.CreateDirectory(Models); // so that the player finds it
                return Directory.GetFiles(Models, "*.gguf").Select(ModelFile.Read).Where(model => model != null).ToList();
            }
            catch (Exception e)
            {
                if (!(e is IOException) && !(e is UnauthorizedAccessException)) throw;
                Log("Can't read the folder with the models: " + e.Message);
                return new List<ModelInfo>();
            }
        }

        /// <summary>How to talk to it once it runs with these settings.</summary>
        public static Api Api(string model, int context, string keepAlive, string options)
        {
            return new BuiltInApi("http://127.0.0.1:" + Port.ToString(CultureInfo.InvariantCulture) + "/v1", Key, model, Arguments(model, context, keepAlive, options, Spare), Interlocked.Increment(ref _count));
        }

        /// <summary>The settings as the program wants them. Everything that isn't listed here comes from the model itself.</summary>
        public static string Arguments(string model, int context, string keepAlive, string options, int spare)
        {
            string layers = null;
            foreach (string option in options.Split(','))
            {
                string[] pair = option.Split('=');
                int number;
                if (pair.Length == 2 && pair[0].Trim() == "num_gpu" && int.TryParse(pair[1].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out number) && number >= 0)
                    layers = number.ToString(CultureInfo.InvariantCulture);
            }
            // It moves only as much of the model to the card as fits beside the game. --offline: it must never download anything.
            return "--model \"../models/" + model + ".gguf\" --ctx-size " + context.ToString(CultureInfo.InvariantCulture)
                + " --parallel 1 --cache-ram 1024 --prio -1 --offline --no-ui --no-slots --fit-target " + spare.ToString(CultureInfo.InvariantCulture)
                + (layers == null ? "" : " --gpu-layers " + layers) + " --sleep-idle-seconds " + Seconds(keepAlive).ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>The time in Ollama's way of writing, in seconds. -1 means for ever.</summary>
        public static int Seconds(string time)
        {
            time = time.Trim();
            if (time.Length == 0) return 300;
            if (time[0] == '-') return -1;
            double sum = 0;
            string number = "";
            foreach (char c in time + (char.IsLetter(time[time.Length - 1]) ? "" : "s"))
            {
                if (char.IsDigit(c) || c == '.') { number += c; continue; }
                double value;
                if (!double.TryParse(number, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out value)) return 300;
                sum += value * (c == 'h' ? 3600 : c == 'm' ? 60 : 1);
                number = "";
            }
            return (int)Math.Max(1, Math.Min(sum, 1000000)); // 0 is not allowed
        }

        /// <summary>Starts the program if necessary and waits until the model is loaded. Not for the game's main thread.</summary>
        /// <param name="age">The number of the settings, which is larger for newer ones.</param>
        /// <returns>What went wrong, or null.</returns>
        public static string Prepare(string model, string arguments, int age, int timeoutMs, Func<bool> cancelled)
        {
            Stopwatch time = Stopwatch.StartNew();
            while (true)
            {
                lock (Lock)
                {
                    if (cancelled()) return null;
                    if (_arguments != arguments)
                    {
                        if (age < _newest) return "The settings have changed in the meantime";
                        Stop();
                        _arguments = arguments;
                        _withoutCard = false;
                        _crashes = 0;
                    }
                    _newest = Math.Max(_newest, age);
                    if (_process != null && _process.HasExited)
                    {
                        int code = _process.ExitCode;
                        bool wasReady = _ready;
                        Stop();
                        if (code == MissingLibrary) return "The built-in server needs Microsoft's Visual C++ Redistributable (x64). Get it from aka.ms/vs/17/release/vc_redist.x64.exe";
                        if (wasReady)
                        {
                            Log("The built-in server has stopped (code " + code.ToString(CultureInfo.InvariantCulture) + ") and is started again. The reason may be in BepInEx/llama-server.old.log");
                            if (_crashes >= 2) _withoutCard = true;
                        }
                        else
                        {
                            string why = "The built-in server can't run this model (code " + code.ToString(CultureInfo.InvariantCulture) + "). The reason may be in BepInEx/llama-server.log";
                            if (_withoutCard) { _withoutCard = false; return why; }
                            Log(why + ". Trying it once more without the graphics card.");
                            _withoutCard = true;
                        }
                    }
                    if (_process == null)
                    {
                        if (!IsInstalled) return "The built-in server is missing: " + Program;
                        if (!File.Exists(Models + "/" + model + ".gguf")) return Download.Explain(model) ?? "There is no model with this name in BepInEx/models: " + model;
                        try { Start(arguments); }
                        catch (Exception e) { Stop(); return "The built-in server doesn't start: " + e.Message; }
                    }
                    if (_ready) return null;
                }
                if (IsHealthy())
                {
                    lock (Lock)
                    {
                        if (_process != null && _arguments == arguments && !_process.HasExited)
                        {
                            _ready = true;
                            Log("The built-in server is ready after " + time.ElapsedMilliseconds.ToString(CultureInfo.InvariantCulture) + " ms" + (_withoutCard ? ", without the graphics card" : ""));
                            return null;
                        }
                    }
                }
                if (time.ElapsedMilliseconds > timeoutMs) return "The built-in server is still loading the model. Try again in a moment.";
                Thread.Sleep(50);
            }
        }

        private static void Start(string arguments)
        {
            var start = new ProcessStartInfo(Program, arguments + (_withoutCard ? " --device none" : "") + " --host 127.0.0.1 --port " + Port.ToString(CultureInfo.InvariantCulture)
                + " --log-file \"" + Path.Combine("..", "llama-server.log") + "\"")
            {
                // With short paths from here, it doesn't matter what characters the way to the game's folder has.
                WorkingDirectory = Path.GetDirectoryName(Program), UseShellExecute = false, CreateNoWindow = true
            };
            foreach (string name in start.EnvironmentVariables.Keys.Cast<string>().Where(name => name.StartsWith("LLAMA_", StringComparison.OrdinalIgnoreCase)).ToList())
                start.EnvironmentVariables.Remove(name); // settings for another llama.cpp on this computer
            start.EnvironmentVariables["LLAMA_API_KEY"] = Key;
            try
            {
                string old = Path.ChangeExtension(LogFile, ".old.log");
                File.Delete(old);
                if (File.Exists(LogFile)) File.Move(LogFile, old);
            }
            catch (IOException) { } catch (UnauthorizedAccessException) { }
            _ready = false;
            _process = Process.Start(start);
            TieToGame(_process);
        }

        /// <summary>The connection was lost before the model had written anything. Returns true if the program has crashed and it is worth asking again.</summary>
        public static bool HasCrashed()
        {
            for (int i = 0; i < 20; i++)
            {
                lock (Lock)
                {
                    if (_process == null) return false;
                    if (_process.HasExited) return _ready && ++_crashes <= 2;
                }
                Thread.Sleep(50); // the connection is gone a moment before the program
            }
            return false;
        }

        public static void HasAnswered() { lock (Lock) _crashes = 0; }

        /// <summary>Ends the program, for example because the settings have changed.</summary>
        public static void Stop()
        {
            lock (Lock)
            {
                if (_process == null) return;
                try { if (!_process.HasExited) { _process.Kill(); _process.WaitForExit(3000); } }
                catch (Exception e) { Log("Can't stop the built-in server: " + e.Message); }
                _process.Dispose();
                _process = null;
                _ready = false;
            }
        }

        /// <summary>The player has chosen another server, so this one only takes up memory.</summary>
        public static void StopLater() { if (_process != null) ThreadPool.QueueUserWorkItem(delegate { Stop(); }); }

        private static bool IsHealthy()
        {
            try
            {
                var request = (HttpWebRequest)WebRequest.Create("http://127.0.0.1:" + Port.ToString(CultureInfo.InvariantCulture) + "/health");
                request.Proxy = null;
                request.KeepAlive = false;
                request.Timeout = request.ReadWriteTimeout = 2000;
                using (var response = (HttpWebResponse)request.GetResponse()) return response.StatusCode == HttpStatusCode.OK;
            }
            catch (WebException) { return false; } // it is still starting, or loading the model
        }

        private static int FreePort()
        {
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            int port = ((IPEndPoint)listener.LocalEndpoint).Port;
            listener.Stop();
            return port;
        }

        // ---- Windows ends everything in a "job" when its last handle is closed. That also happens if the game crashes. ----

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr CreateJobObjectW(IntPtr security, string name);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool SetInformationJobObject(IntPtr job, int kind, byte[] information, int length);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool AssignProcessToJobObject(IntPtr job, IntPtr process);

        private static void TieToGame(Process process)
        {
            const int extendedLimits = 9, size = 144, flags = 16; // JOBOBJECT_EXTENDED_LIMIT_INFORMATION in 64 bits, and where its LimitFlags are
            if (_job == IntPtr.Zero)
            {
                _job = CreateJobObjectW(IntPtr.Zero, null);
                var limits = new byte[size];
                BitConverter.GetBytes(0x2000).CopyTo(limits, flags); // JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE
                if (!SetInformationJobObject(_job, extendedLimits, limits, size)) Log("The built-in server may go on running if the game crashes.");
            }
            if (!AssignProcessToJobObject(_job, process.Handle)) Log("The built-in server may go on running if the game crashes.");
        }
    }

    /// <summary>The built-in server speaks OpenAI's language, but has to be started first.</summary>
    internal sealed class BuiltInApi : OpenAiApi
    {
        private readonly string _model, _arguments;
        private readonly int _age;

        public BuiltInApi(string url, string key, string model, string arguments, int age) : base(url, key)
        {
            _age = age;
            _model = model;
            _arguments = arguments;
        }

        public override string Name { get { return "The built-in server"; } }

        public override string Prepare(int timeoutMs, Func<bool> cancelled) { return BuiltInServer.Prepare(_model, _arguments, _age, timeoutMs, cancelled); }

        public override bool TryAgain() { return BuiltInServer.HasCrashed(); }

        public override void Answered() { BuiltInServer.HasAnswered(); }
    }

    /// <summary>What the beginning of a .gguf file says about the model.</summary>
    internal static class ModelFile
    {
        private static readonly int[] Sizes = { 1, 1, 2, 2, 4, 4, 4, 1, 0, 0, 8, 8, 8 }; // of the types of values; 8 is text, 9 a list

        /// <summary>Null if it isn't a model of its own.</summary>
        public static ModelInfo Read(string path)
        {
            string name = Path.GetFileNameWithoutExtension(path);
            var part = System.Text.RegularExpressions.Regex.Match(name, @"-(\d{5})-of-\d{5}$");
            if (part.Success && part.Groups[1].Value != "00001") return null; // the first one stands for all of them
            var model = new ModelInfo { Name = name };
            try
            {
                using (var file = new BinaryReader(new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)))
                {
                    if (new string(file.ReadChars(4)) != "GGUF") { model.CanChat = false; return model; }
                    file.ReadUInt32(); // version
                    file.ReadUInt64(); // number of tensors
                    ulong count = file.ReadUInt64();
                    for (ulong i = 0; i < count && i < 1000; i++)
                    {
                        string key = Text(file);
                        uint type = file.ReadUInt32();
                        if (type == 8)
                        {
                            string value = Text(file);
                            if (key == "general.type" && value != "model" || key == "general.architecture" && (value == "clip" || value.Contains("bert"))) return null; // helps another model
                        }
                        else if (type == 9)
                        {
                            uint kind = file.ReadUInt32();
                            ulong length = file.ReadUInt64();
                            if (kind == 9 || length > 1000) break; // the vocabulary; everything of interest comes before it
                            for (ulong j = 0; j < length; j++) if (kind == 8) Text(file); else file.ReadBytes(Sizes[kind]);
                        }
                        else if (key.EndsWith(".context_length", StringComparison.Ordinal) && Sizes[type] == 4)
                        {
                            model.MaxContext = (int)Math.Min(file.ReadUInt32(), int.MaxValue);
                            break;
                        }
                        else file.ReadBytes(Sizes[type]);
                    }
                }
            }
            catch (Exception e) // it is damaged, or still being copied
            {
                model.CanChat = false;
                if (!(e is IOException) && !(e is IndexOutOfRangeException) && !(e is ArgumentException) && !(e is UnauthorizedAccessException)) throw;
            }
            return model;
        }

        private static string Text(BinaryReader file)
        {
            ulong length = file.ReadUInt64();
            if (length > 10000000) throw new IOException();
            return Encoding.UTF8.GetString(file.ReadBytes((int)length));
        }
    }
}
