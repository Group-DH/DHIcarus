/**
    * @author Group DH Team
    * @see https://group-dh.com
    * @since 10/12/2026
**/

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Win32;

namespace DHIcarus
{
    sealed class Release
    {
        public Version Version;
        public string Tag, Asset, Url, Sha256;
        public long Size;
    }

    sealed class DhApp
    {
        public readonly string Name;
        readonly string english, dutch, french, german;
        public readonly bool Self;
        public string Exe;
        public Version Installed;
        public Release Latest;
        public DateTime CheckedAt;
        public string Error;
        public Image Logo;

        public DhApp(string name, string english, string dutch, string french, string german, bool self)
        {
            Name = name;
            this.english = english;
            this.dutch = dutch;
            this.french = french;
            this.german = german;
            Self = self;
            try
            {
                var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("apps." + name + ".png");
                if (stream != null) Logo = Image.FromStream(stream);
            }
            catch { }
        }

        public string Description { get { return Settings.T(english, dutch, french, german); } }
        public string Repo { get { return "Group-DH/" + Name; } }
        public bool IsInstalled { get { return Installed != null; } }
        public bool UpdateAvailable { get { return Latest != null && Installed != null && Latest.Version > Installed; } }
    }

    static class Apps
    {
        public static readonly DhApp[] All =
        {
            new DhApp("DHFile", "Modern tabbed file explorer", "Moderne verkenner met tabbladen", "Explorateur moderne à onglets", "Moderner Dateimanager mit Tabs", false),
            new DhApp("DHMail", "Mail, calendar and contacts", "Mail, agenda en contacten", "Mail, agenda et contacts", "Mail, Kalender und Kontakte", false),
            new DhApp("DHTerminal", "Terminal with every shell and WSL distro", "Terminal met elke shell en WSL-distro", "Terminal avec chaque shell et distro WSL", "Terminal mit jeder Shell und WSL-Distro", false),
            new DhApp("DHKeyboard", "Glass keyboard for your touchscreen", "Glazen toetsenbord voor je touchscreen", "Clavier en verre pour votre écran tactile", "Glastastatur für deinen Touchscreen", false),
            new DhApp("DHIcarus", "Icarus, your assistant on the desktop", "Icarus, je assistent op het bureaublad", "Icarus, votre assistant sur le bureau", "Icarus, dein Assistent auf dem Desktop", true),
        };

        public static Version Own
        {
            get { return Norm(Assembly.GetExecutingAssembly().GetName().Version); }
        }

        public static Version Norm(Version v)
        {
            return v == null ? null : new Version(v.Major, v.Minor, Math.Max(0, v.Build));
        }

        public static Version Parse(string text)
        {
            if (string.IsNullOrEmpty(text)) return null;
            var m = Regex.Match(text, @"\d+(\.\d+){1,3}");
            Version v;
            return m.Success && Version.TryParse(m.Value, out v) ? Norm(v) : null;
        }

        public static void Detect(DhApp app)
        {
            if (app.Self)
            {
                app.Installed = Own;
                app.Exe = Application.ExecutablePath;
                return;
            }
            app.Installed = null;
            app.Exe = null;
            foreach (var hive in new[] { RegistryHive.CurrentUser, RegistryHive.LocalMachine })
                foreach (var view in new[] { RegistryView.Registry64, RegistryView.Registry32 })
                {
                    try
                    {
                        using (var root = RegistryKey.OpenBaseKey(hive, view))
                        using (var key = root.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall"))
                        {
                            if (key == null) continue;
                            foreach (var sub in key.GetSubKeyNames())
                                using (var entry = key.OpenSubKey(sub))
                                {
                                    if (entry == null || !string.Equals(entry.GetValue("DisplayName") as string, app.Name, StringComparison.OrdinalIgnoreCase)) continue;
                                    string exe = ExeFromIcon(entry.GetValue("DisplayIcon") as string);
                                    if (exe == null || !File.Exists(exe)) continue;
                                    app.Exe = exe;
                                    app.Installed = Parse(entry.GetValue("DisplayVersion") as string) ?? Parse(FileVersionInfo.GetVersionInfo(exe).ProductVersion);
                                    return;
                                }
                        }
                    }
                    catch { }
                }
            string guess = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", app.Name.ToLowerInvariant(), app.Name + ".exe");
            if (File.Exists(guess))
            {
                app.Exe = guess;
                app.Installed = Parse(FileVersionInfo.GetVersionInfo(guess).ProductVersion) ?? new Version(0, 0, 0);
            }
        }

        static string ExeFromIcon(string icon)
        {
            if (string.IsNullOrEmpty(icon)) return null;
            icon = icon.Trim();
            int comma = icon.LastIndexOf(',');
            if (comma > 0 && Regex.IsMatch(icon.Substring(comma + 1).Trim(), @"^-?\d+$")) icon = icon.Substring(0, comma);
            return icon.Trim().Trim('"');
        }

        public static Task<Release> LatestAsync(DhApp app, bool fresh)
        {
            if (!fresh && app.Latest != null && DateTime.UtcNow - app.CheckedAt < TimeSpan.FromMinutes(3))
                return Task.FromResult(app.Latest);
            return Task.Run(() =>
            {
                try
                {
                    Release release;
                    try { release = Latest(app); }
                    catch (WebException e)
                    {
                        var response = e.Response as HttpWebResponse;
                        if (response == null || response.StatusCode == HttpStatusCode.NotFound) throw;
                        release = LatestFromSite(app);
                    }
                    app.Latest = release;
                    app.CheckedAt = DateTime.UtcNow;
                    app.Error = null;
                    return release;
                }
                catch (WebException e)
                {
                    var response = e.Response as HttpWebResponse;
                    app.Error = response == null ? Settings.T("no connection to GitHub", "geen verbinding met GitHub", "pas de connexion à GitHub", "keine Verbindung zu GitHub")
                        : response.StatusCode == HttpStatusCode.NotFound ? Settings.T("no release on GitHub yet", "nog geen release op GitHub", "pas encore de version sur GitHub", "noch keine Version auf GitHub")
                        : (int)response.StatusCode == 403 ? Settings.T("GitHub limit reached, try again later", "GitHub limiet bereikt, probeer later", "limite GitHub atteinte, réessayez plus tard", "GitHub-Limit erreicht, später erneut versuchen")
                        : Settings.T("GitHub error ", "GitHub gaf fout ", "erreur GitHub ", "GitHub-Fehler ") + (int)response.StatusCode;
                    return null;
                }
                catch (Exception)
                {
                    app.Error = Settings.T("could not read the latest version", "kon de laatste versie niet lezen", "impossible de lire la dernière version", "neueste Version konnte nicht gelesen werden");
                    return null;
                }
            });
        }

        static Release Latest(DhApp app)
        {
            string json;
            using (var web = Client())
            {
                web.Headers[HttpRequestHeader.Accept] = "application/vnd.github+json";
                json = web.DownloadString("https://api.github.com/repos/" + app.Repo + "/releases/latest");
            }
            var data = new JavaScriptSerializer().DeserializeObject(json) as Dictionary<string, object>;
            if (data == null) throw new FormatException();
            var release = new Release { Tag = data["tag_name"] as string };
            release.Version = Parse(release.Tag);
            var assets = data.ContainsKey("assets") ? data["assets"] as object[] : null;
            if (assets != null)
                foreach (Dictionary<string, object> asset in assets)
                {
                    string name = asset["name"] as string ?? "";
                    if (!name.StartsWith(app.Name, StringComparison.OrdinalIgnoreCase) || !name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) continue;
                    release.Asset = name;
                    release.Url = asset["browser_download_url"] as string;
                    release.Size = Convert.ToInt64(asset["size"]);
                    object digest;
                    if (asset.TryGetValue("digest", out digest) && digest is string && ((string)digest).StartsWith("sha256:"))
                        release.Sha256 = ((string)digest).Substring(7);
                    break;
                }
            if (release.Version == null || release.Url == null) throw new FormatException();
            return release;
        }

        static Release LatestFromSite(DhApp app)
        {
            var request = (HttpWebRequest)WebRequest.Create("https://github.com/" + app.Repo + "/releases/latest");
            request.Method = "HEAD";
            request.AllowAutoRedirect = false;
            request.UserAgent = "DHIcarus";
            string location;
            using (var response = (HttpWebResponse)request.GetResponse()) location = response.Headers[HttpResponseHeader.Location] ?? "";
            var match = Regex.Match(location, @"/releases/tag/([^/?#]+)$");
            if (!match.Success) throw new FormatException();
            var release = new Release { Tag = Uri.UnescapeDataString(match.Groups[1].Value) };
            release.Version = Parse(release.Tag);
            release.Asset = app.Name + "-Setup-" + release.Tag + ".exe";
            release.Url = "https://github.com/" + app.Repo + "/releases/download/" + release.Tag + "/" + release.Asset;
            if (release.Version == null) throw new FormatException();
            return release;
        }

        public static WebClient Client()
        {
            var web = new WebClient();
            web.Headers[HttpRequestHeader.UserAgent] = "DHIcarus";
            web.Encoding = System.Text.Encoding.UTF8;
            return web;
        }

        public static async Task<string> DownloadAsync(Release release, Action<int> progress)
        {
            string folder = Path.Combine(Path.GetTempPath(), "Group DH");
            Directory.CreateDirectory(folder);
            string file = Path.Combine(folder, release.Asset);
            string part = file + ".part";
            using (var web = Client())
            {
                web.DownloadProgressChanged += (s, e) => progress(e.ProgressPercentage);
                await web.DownloadFileTaskAsync(new Uri(release.Url), part);
            }
            if (release.Sha256 != null)
            {
                string hash = await Task.Run(() =>
                {
                    using (var sha = SHA256.Create())
                    using (var stream = File.OpenRead(part))
                        return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
                });
                if (!string.Equals(hash, release.Sha256, StringComparison.OrdinalIgnoreCase))
                {
                    File.Delete(part);
                    throw new InvalidDataException(Settings.T("The download is damaged.", "De download is beschadigd.", "Le téléchargement est endommagé.", "Der Download ist beschädigt."));
                }
            }
            if (File.Exists(file)) File.Delete(file);
            File.Move(part, file);
            return file;
        }

        public static Task RunAsync(string file, string args)
        {
            var done = new TaskCompletionSource<bool>();
            var process = new Process { StartInfo = new ProcessStartInfo(file, args ?? "") { UseShellExecute = true }, EnableRaisingEvents = true };
            process.Exited += (s, e) => { done.TrySetResult(true); process.Dispose(); };
            process.Start();
            return done.Task;
        }
    }
}