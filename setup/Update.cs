using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Windows.Forms;

[assembly: AssemblyTitle("Update Left 4 Dead Eight")]
[assembly: AssemblyProduct("Left 4 Dead Eight")]
[assembly: AssemblyVersion("1.3.0.0")]

namespace EightUpdate {
internal static class Update {
    internal const string Product="Left 4 Dead Eight";
    internal const string Host=Product+".exe";
    internal const string Guest=@"For players\Join Eight.exe";
    const string Server=@"server\srcds.exe";
    const string Game=@"server\left4dead2\";
    const string Plugins=Game+@"addons\sourcemod\plugins\";
    // The original USB launcher shipped without product or version metadata.
    const string UsbHost="48675E911A0D49E25A4C0B7D11D8E1A1684A7C82A352B254636C518670429FF3";
    static readonly Version Target=typeof(Update).Assembly.GetName().Version;

    static string Hash(Stream stream) {
        using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","");
    }
    static string Hash(string file) {
        using(var stream=File.OpenRead(file))return Hash(stream);
    }
    static void CheckDirectory(string folder) {
        foreach(var part in Parents(folder)) {
            var attr=File.GetAttributes(part);
            if((attr & (FileAttributes.Directory|FileAttributes.ReparsePoint))!=FileAttributes.Directory)
                throw new IOException("Choose the actual host folder. Linked folders are not supported.");
        }
    }
    static IEnumerable<string> Parents(string path) {
        var stack=new Stack<string>();
        for(string part=path;part!=null;part=Path.GetDirectoryName(part))stack.Push(part);
        return stack;
    }
    internal static string Folder(string input) {
        if(String.IsNullOrWhiteSpace(input) || input.Length<4 || !Char.IsLetter(input[0]) ||
            input[1]!=':' || input[2]!='\\' || input.IndexOf(':',2)>=0 ||
            input.Split('\\','/').Any(p=>p=="." || p==".." || p.EndsWith(" ") || p.EndsWith(".")))
            throw new IOException("Choose your existing host folder on a local drive.");
        string path=Path.GetFullPath(input).TrimEnd('\\');
        if(path.Length<4 || path.Length>90)throw new IOException("Choose the original host installation folder.");
        var drive=new DriveInfo(Path.GetPathRoot(path));
        if(drive.DriveType!=DriveType.Fixed || !String.Equals(drive.DriveFormat,"NTFS",StringComparison.OrdinalIgnoreCase))
            throw new IOException("Choose a host installed on a local NTFS drive.");
        CheckDirectory(path);
        return path;
    }
    static void Regular(string path) {
        CheckDirectory(Path.GetDirectoryName(path));
        if((File.GetAttributes(path)&(FileAttributes.Directory|FileAttributes.ReparsePoint))!=0 ||
            new FileInfo(path).Length==0) throw new IOException("Missing or linked file: "+Path.GetFileName(path));
    }
    static void CheckStopped(string path) {
        foreach(string name in new[]{Host,Guest,Server}) {
            string file=Path.Combine(path,name);
            foreach(var p in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(file)))using(p) {
                try {
                    if(!String.Equals(p.MainModule.FileName,file,StringComparison.OrdinalIgnoreCase))continue;
                } catch(InvalidOperationException) { if(p.HasExited)continue; }
                  catch(System.ComponentModel.Win32Exception) { /* Unable to confirm that it is safe to replace. */ }
                throw new IOException("Stop the server and close both launchers before updating.");
            }
        }
    }
    static void ValidateLauncher(string file,string filename,bool payload) {
        var v=FileVersionInfo.GetVersionInfo(file);
        if(!payload && filename==Host && v.FileVersion=="0.0.0.0" && Hash(file)==UsbHost)return;
        Version version;
        if(v.ProductName!=Product || v.OriginalFilename!=filename ||
            v.FileDescription!=(filename==Host?"Left 4 Dead Eight Host":"Join Eight") ||
            !Version.TryParse(v.FileVersion,out version) || version>Target || (payload && version!=Target))
            throw new IOException("Unrecognized or newer "+filename+". Check the installation or get the latest update.");
    }
    static bool HasGuest(string root) {
        string dir=Path.Combine(root,"For players");
        try { CheckDirectory(dir); }
        catch (DirectoryNotFoundException) {return false;}
        catch (FileNotFoundException) {return false;}
        try { Regular(Path.Combine(root,Guest)); return true; }
        catch(FileNotFoundException) {return false;}
    }
    internal static bool Validate(string path) {
        path=Folder(path);
        foreach(var file in new[]{Host,Server,Game+"steam.inf",Game+@"cfg\server.cfg",Plugins+"eight_session.smx",
            Plugins+"eight_director.smx",Plugins+"eight_cast.smx",Plugins+"eight_pairs.smx"})
            Regular(Path.Combine(path,file));
        if(!File.ReadAllLines(Path.Combine(path,Game+"steam.inf")).Contains("PatchVersion=2.2.4.3"))
            throw new IOException("This update requires the Left 4 Dead Eight server for game version 2.2.4.3.");
        ValidateLauncher(Path.Combine(path,Host),Host,false);
        bool guest=HasGuest(path);
        if(guest)ValidateLauncher(Path.Combine(path,Guest),Path.GetFileName(Guest),false);
        return guest;
    }

    sealed class Change {
        readonly string file,stage,backup,resource;
        string oldHash,newHash;
        bool created,replaced;
        internal Change(string path,string id,string name,string embedded) {
            file=Path.Combine(path,name);
            stage=file+"."+id+".new";
            backup=file+"."+id+".bak";
            resource=embedded;
        }
        internal bool Prepare() {
            oldHash=Hash(file);
            using(var source=typeof(Update).Assembly.GetManifestResourceStream(resource)) {
                if(source==null)throw new IOException("The update is incomplete. Download a fresh copy.");
                newHash=Hash(source);
                if(oldHash==newHash)return false;
                source.Position=0;
                using(var temp=new FileStream(stage,FileMode.CreateNew,FileAccess.Write,FileShare.None)) {
                    created=true;
                    source.CopyTo(temp); temp.Flush(true);
                }
            }
            Regular(stage);
            ValidateLauncher(stage,Path.GetFileName(file),true);
            if(Hash(stage)!=newHash)throw new IOException("The update could not be verified.");
            return true;
        }
        internal void Apply() {
            if(!created)return;
            Regular(file); Regular(stage);
            if(Hash(file)!=oldHash || Hash(stage)!=newHash || Directory.Exists(backup) || File.Exists(backup))
                throw new IOException("The files changed during the update. Check the folder and try again.");
            File.Replace(stage,file,backup);
            replaced=true; created=false;
            if(Hash(file)!=newHash || Hash(backup)!=oldHash)
                throw new IOException("The new file or its backup could not be verified.");
        }
        internal void Restore() {
            if(!replaced)return;
            Regular(file); Regular(backup);
            if(Hash(file)!=newHash || Hash(backup)!=oldHash)
                throw new IOException("Files changed while restoring. Preserve the backups.");
            File.Replace(backup,file,null);
            if(Hash(file)!=oldHash)throw new IOException("Check the restored launcher.");
        }
        internal void Clean() {
            if(!created)return;
            try { Regular(stage); File.Delete(stage); }
            catch(IOException) {} catch(UnauthorizedAccessException) {}
        }
    }
    internal static int Run(string input) {
        string path=Folder(input);
        CheckStopped(path);
        bool guest=Validate(path);
        string id=Guid.NewGuid().ToString("N");
        var changes=new List<Change>{new Change(path,id,Host,"host.exe")};
        if(guest)changes.Add(new Change(path,id,Guest,"guest.exe"));
        try {
            int total=changes.Count(c=>c.Prepare());
            CheckStopped(path);
            foreach(var change in changes)change.Apply();
            return total;
        } catch(Exception failure) {
            bool failed=false;
            for(int i=changes.Count-1;i>=0;i--)
                try { changes[i].Restore(); } catch(Exception) { failed=true; }
            if(failed)throw new IOException("Automatic recovery failed. Keep the .bak files beside the launchers. Backup ID "+id+".",failure);
            throw;
        } finally { foreach(var change in changes)change.Clean(); }
    }
}
internal sealed class UpdateForm : Form {
    static readonly Color Ink=Color.FromArgb(245,245,237), Muted=Color.FromArgb(182,197,194),
        Gold=Color.FromArgb(249,193,72), Tile=Color.FromArgb(40,49,50);
    readonly TextBox path;
    readonly Button browse,apply;
    readonly Label info;
    Label Line(string text,int y,int h,float size,Color color,bool bold=false) {
        var label=new Label{Text=text,TextAlign=ContentAlignment.MiddleLeft,UseMnemonic=false,ForeColor=color,
            Font=new Font("Segoe UI",size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel)};
        label.SetBounds(28,y,552,h);Controls.Add(label);return label;
    }
    Button Action(string text,int x,int y,int w,bool primary=false) {
        var b=new Button{Text=text,FlatStyle=FlatStyle.Flat,Cursor=Cursors.Hand,BackColor=primary?Gold:Tile,
            ForeColor=primary?BackColor:Ink,UseVisualStyleBackColor=false};
        b.FlatAppearance.BorderSize=0;b.SetBounds(x,y,w,40);Controls.Add(b);return b;
    }
    public UpdateForm() {
        Text="Left 4 Dead Eight    /    Update";
        Font=new Font("Segoe UI",15,FontStyle.Regular,GraphicsUnit.Pixel);
        StartPosition=FormStartPosition.CenterScreen;FormBorderStyle=FormBorderStyle.FixedSingle;
        MaximizeBox=false;AutoScaleMode=AutoScaleMode.None;ClientSize=new Size(608,386);
        BackColor=Color.FromArgb(20,26,27);ForeColor=Ink;
        Line("LEFT 4 DEAD EIGHT     /     HOST UPDATE",16,30,14,Gold,true);
        Line("Play together on your home network",48,44,25,Ink,true);
        Line("Version 1.3 updates your launchers and saves a backup of each changed file. Your server and settings stay in place.",94,54,15,Muted);
        Line("EXISTING HOST FOLDER",157,27,14,Ink,true);
        path=new TextBox{ReadOnly=true,BackColor=Tile,ForeColor=Ink,BorderStyle=BorderStyle.FixedSingle,AutoSize=false};
        path.SetBounds(28,194,427,32);Controls.Add(path);
        browse=Action("Browse…",469,189,111);
        info=Line("",237,63,15,Muted);
        Action("Close",28,318,130).Click+=delegate{Close();};
        apply=Action("Update",392,318,188,true);
        apply.Click+=delegate {
            try {
                int count=EightUpdate.Update.Run(path.Text);
                browse.Enabled=apply.Enabled=false;
                info.Text=count==0?"Your launchers are already up to date.":
                    "Update complete. Open Left 4 Dead Eight as usual. Give each guest the new Join Eight app.";
            } catch(Exception ex) {
                MessageBox.Show(this,ex.Message,Text,MessageBoxButtons.OK,MessageBoxIcon.Warning);
            }
        };
        browse.Click+=delegate {
            using(var dlg=new FolderBrowserDialog{Description="Select the folder containing Left 4 Dead Eight.exe and server",ShowNewFolderButton=false})
                if(dlg.ShowDialog(this)==DialogResult.OK)SelectFolder(dlg.SelectedPath);
        };
        SelectFolder(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),EightUpdate.Update.Product));
    }
    void SelectFolder(string folder) {
        path.Text=folder;apply.Enabled=false;
        try {
            bool guest=EightUpdate.Update.Validate(folder);
            info.Text=guest?"Host and Join Eight found. Stop the server and close both launchers, then click Update.":
                "Host found. Stop the server and close the launcher. Guests need their own copy of the new Join Eight.";
            apply.Enabled=true;
        } catch(Exception e) {
            info.Text=(e is FileNotFoundException || e is DirectoryNotFoundException)
                ?"Choose Browse and select the folder containing Left 4 Dead Eight.exe and the server folder.":e.Message;
        }
    }
    [STAThread] static void Main() {
        Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
        using(var form=new UpdateForm())Application.Run(form);
    }
}
}
