using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace OllamaJine
{
    /// <summary>A link to a model on Hugging Face, in one of the many forms in which people copy it.</summary>
    internal sealed class HubLink
    {
        /// <summary>The mod never contacts another site than this one, whatever the player pastes. Only the tests change it.</summary>
        public static string Site = "https://huggingface.co";

        private const string Name = @"([A-Za-z0-9_.\-]+/[A-Za-z0-9_.\-]+)(?::([A-Za-z0-9_.\-]+))?";
        private static readonly Regex Whole = new Regex(@"(?:^|[\s/.])(?:huggingface\.co|hf\.co)/" + Name + @"(?:/(?:tree|blob|resolve|raw)/([^/?#\s]+)(?:/([^?#\s]*))?)?(?:[/?#]|$)", RegexOptions.IgnoreCase);
        private static readonly Regex Opened = new Regex(@"[?&]show_file_info=([^&#\s]+)"); // a file that is open on the model's page
        private static readonly Regex Short = new Regex("^" + Name + "$");

        public string Repository;      // owner/name
        public string Version = "main"; // as it is written in a link
        public string Path = "";       // a file or a folder, or empty
        public string Tag = "";        // Ollama's way to choose a file, such as Q4_K_M

        /// <summary>Null if it isn't one.</summary>
        public static HubLink Read(string text)
        {
            text = text.Trim().Trim('"').Trim();
            Match match = Whole.Match(text);
            if (!match.Success)
            {
                match = Short.Match(text); // what the "copy" button on the page gives
                if (!match.Success || text.EndsWith(".gguf", StringComparison.OrdinalIgnoreCase) || text[0] == '.') return null;
            }
            var link = new HubLink { Repository = match.Groups[1].Value, Tag = match.Groups[2].Value };
            if (match.Groups[3].Success && match.Groups[3].Value.Length > 0) link.Version = match.Groups[3].Value;
            if (match.Groups[4].Success) link.Path = Uri.UnescapeDataString(match.Groups[4].Value).Trim('/');
            Match opened = Opened.Match(text);
            if (opened.Success && link.Path.Length == 0) link.Path = Uri.UnescapeDataString(opened.Groups[1].Value).Trim('/');
            return link;
        }

        /// <summary>What the list of files depends on.</summary>
        public string Source { get { return Repository + "/" + Version; } }

        public string To(HubFile file) { return "https://huggingface.co/" + Repository + "/blob/" + Version + "/" + Escape(file.Parts[0].Path); }

        public static string Escape(string path) { return string.Join("/", path.Split('/').Select(part => Uri.EscapeDataString(part)).ToArray()); }

        public static HttpWebRequest Request(string address)
        {
            var request = (HttpWebRequest)WebRequest.Create(address);
            request.UserAgent = "OllamaJINE";
            request.KeepAlive = false;
            request.Timeout = 20000;
            request.ReadWriteTimeout = 30000;
            return request;
        }
    }

    /// <summary>A model that can be downloaded. Very large ones are split into several files.</summary>
    internal sealed class HubFile
    {
        public sealed class Part
        {
            public string Path, Name, Hash; // the name is the path without the folders
            public long Size;
        }

        public readonly List<Part> Parts = new List<Part>();

        /// <summary>What the model will be called in the settings.</summary>
        public string Name { get { return Parts[0].Name.Substring(0, Parts[0].Name.Length - 5); } }
        public long Size { get { return Parts.Sum(part => part.Size); } }

        public static string Gigabytes(long bytes) { return (bytes / 1e9).ToString(bytes < 950000000 ? "0.00" : "0.0", CultureInfo.InvariantCulture) + " GB"; }
    }

    /// <summary>Asks Hugging Face which files there are at a link.</summary>
    internal sealed class HubListing
    {
        private static readonly Regex Numbered = new Regex(@"^(.*)-(\d{5})-of-(\d{5})\.gguf$", RegexOptions.IgnoreCase);
        // The name becomes the name of a file on the player's computer and a part of a command line.
        private static readonly Regex GoodName = new Regex(@"^[\w(\[][\w .,+=()\[\]\-]*\.gguf$", RegexOptions.IgnoreCase);

        public readonly string Source;
        private volatile bool _done;

        /// <summary>The exact version, so that the files can't change during the download.</summary>
        public string Commit { get; private set; }
        public List<HubFile> Files { get; private set; }

        /// <summary>The id of a text for the player, or null.</summary>
        public string Error { get; private set; }
        public bool IsDone { get { return _done; } }

        public HubListing(HubLink link)
        {
            Source = link.Source;
            Files = new List<HubFile>();
            string address = HubLink.Site + "/api/models/" + link.Repository + "/revision/" + link.Version + "?blobs=true";
            new Thread(delegate ()
            {
                try { Ask(address); }
                catch (WebException e)
                {
                    var response = e.Response as HttpWebResponse;
                    int status = response == null ? 0 : (int)response.StatusCode;
                    Error = status == 401 || status == 403 || status == 404 || status == 400 ? "HubNothing" : "HubOffline";
                    if (response != null) response.Close();
                }
                catch (Exception e)
                {
                    BuiltInServer.Log("Can't read the answer from Hugging Face: " + e.Message);
                    Error = "HubOffline";
                }
                _done = true;
            }) { IsBackground = true, Name = "Hugging Face" }.Start();
        }

        private void Ask(string address)
        {
            string answer;
            using (var response = (HttpWebResponse)HubLink.Request(address).GetResponse())
            using (var reader = new StreamReader(response.GetResponseStream(), Encoding.UTF8)) answer = reader.ReadToEnd();
            object json = Json.Parse(answer);
            Commit = Json.Get(json, "sha") as string;
            if (Commit == null || !Regex.IsMatch(Commit, "^[0-9a-f]{40,64}$")) throw new FormatException("no version");
            Files = Read(json);
            if (Files.Count == 0) Error = "HubNoFiles";
            else if (Json.Get(json, "gated") is string) Error = "HubGated";
        }

        /// <summary>The models among the files, the smallest first.</summary>
        public static List<HubFile> Read(object json)
        {
            var groups = new Dictionary<string, HubFile>();
            foreach (object entry in Json.Get(json, "siblings") as List<object> ?? new List<object>())
            {
                string path = Json.Get(entry, "rfilename") as string ?? "", hash = Json.Get(entry, "lfs", "sha256") as string ?? "";
                string name = path.Substring(path.LastIndexOf('/') + 1);
                double size = Json.Get(entry, "size") as double? ?? 0;
                if (!GoodName.IsMatch(name) || !Regex.IsMatch(hash, "^[0-9a-f]{64}$") || size < 1 || size > 1e15) continue;
                if (name.IndexOf("mmproj", StringComparison.OrdinalIgnoreCase) >= 0 || name.IndexOf("imatrix", StringComparison.OrdinalIgnoreCase) >= 0) continue; // help other models
                Match number = Numbered.Match(path);
                string group = number.Success ? number.Groups[1].Value + "/" + number.Groups[3].Value : path;
                HubFile file;
                if (!groups.TryGetValue(group, out file)) groups.Add(group, file = new HubFile());
                file.Parts.Add(new HubFile.Part { Path = path, Name = name, Hash = hash, Size = (long)size });
            }
            foreach (HubFile file in groups.Values) file.Parts.Sort((a, b) => string.CompareOrdinal(a.Name, b.Name));
            return groups.Values.Where(IsComplete).OrderBy(file => file.Size).ToList();
        }

        private static bool IsComplete(HubFile file)
        {
            Match number = Numbered.Match(file.Parts[0].Name);
            return !number.Success || file.Parts.Count == int.Parse(number.Groups[3].Value, CultureInfo.InvariantCulture)
                && number.Groups[2].Value == "00001" && file.Parts.Select(part => part.Name).Distinct().Count() == file.Parts.Count;
        }

        /// <summary>What there is to choose from: the files in the folder of the link, or all of them.</summary>
        public List<HubFile> Choices(HubLink link)
        {
            List<HubFile> inside = Files.Where(file => file.Parts[0].Path.StartsWith(link.Path + "/", StringComparison.OrdinalIgnoreCase)).ToList();
            return link.Path.Length > 0 && inside.Count > 0 ? inside : Files;
        }

        /// <summary>The file that the link means. Without a hint in it, that is the usual compromise between size and quality. Null if there is none.</summary>
        public HubFile Pick(HubLink link)
        {
            if (link.Path.EndsWith(".gguf", StringComparison.OrdinalIgnoreCase))
                return Files.Find(file => file.Parts.Any(part => string.Equals(part.Path, link.Path, StringComparison.OrdinalIgnoreCase)));
            List<HubFile> choices = Choices(link);
            if (choices.Count == 1) return choices[0];
            string tag = link.Tag.Length > 0 && !string.Equals(link.Tag, "latest", StringComparison.OrdinalIgnoreCase) ? link.Tag : "Q4_K_M";
            var wanted = new Regex(@"(^|[^A-Za-z0-9])" + Regex.Escape(tag) + @"($|[^A-Za-z0-9_])", RegexOptions.IgnoreCase);
            return choices.Where(file => wanted.IsMatch(file.Name)).OrderBy(file => file.Name.Length).FirstOrDefault();
        }

        /// <summary>The names for the list, without what all of them have in common.</summary>
        public static List<string> Labels(List<HubFile> files)
        {
            List<string> names = files.Select(file => Regex.Replace(file.Name, @"-00001-of-\d{5}$", "")).ToList();
            int same = 0;
            if (names.Count > 1)
            {
                int shortest = names.Min(name => name.Length);
                while (same < shortest && names.All(name => name[same] == names[0][same])) same++;
                while (same > 0 && ".-_ ".IndexOf(names[0][same - 1]) < 0) same--;
                if (names.Any(name => name.Length == same)) same = 0;
            }
            return names.Select((name, i) => name.Substring(same) + "   " + HubFile.Gigabytes(files[i].Size)).ToList();
        }
    }
}
