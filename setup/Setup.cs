using System;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Diagnostics;
using System.Linq;
using System.Collections.Generic;
using System.Text;
using System.Drawing;
using System.Windows.Forms;
using System.Threading;
using System.Threading.Tasks;
using System.Reflection;
[assembly: AssemblyTitle("Left 4 Dead Eight • Host Setup")]
[assembly: AssemblyProduct("Left 4 Dead Eight")]
[assembly: AssemblyVersion("1.2.0.0")]
namespace EightSetup {
static partial class Install {
    internal const string Product="Left 4 Dead Eight";
    internal static string Media {get {return AppDomain.CurrentDomain.BaseDirectory;}}
    internal static string PathFor(string input) {
        if(String.IsNullOrWhiteSpace(input)||!Path.IsPathRooted(input))throw new IOException("Choose an absolute local folder.");
        string path=Path.GetFullPath(input.Trim()).TrimEnd('\\');
        if(path.Length<4 || path.StartsWith(@"\\") || path.Length>90 || path.IndexOfAny(new[]{'\"','\r','\n'})>=0)
            throw new IOException("Use a short local folder of up to 90 characters.");
        if(Directory.Exists(path)||File.Exists(path))throw new IOException("That folder already exists. Choose a new folder to keep the other copy intact.");
        var drive=new DriveInfo(Path.GetPathRoot(path));
        if(drive.DriveType!=DriveType.Fixed || !String.Equals(drive.DriveFormat,"NTFS",StringComparison.OrdinalIgnoreCase))
            throw new IOException("Choose a new folder on a local NTFS drive.");
        if(path.StartsWith(Media,StringComparison.OrdinalIgnoreCase))throw new IOException("Choose a location outside the setup folder.");
        return path;
    }
    internal static string MakeShortcut(string path){
        string desk=Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        string file=Path.Combine(desk,Product+".lnk");
        for(int i=2;File.Exists(file);i++)file=Path.Combine(desk,Product+" ("+i+").lnk");
        dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
        dynamic link=shell.CreateShortcut(file);
        link.TargetPath=Path.Combine(path,Product+".exe");link.WorkingDirectory=path;
        link.Description="Host a private eight-survivor campaign";link.Save();return file;
    }
}
internal sealed class Setup : Form {
    static readonly Color Dark=Color.FromArgb(20,26,27),Gold=Color.FromArgb(249,193,72),Tile=Color.FromArgb(40,49,50),Paper=Color.FromArgb(245,245,237),Mute=Color.FromArgb(182,197,194);
    readonly TextBox path;
    readonly Label status,detail;
    readonly CheckBox shortcut;
    readonly Button browse,main,other;
    readonly ProgressBar bar;
    CancellationTokenSource cancel;
    bool finished;
    T Place<T>(T item,int x,int y,int w,int h) where T:Control {
        item.SetBounds(x,y,w,h); Controls.Add(item);return item;
    }
    Label Line(string s,int x,int y,int w,int h,float px,Color color,bool bold=false){
        return Place(new Label{Text=s,Font=new Font("Segoe UI",px,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel),ForeColor=color,TextAlign=ContentAlignment.MiddleLeft,UseMnemonic=false},x,y,w,h);
    }
    Button ButtonFor(string s,int x,int y,int w,bool accent=false){
        var button=Place(new Button{Text=s,FlatStyle=FlatStyle.Flat,BackColor=accent?Gold:Tile,ForeColor=accent?Dark:Paper,Cursor=Cursors.Hand},x,y,w,41);
        button.FlatAppearance.BorderSize=0;return button;
    }
    public Setup(){
        Text="Left 4 Dead Eight    /    Host setup";Font=new Font("Segoe UI",15,FontStyle.Regular,GraphicsUnit.Pixel);
        StartPosition=FormStartPosition.CenterScreen;FormBorderStyle=FormBorderStyle.FixedSingle;MaximizeBox=false;
        AutoScaleMode=AutoScaleMode.None;ClientSize=new Size(660,506);ForeColor=Paper;BackColor=Dark;
        Line("LEFT 4 DEAD",28,14,220,53,32,Paper,true);Line("EIGHT",242,14,142,53,32,Gold,true);
        Line("WEB SETUP    /    1.2",400,22,229,36,14,Mute,true).TextAlign=ContentAlignment.MiddleRight;
        Line("Eight survivors, AI teammates and adaptive infected spawns.",30,66,600,28,16,Paper);
        Line("Setup downloads the dedicated server from Steam and the required plugins from their developers. You need an internet connection and a Steam copy of Left 4 Dead 2 to play.",30,101,596,66,14,Mute);
        Place(new Panel{BackColor=Tile},30,179,600,2);
        Line("INSTALL FOLDER",30,194,250,29,14,Gold,true);
        Line("Allow 12 GB on a local NTFS drive",289,194,342,29,14,Mute).TextAlign=ContentAlignment.MiddleRight;
        string dest=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),Install.Product);
        path=Place(new TextBox{Text=dest,BackColor=Tile,ForeColor=Paper,BorderStyle=BorderStyle.FixedSingle,AutoSize=false},30,237,471,32);
        browse=ButtonFor("Browse…",514,232,116);
        browse.Click+=delegate{
            using(var dlg=new FolderBrowserDialog{Description="Choose a parent folder for Left 4 Dead Eight",ShowNewFolderButton=true}){
                if(dlg.ShowDialog(this)==DialogResult.OK)path.Text=Path.Combine(dlg.SelectedPath,Install.Product);
            }
        };
        shortcut=Place(new CheckBox{Text="Create a desktop shortcut for the host",Checked=true},30,280,560,32);
        status=Line("Ready to install",30,320,600,32,17,Paper,true);
        bar=Place(new ProgressBar{Maximum=1000,Style=ProgressBarStyle.Continuous},30,360,600,12);
        detail=Line("Guests can join with the host’s invite. No server setup is needed on their PCs.",30,377,600,39,14,Mute);
        other=ButtonFor("Close",30,433,189);
        main=ButtonFor("Install host",421,433,209,true);
        main.Click+=OnInstall;
        other.Click+=delegate{
            if(finished)Process.Start(new ProcessStartInfo(path.Text){UseShellExecute=true});
            else if(cancel==null)Close();
            else { cancel.Cancel(); other.Enabled=false; status.Text="Stopping after the current operation…";detail.Text="SteamCMD may need to finish its current download."; }
        };
        FormClosing+=delegate(object sender,FormClosingEventArgs e){if(cancel!=null){cancel.Cancel();e.Cancel=true;}};
        using(var g=CreateGraphics()){
            float factor=Math.Min(g.DpiX/96f,Math.Min((Screen.PrimaryScreen.WorkingArea.Height-68)/506f,(Screen.PrimaryScreen.WorkingArea.Width-50)/660f));
            if(factor>1.05f){Scale(new SizeF(factor,factor));foreach(Control c in Controls)c.Font=new Font(c.Font.FontFamily,c.Font.Size*factor,c.Font.Style,c.Font.Unit);}
        }
    }
    async void OnInstall(object sender,EventArgs args){
        if(finished){
            try{Process.Start(new ProcessStartInfo(Path.Combine(path.Text,Install.Product+".exe")){WorkingDirectory=path.Text,UseShellExecute=true});Close();}
            catch(Exception ex){MessageBox.Show(this,ex.Message,Text);}return;
        }
        string dest=path.Text.Trim();
        cancel=new CancellationTokenSource();
        main.Enabled=browse.Enabled=path.Enabled=shortcut.Enabled=false;other.Text="Cancel";
        status.Text="Checking the installation files…";detail.Text="SteamCMD signs in anonymously. Setup never asks for your Steam password.";
        try{
            var token=cancel.Token;
            await Task.Run(()=>Install.Run(dest,(i,s)=>BeginInvoke((Action)delegate{
                bar.Value=i;if(!token.IsCancellationRequested)status.Text=s+"     "+(i/10)+"%";
            }),token));
            finished=true;
            path.Text=Path.GetFullPath(dest);
            status.Text="Your host is ready";bar.Value=1000;
            detail.Text="Open Steam before starting a match. Send your friends only the current invite.";
            if(shortcut.Checked){
                try{Install.MakeShortcut(path.Text);}
                catch(Exception){detail.Text="Installation finished. Open the folder to launch the host. Shortcut creation failed.";}
            }
            other.Text="Open folder";main.Text="Open host";
        }catch(OperationCanceledException){status.Text="Installation cancelled";bar.Value=0;}
        catch(Exception e){
            status.Text="Installation stopped";detail.Text="Correct the issue and try again.";
            MessageBox.Show(this,e.Message,Text,MessageBoxButtons.OK,MessageBoxIcon.Warning);
        }finally{
            cancel.Dispose();cancel=null;other.Enabled=main.Enabled=true;
            if(!finished){path.Enabled=browse.Enabled=shortcut.Enabled=true;other.Text="Close";}
        }
    }
    [STAThread] static int Main(string[] args){
        Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
        using(var form=new Setup()) Application.Run(form);
        return 0;
    }
}
}
