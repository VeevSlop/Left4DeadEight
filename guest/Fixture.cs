// Only the non-UI file is compiled into this test. No clipboard, registry, game or Steam calls.
using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Linq;

namespace JoinEight
{
    internal static class Fixture
    {
        static int checks;
        static void Check(bool ok,string label)
        {
            if(!ok) throw new Exception("Failed "+label);
            checks++;
        }
        const string Key = "0123456789ABCDEF01234567";
        static string Line(string ip) {return "setinfo eightkey "+Key+"; connect "+ip+":27185";}
        public static void Main()
        {
            string raw=Line("192.168.13.18");
            foreach (string ip in new[]{"10.23.120.1","192.168.0.23","172.16.1.1","172.31.255.8","100.64.10.2","100.127.251.1"})
            {
                var valid=Invite.Parse(Line(ip));
                Check(valid!=null && valid.Endpoint==ip+":27185","private IPv4");
                Check(valid.ConsoleLine()==Line(ip),"canonical command");
                Check(!valid.ToString().Contains(Key),"redacted");
            }
            foreach (string ip in new[]{"127.0.0.1","0.0.0.0","100.128.1.2","100.63.255.2","172.32.0.1","172.15.1.1",
                "192.169.5.2","8.8.8.8","224.1.0.1","255.255.255.255","192.168.0.256","192.168.0.000","10.030.1.1",
                "10.1","10.1.1.1:80","10.1.1.-1","10.1.1.１","10.1.1.1; exec malicious","::1","host.local","file:///config"})
                Check(Invite.Parse(Line(ip))==null,"rejected IP");
            foreach (string s in new string[]{null,"",raw.Replace("27185","27015")," "+raw,raw+" ",raw+"\r\n",raw+"\n",raw+"\0",
                raw.Replace(Key,Key.ToLowerInvariant()),raw.Replace(Key,Key+"A"),raw.Replace(Key,Key.Substring(1)),
                raw.Replace("eightkey","other"),raw.Replace("setinfo","exec"),raw+"; quit",raw.Replace(";",";\nexec abc;"),
                raw.Replace(";", ";;"),raw.Replace(" ", "\t"),new string('x',50000)})
                Check(Invite.Parse(s)==null,"rejected malformed command");
            var invite=Invite.Parse(raw);
            string root=Directory.CreateDirectory(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"fixture-"+Guid.NewGuid().ToString("N"))).FullName;
            // Dummy files here are plain text. Nothing is ever started.
            string fakeSteam=Path.Combine(root,"Steam","steam.exe");
            string library=Path.Combine(root,"Steam library");
            string apps=Path.Combine(library,"steamapps");
            string dir=Path.Combine(apps,"common","Left 4 Dead 2");
            string exe=Path.Combine(dir,"left4dead2.exe");
            string cfg=Directory.CreateDirectory(Path.Combine(dir,"left4dead2","cfg")).FullName;
            string vdf=Path.Combine(Directory.CreateDirectory(Path.Combine(root,"Steam","steamapps")).FullName,"libraryfolders.vdf");
            File.WriteAllText(vdf,"\"libraryfolders\" { \"1\" { \"path\" \""+library.Replace(@"\",@"\\")+"\" } }");
            File.WriteAllText(Path.Combine(apps,"appmanifest_550.acf"),"\"installdir\" \"Left 4 Dead 2\"");
            File.WriteAllText(exe,"dummy");
            File.WriteAllText(Path.Combine(dir,"left4dead2","gameinfo.txt"),"fixture");
            string meta=Path.Combine(dir,"left4dead2","steam.inf");
            File.WriteAllText(meta,"appID=551\r\n");
            Check(Library.Find(fakeSteam)==null,"wrong app");
            File.WriteAllText(meta,"ProductName=left4dead2\r\nappID=550\r\n");
            Check(Library.Find(fakeSteam)==exe,"fixture discovery");
            Check(Library.ConfigFolder(exe)==cfg,"cfg detection");
            Check(Library.ConfigFolder(fakeSteam)==null,"wrong executable");
            File.WriteAllText(Path.Combine(cfg,"autoexec.cfg"),"fixture remains");
            var a=Ticket.Create(exe,invite);
            var b=Ticket.Create(exe,invite);
            Check(a.Name!=b.Name,"unique");
            Check(Regex.IsMatch(a.Name,@"\Aeightjoin_[a-f0-9]{32}\.cfg\z"),"safe filename");
            string file=Path.Combine(cfg,a.Name);
            Check(File.ReadAllText(file)=="setinfo eightkey "+Key+"\r\nconnect 192.168.13.18:27185\r\n","reconstructed config");
            var start=a.StartInfo(fakeSteam);
            Check(!start.UseShellExecute && start.FileName==fakeSteam,"no shell");
            Check(start.Arguments=="-applaunch 550 -novid +exec "+a.Name,"only expected arguments");
            Check(!start.Arguments.Contains(Key) && !start.Arguments.Contains(invite.Endpoint),"no private fields");
            using (File.Open(file,FileMode.Open,FileAccess.Read,FileShare.None))
                Check(a.Remove()==Cleanup.Busy,"locked file");
            Check(a.Remove()==Cleanup.Removed && !File.Exists(file),"removed expected file");
            Check(a.Remove()==Cleanup.Removed,"already removed");
            string other=Path.Combine(cfg,b.Name);
            File.WriteAllText(other,File.ReadAllText(other).Replace("192.168.13.18","192.168.13.11"),new UTF8Encoding(false));
            Check(b.Remove()==Cleanup.Changed && File.ReadAllText(other).Contains("192.168.13.11"),"changed file preserved");
            Check(File.ReadAllText(Path.Combine(cfg,"autoexec.cfg"))=="fixture remains","config preserved");
            // The entire fixture and all of its inputs belong to this test run.
            string expectedBase=Path.GetFullPath(AppDomain.CurrentDomain.BaseDirectory).TrimEnd(Path.DirectorySeparatorChar);
            if(!String.Equals(Path.GetDirectoryName(root),expectedBase,StringComparison.OrdinalIgnoreCase) ||
                !Regex.IsMatch(Path.GetFileName(root),@"\Afixture-[a-f0-9]{32}\z")) throw new Exception("Invalid fixture directory");
            Directory.Delete(root,true);
            Console.WriteLine("PASS "+checks+" fixture checks. No Steam client, clipboard, or real game files accessed.");
        }
    }
}
