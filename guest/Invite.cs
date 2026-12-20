using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Linq;

namespace JoinEight
{
    internal sealed class Invite
    {
        private readonly string key;
        internal readonly string Endpoint;
        private Invite(string value, string ip) { key = value; Endpoint = ip + ":27185"; }

        private static readonly Regex Format = new Regex(
            @"\Asetinfo eightkey ([0-9A-F]{24}); connect ([0-9]{1,3}(?:\.[0-9]{1,3}){3}):27185\z",
            RegexOptions.CultureInvariant);

        internal static Invite Parse(string value)
        {
            if (String.IsNullOrEmpty(value) || value.Length > 96) return null;
            Match m = Format.Match(value);
            IPAddress ip;
            if (!m.Success || !IPAddress.TryParse(m.Groups[2].Value, out ip)
                || ip.ToString() != m.Groups[2].Value) return null;
            byte[] b = ip.GetAddressBytes();
            // The host only issues guest invites for private LAN / overlay addresses.
            // Loopback is the host's solo mode and has no guest invite.
            if (b.Length != 4 || !(b[0] == 10 || b[0] == 192 && b[1] == 168
                || b[0] == 172 && b[1] >= 16 && b[1] <= 31
                || b[0] == 100 && b[1] >= 64 && b[1] <= 127)) return null;
            return new Invite(m.Groups[1].Value, ip.ToString());
        }
        internal string ConsoleLine() { return "setinfo eightkey " + key + "; connect " + Endpoint; }
        internal byte[] Config() { return Encoding.ASCII.GetBytes("setinfo eightkey " + key + "\r\nconnect " + Endpoint + "\r\n"); }
        public override string ToString() { return Endpoint; }
    }

    internal static class Library
    {
        static bool Regular(string path)
        {
            return File.Exists(path) && (File.GetAttributes(path) & FileAttributes.ReparsePoint) == 0;
        }
        static bool DirectoryOk(string path)
        {
            return Directory.Exists(path) && (File.GetAttributes(path) & FileAttributes.ReparsePoint) == 0;
        }
        static bool Local(string path)
        {
            return !String.IsNullOrEmpty(path) && path.Length > 3 && Regex.IsMatch(path,@"\A[a-zA-Z]:[\\/]")
                && path.IndexOf(':',2) < 0;
        }
        static string SmallFile(string path)
        {
            if (!Regular(path) || new FileInfo(path).Length > 1048576) return "";
            return File.ReadAllText(path);
        }
        internal static string ConfigFolder(string exe)
        {
            if (!Local(exe) || !Path.GetFileName(exe).Equals("left4dead2.exe", StringComparison.OrdinalIgnoreCase))
                return null;
            string root = Path.GetDirectoryName(Path.GetFullPath(exe));
            string game = Path.Combine(root,"left4dead2");
            string cfg = Path.Combine(game,"cfg");
            if (!Regular(exe) || !DirectoryOk(root) || !DirectoryOk(game) || !DirectoryOk(cfg)
                || !Regular(Path.Combine(game,"gameinfo.txt"))) return null;
            if (!Regex.IsMatch(SmallFile(Path.Combine(game,"steam.inf")),@"(?im)^appid[ \t]*=[ \t]*550[ \t]*\r?$")) return null;
            return cfg;
        }
        internal static string Find(string steam)
        {
            if (!Local(steam)) return null;
            string root = Path.GetDirectoryName(steam);
            string index = Path.Combine(root,"steamapps","libraryfolders.vdf");
            List<string> folders = new List<string> { root };
            try {
                foreach (Match m in Regex.Matches(SmallFile(index), @"""path""\s+""([^""\r\n]+)"""))
                {
                    string path = m.Groups[1].Value.Replace(@"\\", @"\");
                    if (Local(path)) folders.Add(path);
                }
            } catch (IOException) { } catch (UnauthorizedAccessException) { }
            foreach (string folder in folders.Distinct(StringComparer.OrdinalIgnoreCase)) {
                try {
                    string apps = Path.Combine(folder,"steamapps");
                    Match m = Regex.Match(SmallFile(Path.Combine(apps,"appmanifest_550.acf")),
                                          @"""installdir""\s+""([a-zA-Z0-9 _\-]+)""");
                    string exe = Path.Combine(apps,"common",m.Success ? m.Groups[1].Value : "Left 4 Dead 2","left4dead2.exe");
                    if (ConfigFolder(exe) != null) return exe;
                } catch (IOException) { } catch (UnauthorizedAccessException) { } catch (ArgumentException) { }
            }
            return null;
        }
    }

    internal enum Cleanup { Removed, Changed, Busy }
    internal sealed class Ticket
    {
        private readonly string exe, file;
        private readonly byte[] expected;
        internal string Name { get { return Path.GetFileName(file); } }

        private Ticket(string gameExe, Invite invite)
        {
            exe = gameExe;
            string cfg = Library.ConfigFolder(gameExe);
            if (cfg == null || invite == null) throw new InvalidDataException("Select a valid installation and invite.");
            file = Path.Combine(cfg, "eightjoin_" + Guid.NewGuid().ToString("N") + ".cfg");
            expected = invite.Config();
        }

        internal static Ticket Create(string gameExe, Invite invite)
        {
            Ticket ticket = new Ticket(gameExe,invite);
            // CreateNew refuses any existing path. No other files are modified.
            using (var output = new FileStream(ticket.file,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            {
                output.Write(ticket.expected,0,ticket.expected.Length);
                output.Flush(true);
            }
            return ticket;
        }
        internal ProcessStartInfo StartInfo(string steam)
        {
            if (!String.Equals(Path.GetFileName(steam),"steam.exe",StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Steam must be running.");
            return new ProcessStartInfo(steam,"-applaunch 550 -novid +exec " + Name)
            {
                WorkingDirectory = Path.GetDirectoryName(steam), UseShellExecute = false
            };
        }
        internal Cleanup Remove()
        {
            try {
                if (Library.ConfigFolder(exe) != Path.GetDirectoryName(file)) return Cleanup.Changed;
                if ((File.GetAttributes(file) & FileAttributes.ReparsePoint) != 0) return Cleanup.Changed;
                using (var input = new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Delete | FileShare.Read))
                {
                    if (input.Length != expected.Length) return Cleanup.Changed;
                    foreach (byte b in expected) if (input.ReadByte() != b) return Cleanup.Changed;
                    File.Delete(file);
                    return Cleanup.Removed;
                }
            } catch (FileNotFoundException) { return Cleanup.Removed; }
              catch (IOException) { return Cleanup.Busy; }
              catch (UnauthorizedAccessException) { return Cleanup.Busy; }
        }
    }
}
