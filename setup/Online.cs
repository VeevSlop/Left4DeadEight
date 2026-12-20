using System;
using System.IO;
using System.IO.Compression;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace EightSetup {
static partial class Install {
    const string App="222860";
    const string Version="2.2.4.3";
    internal static readonly string[] Plugins={
        "left4dhooks","l4d_CreateSurvivorBot","l4dmultislots",
        "eight_cast","eight_session","eight_pairs","eight_director"
    };
    // Independently pinned release archives. Never run an unverified bootstrap.
    static readonly string[][] Archives={
        new[]{"SteamCMD","https://steamcdn-a.akamaihd.net/client/installer/steamcmd.zip","7669B170DEE42DB8EE2273775ED7DFB2D173BDBA1B849F70D2C7B379290BCE13"},
        new[]{"Metamod","https://mms.alliedmods.net/mmsdrop/1.12/mmsource-1.12.0-git1231-windows.zip","9EA0DF1022E49AF680A0ABFD037F91FFC331F6BDA113E161D2C460E3A76FCE32"},
        new[]{"SourceMod","https://sm.alliedmods.net/smdrop/1.12/sourcemod-1.12.0-git7265-windows.zip","63DBF5DA2557C10B3986791FD29E5B95E9282777837769EF29378BB0E1FC7784"},
        new[]{"L4DToolZ","https://github.com/lakwsh/l4dtoolz/releases/download/2.5.1/l4dtoolz-2.5.1-main.zip","86C5461A69FD756B8C90D48553A7111A3D7814012AA0BD3C510AAE5591FB1049"}
    };
    static string Download(string folder,int index,CancellationToken cancel){
        string[] item=Archives[index];
        string file=Path.Combine(folder,item[0]+".zip");
        var req=(HttpWebRequest)WebRequest.Create(item[1]);
        req.Timeout=60000;req.ReadWriteTimeout=60000;req.UserAgent="Left4DeadEight-Setup/1.2";
        try{
            using(cancel.Register(req.Abort))
            using(var response=req.GetResponse())
            using(var stream=response.GetResponseStream())
            using(var output=new FileStream(file,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                if(response.ResponseUri.Scheme!="https")throw new IOException("The download must use HTTPS.");
                byte[] b=new byte[131072];int n;
                while((n=stream.Read(b,0,b.Length))>0){
                    cancel.ThrowIfCancellationRequested();
                    output.Write(b,0,n);
                    if(output.Length>134217728)throw new IOException("Unexpected download size.");
                }
            }
        }catch(WebException ex){
            cancel.ThrowIfCancellationRequested();
            throw new IOException("Could not download "+item[0]+". Check your connection and retry. "+ex.Message,ex);
        }
        using(var sha=SHA256.Create())
        using(var s=File.OpenRead(file)){
            if(BitConverter.ToString(sha.ComputeHash(s)).Replace("-","")!=item[2])
                throw new InvalidDataException(item[0]+" did not match the expected SHA-256. Check the project's Releases page for an update.");
        }
        return file;
    }
    static void Expand(Stream data,string target,string package){
        string root=Path.GetFullPath(target).TrimEnd('\\')+"\\";
        using(var zip=new ZipArchive(data,ZipArchiveMode.Read)){
            foreach(var e in zip.Entries){
                string n=e.FullName.Replace('\\','/');
                if(n.EndsWith("/"))continue;
                if(package=="SteamCMD" && n!="steamcmd.exe")continue;
                if(package=="L4DToolZ" && n!="l4dtoolz.dll" && n!="l4dtoolz.vdf")continue;
                if(package=="SourceMod" && (n.EndsWith("/nextmap.smx") || n.Contains("/plugins/disabled/")))continue;
                if(package=="Metamod" && n=="addons/metamod_x64.vdf")continue;
                string file=Path.GetFullPath(Path.Combine(root,n));
                if(!file.StartsWith(root,StringComparison.OrdinalIgnoreCase) || n.Contains(":") || n.Split('/').Any(s=>s==".."||s=="."||s==""))
                    throw new InvalidDataException("Invalid path in "+package);
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                using(var src=e.Open())
                using(var output=new FileStream(file,FileMode.CreateNew,FileAccess.Write,FileShare.None)) src.CopyTo(output);
            }
        }
    }
    static int Execute(string exe,string args,string where,Action<string> line,CancellationToken cancel){
        var options=new ProcessStartInfo(exe,args){WorkingDirectory=where,UseShellExecute=false,
            CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};
        using(var p=new Process{StartInfo=options}){
            var clock=Stopwatch.StartNew();
            long lastOutput=0;
            DataReceivedEventHandler read=(sender,e)=>{
                if(e.Data==null)return;
                Interlocked.Exchange(ref lastOutput,clock.ElapsedMilliseconds);
                line(e.Data);
            };
            p.OutputDataReceived+=read;p.ErrorDataReceived+=read;
            cancel.ThrowIfCancellationRequested();
            if(!p.Start())throw new IOException("Could not start "+Path.GetFileName(exe));
            p.BeginOutputReadLine();p.BeginErrorReadLine();
            while(!p.WaitForExit(1000)){
                if(!cancel.IsCancellationRequested && clock.ElapsedMilliseconds-Interlocked.Read(ref lastOutput)<600000)continue;
                // Only stop the process this setup instance started in its private staging folder.
                try{p.Kill();}catch(InvalidOperationException){}
                p.WaitForExit(5000);
                cancel.ThrowIfCancellationRequested();
                throw new IOException(Path.GetFileName(exe)+" stopped responding for ten minutes. Check your connection and retry.");
            }
            p.WaitForExit();
            cancel.ThrowIfCancellationRequested();
            return p.ExitCode;
        }
    }
    static void GetServer(string tools,string server,Action<int,string> report,CancellationToken cancel){
        string steam=Path.Combine(tools,"steamcmd.exe");
        string args="+force_install_dir \""+server+"\" +login anonymous +app_update "+App+" validate +quit";
        // Let the bootstrap update itself before starting the server download.
        report(130,"Preparing SteamCMD");
        Execute(steam,"+quit",tools,delegate(string unused){},cancel);
        report(150,"Steam is preparing the dedicated server");
        // On a new system the self-updater may return before it runs app_update.
        for(int attempt=0;attempt<2;attempt++){
            int confirmed=0;
            int code=Execute(steam,args,tools,line=>{
                if(line.IndexOf("Success! App '"+App+"'",StringComparison.OrdinalIgnoreCase)>=0)
                    Interlocked.Exchange(ref confirmed,1);
                var m=Regex.Match(line,@"progress:\s*(\d+)");
                int pct;
                if(m.Success && Int32.TryParse(m.Groups[1].Value,out pct))
                    report(150+Math.Min(100,pct)*7,"Steam is downloading and checking files");
            },cancel);
            cancel.ThrowIfCancellationRequested();
            if(code==0 && confirmed==1 && File.Exists(Path.Combine(server,"srcds.exe")))return;
            if(attempt==0)report(150,"Checking the server with SteamCMD again");
        }
        throw new IOException("SteamCMD could not complete the dedicated server download. Check disk space and internet access, then retry.");
    }
    static void BuildPlugins(string game,Action<int,string> report,CancellationToken cancel){
        string sm=Path.Combine(game,@"addons\sourcemod");
        string src=Path.Combine(sm,"scripting");
        for(int k=0;k<Plugins.Length;k++){
            string name=Plugins[k];
            report(880+k*15,"Building "+name);
            var log=new StringBuilder();
            int rc=Execute(Path.Combine(src,"spcomp64.exe"),"-iinclude -o..\\plugins\\"+name+".smx "+name+".sp",
                src,s=>{lock(log){if(log.Length<750)log.AppendLine(s);}},cancel);
            if(rc!=0 || !File.Exists(Path.Combine(sm,"plugins",name+".smx")))
                throw new IOException("Could not build "+name+".\n"+log);
        }
    }
    internal static void Provision(string stage,Action<int,string> report,CancellationToken cancel){
        string tools=Path.Combine(stage,"downloads");
        string install=Path.Combine(stage,"host");
        string server=Path.Combine(install,"server");
        string game=Path.Combine(server,"left4dead2");
        Directory.CreateDirectory(server);
        Directory.CreateDirectory(tools);
        string[] files=new string[Archives.Length];
        ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
        for(int i=0;i<files.Length;i++){
            cancel.ThrowIfCancellationRequested();
            report(10+i*35,"Downloading and verifying "+Archives[i][0]);
            files[i]=Download(tools,i,cancel);
        }
        using(var s=File.OpenRead(files[0]))Expand(s,tools,"SteamCMD");
        GetServer(tools,server,report,cancel);
        if(!File.ReadAllLines(Path.Combine(game,"steam.inf")).Contains("PatchVersion="+Version))
            throw new IOException("This installer supports Left 4 Dead 2 "+Version+". Check Releases for a compatible build.");
        for(int i=1;i<files.Length;i++){
            cancel.ThrowIfCancellationRequested();report(850+i*6,"Installing "+Archives[i][0]);
            using(var s=File.OpenRead(files[i]))Expand(s,i==3?Path.Combine(game,"addons"):game,Archives[i][0]);
        }
        // Keep the tested gamedata with the pinned engine and SourceMod versions.
        string cfg=Path.Combine(game,@"addons\sourcemod\configs\core.cfg");
        string core=File.ReadAllText(cfg);
        string update="\"DisableAutoUpdate\"\\s+\"no\"";
        if(!Regex.IsMatch(core,update))throw new InvalidDataException("Unexpected SourceMod settings.");
        File.WriteAllText(cfg,Regex.Replace(core,update,"\"DisableAutoUpdate\" \"yes\""),new UTF8Encoding(false));
        using(var s=typeof(Install).Assembly.GetManifestResourceStream("host.zip")){
            if(s==null)throw new IOException("Installer payload missing.");
            Expand(s,install,"Eight");
        }
        foreach(string d in new[]{"logs","data\\sqlite","plugins\\disabled"})
            Directory.CreateDirectory(Path.Combine(game,@"addons\sourcemod",d));
        BuildPlugins(game,report,cancel);
        foreach(var f in new[]{@"addons\metamod.vdf",@"addons\metamod\bin\server.dll",@"addons\metamod\bin\metamod.2.l4d2.dll",
            @"addons\metamod\sourcemod.vdf",@"addons\l4dtoolz.dll",@"addons\l4dtoolz.vdf",@"cfg\server.cfg",
            @"cfg\sourcemod\l4dmultislots.cfg",@"addons\sourcemod\data\left4dhooks.l4d2.cfg",@"addons\sourcemod\gamedata\lux_library.txt"})
            if(!File.Exists(Path.Combine(game,f)))throw new IOException("Missing component "+f);
        if(!File.Exists(Path.Combine(install,Product+".exe")))throw new IOException("Missing host program.");
    }
    internal static void Run(string requested,Action<int,string> report,CancellationToken cancel){
        string path=PathFor(requested);
        if(new DriveInfo(Path.GetPathRoot(path)).AvailableFreeSpace<12000000000L)
            throw new IOException("Allow at least 12 GB of free space on the destination drive.");
        string parent=Path.GetDirectoryName(path);
        string stage=Path.Combine(parent,".eight-"+Guid.NewGuid().ToString("N").Substring(0,12));
        if(Directory.Exists(stage))throw new IOException("Temporary folder is busy. Try again.");
        Directory.CreateDirectory(stage);
        try {
            Provision(stage,report,cancel);
            cancel.ThrowIfCancellationRequested();
            Directory.Move(Path.Combine(stage,"host"),path);
            report(1000,"Installation verified");
        } finally {
            if(Path.GetDirectoryName(stage)==parent && Path.GetFileName(stage).StartsWith(".eight-") && Directory.Exists(stage)){
                try{Directory.Delete(stage,true);}catch(IOException){}catch(UnauthorizedAccessException){}
            }
        }
    }
}
}
