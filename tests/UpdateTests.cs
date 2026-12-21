using System;
using System.IO;
using System.Linq;
using System.Text;

namespace EightUpdate {
internal static class UpdateTests {
    static int checks;
    static void Check(bool result,string reason) {
        if(!result)throw new Exception(reason);
        ++checks;
    }
    static void Reject(Action action,string reason) {
        try { action(); }
        catch(IOException) {++checks;return;}
        catch(UnauthorizedAccessException) {++checks;return;}
        throw new Exception(reason);
    }
    static byte[] Read(string name) {
        using(var stream=typeof(UpdateTests).Assembly.GetManifestResourceStream(name))
        using(var output=new MemoryStream()) { stream.CopyTo(output);return output.ToArray(); }
    }
    static void Main() {
        // Simulate prior builds by appending a marker to copies. No launcher or server is started.
        string parent=AppDomain.CurrentDomain.BaseDirectory;
        string root=Path.Combine(parent,"u-"+Guid.NewGuid().ToString("N").Substring(0,10));
        if(Directory.Exists(root))throw new Exception("Fixture folder is busy.");
        Directory.CreateDirectory(root);
        var host=Path.Combine(root,Update.Host);
        var guest=Path.Combine(root,Update.Guest);
        byte[] currentH=Read("host.exe"), currentG=Read("guest.exe");
        byte[] oldH=currentH.Concat(new byte[]{1,2,3}).ToArray(),oldG=currentG.Concat(new byte[]{4,5,6}).ToArray();
        try {
            Reject(()=>Update.Folder(@"\\example.invalid\share\game"),"remote folder");
            Reject(()=>Update.Folder(root+@"\..\other"),"unsafe path component");
            Reject(()=>Update.Folder(root+":stream"),"alternate stream");
            Reject(()=>Update.Run(root),"missing installation");
            var game=Path.Combine(root,@"server\left4dead2");
            Directory.CreateDirectory(Path.Combine(game,"cfg"));
            string plugins=Directory.CreateDirectory(Path.Combine(game,@"addons\sourcemod\plugins")).FullName;
            foreach(string plugin in new[]{"eight_cast","eight_director","eight_pairs","eight_session"})
                File.WriteAllText(Path.Combine(plugins,plugin+".smx"),"fixture");
            File.WriteAllText(Path.Combine(root,@"server\srcds.exe"),"fixture");
            var cfg=Path.Combine(game,@"cfg\server.cfg");
            File.WriteAllText(cfg,"custom settings");
            var patch=Path.Combine(game,"steam.inf");
            File.WriteAllText(patch,"PatchVersion=2.2.4.4");
            File.WriteAllBytes(host,oldH);
            Reject(()=>Update.Run(root),"server patch");
            File.WriteAllText(patch,"PatchVersion=2.2.4.3");
            Check(!Update.Validate(root),"missing guest is supported");
            File.WriteAllBytes(host,oldG);
            Reject(()=>Update.Run(root),"guest disguised as host");
            File.WriteAllBytes(host,oldH);
            Directory.CreateDirectory(Path.GetDirectoryName(guest));
            File.WriteAllBytes(guest,oldH);
            Reject(()=>Update.Run(root),"host disguised as guest");
            File.WriteAllBytes(guest,oldG);
            Check(Update.Validate(root),"two launchers detected");
            using(File.Open(guest,FileMode.Open,FileAccess.Read,FileShare.Read))
                Reject(()=>Update.Run(root),"locked guest must stop the update");
            Check(File.ReadAllBytes(host).SequenceEqual(oldH),"host restored");
            Check(File.ReadAllBytes(guest).SequenceEqual(oldG),"guest unchanged");
            Check(!Directory.EnumerateFiles(root,"*.new",SearchOption.AllDirectories).Any(),"no staging files left");
            Check(Update.Run(root)==2,"updated host and guest");
            Check(File.ReadAllBytes(host).SequenceEqual(currentH),"host bytes");
            Check(File.ReadAllBytes(guest).SequenceEqual(currentG),"guest bytes");
            Check(Directory.GetFiles(root,"*.bak",SearchOption.AllDirectories).Length==2,"backup count");
            Check(File.ReadAllBytes(Directory.GetFiles(root,"*.bak").Single()).SequenceEqual(oldH),"original host saved");
            Check(File.ReadAllBytes(Directory.GetFiles(Path.GetDirectoryName(guest),"*.bak").Single()).SequenceEqual(oldG),"original guest saved");
            Check(Update.Run(root)==0,"second run makes no changes");
            Check(File.ReadAllText(cfg)=="custom settings","server config kept");
            File.Delete(guest);
            File.WriteAllBytes(host,oldH);
            Check(Update.Run(root)==1 && !File.Exists(guest),"host-only update");
            Console.WriteLine("PASS "+checks+" offline update checks, including locked-file recovery.");
        } finally {
            if(Path.GetDirectoryName(root)==parent.TrimEnd('\\') && Path.GetFileName(root).StartsWith("u-") &&
                (File.GetAttributes(root)&FileAttributes.ReparsePoint)==0)Directory.Delete(root,true);
        }
    }
}
}
