using System;
using System.Collections.Generic;
using System.Drawing;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32;
using System.Threading;

namespace Left4DeadEight {
internal static class Match {
    internal static readonly string[] Maps = {
        "c1m1_hotel","c8m1_apartment","c2m1_highway","c3m1_plankcountry","c4m1_milltown_a",
        "c5m1_waterfront","c6m1_riverbank","c7m1_docks","c9m1_alleys","c10m1_caves",
        "c11m1_greenhouse","c12m1_hilltop","c13m1_alpinecreek","c14m1_junkyard" };
    internal static readonly string[] Names = {
        "Dead Center","No Mercy","Dark Carnival","Swamp Fever","Hard Rain","The Parish","The Passing",
        "The Sacrifice","Crash Course","Death Toll","Dead Air","Blood Harvest","Cold Stream","The Last Stand" };
    internal static readonly string[] Difficulty = {"Easy","Normal","Hard","Impossible"};
    internal const int Port=27185;
    #if TEST
    internal static readonly string Root = Environment.CurrentDirectory;
#else
    internal static readonly string Root = AppDomain.CurrentDomain.BaseDirectory;
#endif
    internal static readonly string Server = Path.Combine(Root,"server");
    internal static readonly string Game = Path.Combine(Server,"left4dead2");
    internal static readonly string SM = Path.Combine(Game,@"addons\sourcemod");
    static string Data(string file) {return Path.Combine(SM,"data","eight."+file);}
    internal static string GroupCode() {
        byte[] b=new byte[12];
        using(var r=RandomNumberGenerator.Create()) r.GetBytes(b);
        return BitConverter.ToString(b).Replace("-","");
    }
    internal static bool Private(IPAddress address) {
        if (address.AddressFamily!=AddressFamily.InterNetwork) return false;
        byte[] b=address.GetAddressBytes();
        return address.Equals(IPAddress.Loopback) || b[0]==10 || b[0]==192 && b[1]==168 ||
               b[0]==172 && b[1]>=16 && b[1]<32 || b[0]==100 && b[1]>=64 && b[1]<=127;
    }
    internal static string[] Addresses() {
        var list=new List<string>{"127.0.0.1"};
        foreach(var n in NetworkInterface.GetAllNetworkInterfaces()) {
            if(n.OperationalStatus!=OperationalStatus.Up) continue;
            foreach(var a in n.GetIPProperties().UnicastAddresses)
                if(Private(a.Address) && !list.Contains(a.Address.ToString())) list.Add(a.Address.ToString());
        }
        return list.ToArray();
    }
    internal static string Address(string route) {
        if(route!="127.0.0.1") return route;
        // This Source build receives loopback traffic but drops the return path.
        string ip=Addresses().Skip(1).OrderBy(a=>a.StartsWith("192.168.")?0:1).FirstOrDefault();
        if(ip==null) throw new IOException("Connect to a private network before starting the game.");
        return ip;
    }
    internal static string Settings(bool bosses,bool specials,int step) {
        if(step<0 || step>30) throw new ArgumentException("Set the common infected increase from 0 to 30.");
        return (bosses?"1 ":"0 ")+(specials?"1 ":"0 ")+step;
    }
    internal static void WriteControls(bool bosses,bool specials,int step) {
        Write(Data("control"), Settings(bosses,specials,step)+"\n");
    }
    static void Write(string file,string value) {
        string tmp=file+".new";
        File.WriteAllText(tmp,value,Encoding.ASCII);
        if(File.Exists(file)) File.Replace(tmp,file,null); else File.Move(tmp,file);
    }
    internal static string Read() {
        try {
            string f=Data("status");
            if(!File.Exists(f) || DateTime.UtcNow-File.GetLastWriteTimeUtc(f)>TimeSpan.FromSeconds(6)) return "";
            return File.ReadAllText(f).Trim();
        } catch(IOException) {return "";}
    }
    internal static void Validate() {
        foreach(string f in new []{"srcds.exe",@"left4dead2\addons\metamod.vdf",@"left4dead2\addons\l4dtoolz.dll",
            @"left4dead2\addons\l4dtoolz.vdf",@"left4dead2\cfg\server.cfg",@"left4dead2\cfg\sourcemod\l4dmultislots.cfg"})
            if(!File.Exists(Path.Combine(Server,f))) throw new FileNotFoundException("Missing server component "+f+". Keep the host app beside its server folder.");
        foreach(string f in new[]{@"metamod\sourcemod.vdf",@"metamod\bin\server.dll",@"metamod\bin\metamod.2.l4d2.dll",
             @"sourcemod\bin\sourcemod_mm.dll",@"sourcemod\bin\sourcemod.2.l4d2.dll",@"sourcemod\data\left4dhooks.l4d2.cfg",
             @"sourcemod\gamedata\left4dhooks.l4d2.txt",@"sourcemod\gamedata\lux_library.txt",
             @"sourcemod\gamedata\l4d_CreateSurvivorBot.txt",@"sourcemod\translations\l4dmultislots.phrases.txt"})
            if(!File.Exists(Path.Combine(Game,"addons",f))) throw new FileNotFoundException("Missing host file "+f+". Run the installer again in a new folder.");
        string plugins=Path.Combine(SM,"plugins");
        foreach(string mod in new[]{"eight_director","eight_session","eight_cast","eight_pairs","l4dmultislots","left4dhooks","l4d_CreateSurvivorBot"})
            if(!File.Exists(Path.Combine(plugins,mod+".smx"))) throw new FileNotFoundException("Missing server plugin "+mod);
        foreach(string mod in new[]{"eight_rehearsal","eight_director_test","eight_pairs_test"})
            if(File.Exists(Path.Combine(plugins,mod+".smx"))) throw new Exception("A developer test is staged. Finish it first.");
        if(!File.ReadAllLines(Path.Combine(Game,"steam.inf")).Contains("PatchVersion=2.2.4.3"))
            throw new Exception("Verify plugin compatibility with the updated server first.");
    }
    internal static Process Start(string ip,string code,int campaign,int difficulty,bool bosses,bool specials,int step,bool play=false) {
        Validate();
        if(!Addresses().Contains(ip) || !System.Text.RegularExpressions.Regex.IsMatch(code,@"\A[A-F0-9]{24}\z"))
            throw new ArgumentException("Select an active local address and start a fresh session.");
        if(Process.GetProcessesByName("srcds").Any(p=> {
            try {return String.Equals(p.MainModule.FileName,Path.Combine(Server,"srcds.exe"),StringComparison.OrdinalIgnoreCase);}
            catch {return true;} })) throw new Exception("The dedicated server is already running.");
        bool solo=ip=="127.0.0.1";
        string bind=Address(ip);
        if(IPGlobalProperties.GetIPGlobalProperties().GetActiveUdpListeners().Any(a=>a.Port==Port && (a.Address.Equals(IPAddress.Any) || a.Address.ToString()==bind)))
            throw new IOException("UDP port "+Port+" is already in use.");
        string flags="-console -game left4dead2 -ip "+bind+" -port "+Port+" -strictportbind -norestart -condebug -nohltv "+
                     (solo?"-eightsolo +sv_lan 1":"-nomaster +sv_lan 0")+" +sv_setmax 31 +map "+Maps[campaign];
#if TEST
        flags+=" -eightdiag";
#endif
        if(play) {
            // The host plays on the same machine as the server. Never put
            // guest invite codes on the Steam command line.
            if(!solo) flags+=" -eighthost";
            Play(bind);
        }
        Write(Path.Combine(Game,@"cfg\eight_settings.cfg"),"sm_eight_bosses "+(bosses?1:0)+"\nsm_eight_specials "+(specials?1:0)+"\nsm_eight_step "+step+"\nz_difficulty "+Difficulty[difficulty]+"\n");
        File.Delete(Data("stop"));
        File.Delete(Data("status"));
        WriteControls(bosses,specials,step);
        if(ip=="127.0.0.1") File.Delete(Data("invite"));
        else Write(Data("invite"),code+"\n");
        try {
            return Process.Start(new ProcessStartInfo(Path.Combine(Server,"srcds.exe"),flags) {
                WorkingDirectory=Server, WindowStyle=ProcessWindowStyle.Hidden, UseShellExecute=true
            });
        } catch {Clear(); throw;}
    }
    internal static void Clear(){
        File.Delete(Data("invite"));File.Delete(Data("stop"));File.Delete(Data("status"));File.Delete(Data("control"));
    }
    internal static void Stop(){Write(Data("stop"),"stop\n");}
    internal static string Command(string ip,string code){return (ip=="127.0.0.1"?"":"setinfo eightkey "+code+"; ")+"connect "+Address(ip)+":"+Port;}
    internal static void JoinLocal() {
        Process.Start("steam://connect/"+Address("127.0.0.1")+":"+Port);
    }
    internal static void Play(string bind) {
        if(Process.GetProcessesByName("left4dead2").Length!=0) throw new Exception("Close Left 4 Dead 2 first. Then click Host and play to start with friends.");
        string steam=Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam","SteamExe",null) as string;
        if(String.IsNullOrEmpty(steam) || !File.Exists(steam) || Process.GetProcessesByName("steam").Length==0)
            throw new Exception("Open Steam first.");
        string args="-applaunch 550 -novid +clientport 27006 +connect "+bind+":"+Port;
        Process.Start(steam,args);
        // Windows Steam tracks srcds under app 550 too. Wait for the official
        // client before starting the server so the launcher can start both.
        for(int i=0;i<180;i++){
            if(Process.GetProcessesByName("left4dead2").Length>0) return;
            Thread.Sleep(250);
        }
        throw new Exception("Steam did not start the game. Open the game first, then choose Server only and Copy invite.");
    }
}
}