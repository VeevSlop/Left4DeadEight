using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using System.Runtime.Versioning;
using Microsoft.Win32;

[assembly: System.Reflection.AssemblyTitle("Join Eight")]
[assembly: System.Reflection.AssemblyProduct("Left 4 Dead Eight")]
[assembly: System.Reflection.AssemblyVersion("1.0.0.0")]
[assembly: TargetFramework(".NETFramework,Version=v4.7.2")]
namespace JoinEight
{
    internal static class Desktop
    {
        [STAThread] internal static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            using (var form = new JoinWindow()) Application.Run(form);
        }

        internal static string Steam(bool running)
        {
            string path = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamExe", null) as string;
            if (String.IsNullOrWhiteSpace(path) || !Path.IsPathRooted(path)) return null;
            path = Path.GetFullPath(path);
            if (!String.Equals(Path.GetFileName(path),"steam.exe",StringComparison.OrdinalIgnoreCase) || !File.Exists(path))
                return null;
            if (!running) return path;
            foreach (Process p in Process.GetProcessesByName("steam"))
                using (p) {
                    try {
                        if (String.Equals(path,p.MainModule.FileName,StringComparison.OrdinalIgnoreCase)) return path;
                    } catch (System.ComponentModel.Win32Exception) { } catch (InvalidOperationException) { }
                }
            return null;
        }
        internal static bool Open()
        {
            var processes = Process.GetProcessesByName("left4dead2");
            foreach (var p in processes) p.Dispose();
            return processes.Length > 0;
        }
    }

    internal sealed class JoinWindow : Form
    {
        static readonly Color Ink=Color.FromArgb(245,245,237), Faint=Color.FromArgb(179,190,188),
            Tile=Color.FromArgb(40,49,50), Gold=Color.FromArgb(249,193,72), Lime=Color.FromArgb(183,219,127);
        readonly Timer timer=new Timer { Interval=1000 };
        readonly ToolTip tips=new ToolTip();
        readonly Button paste, browse, copy, join;
        readonly Label endpoint, location, message, note;
        readonly Stopwatch clock=new Stopwatch();
        string game;
        bool opened, missing;
        Invite invite;
        Ticket ticket;

        Label TextAt(string value,int x,int y,int w,int h,Color color,int size=14,bool bold=false)
        {
            var label=new Label { Text=value, ForeColor=color, UseMnemonic=false, AutoEllipsis=true,
                TextAlign=ContentAlignment.MiddleLeft, Font=new Font("Segoe UI",size,
                bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel) };
            label.SetBounds(x,y,w,h);
            Controls.Add(label);
            return label;
        }
        Button ActionAt(string title,int x,int y,int width,EventHandler action, bool primary=false)
        {
            var b=new Button { Text=title, FlatStyle=FlatStyle.Flat, BackColor=primary?Gold:Tile, ForeColor=primary?BackColor:Ink,
                Cursor=Cursors.Hand, UseVisualStyleBackColor=false,Font=new Font("Segoe UI",15,FontStyle.Bold,GraphicsUnit.Pixel) };
            b.FlatAppearance.BorderSize=0; b.SetBounds(x,y,width,42); b.Click+=action; Controls.Add(b);
            return b;
        }

        public JoinWindow()
        {
            Text="Join Eight    /    Left 4 Dead 2";
            ClientSize=new Size(610,463); StartPosition=FormStartPosition.CenterScreen;
            FormBorderStyle=FormBorderStyle.FixedSingle; MaximizeBox=false; AutoScaleMode=AutoScaleMode.None;
            BackColor=Color.FromArgb(20,26,27); ForeColor=Ink; KeyPreview=true;
            TextAt("JOIN",24,15,88,44,Ink,32,true); TextAt("EIGHT",111,15,183,44,Gold,32,true);
            TextAt("LEFT 4 DEAD 2  /  GUEST",310,21,275,34,Faint,15,true).TextAlign=ContentAlignment.MiddleRight;
            TextAt("Copy the entire invitation from someone you trust. Check the address before joining.",25,61,560,24,Faint);
            TextAt("Private server",25,106,390,22,Ink,14,true);
            endpoint=TextAt("Waiting for an invite",25,128,390,34,Faint,20,true);
            paste=ActionAt("Paste invite",431,115,153,PasteInvite);
            TextAt("Steam game",25,181,396,22,Ink,14,true);
            location=TextAt("Checking for Left 4 Dead 2…",25,203,394,27,Faint);
            browse=ActionAt("Browse…",431,187,153,Browse);
            message=TextAt("",25,246,560,56,Lime,15,true);
            copy=ActionAt("Copy console line",25,316,232,Copy);
            join=ActionAt("Join",271,316,313,Start,true);
            note=TextAt("Join opens Steam with one temporary game config. Keep this window open until the map loads. Close the game before joining unrelated servers to clear the invite.",25,369,560,78,Faint);
            Shown+=delegate {
                try {game=Library.Find(Desktop.Steam(false));} catch (Exception) { game=null; }
                UpdateGamePath(); opened=Desktop.Open(); RefreshState(); timer.Start();
            };
            KeyDown+=delegate(object sender,KeyEventArgs e) {
                if (paste.Enabled && e.Control && e.KeyCode==Keys.V) { e.SuppressKeyPress=true; PasteInvite(sender,e); }
            };
            timer.Tick+=Poll;
            FormClosing+=delegate {
                timer.Stop();
                if (ticket!=null) DropTicket(true);
            };
        }
        void UpdateGamePath()
        {
            location.Text=game??"Choose left4dead2.exe in your Steam library.";
            tips.SetToolTip(location,game??"Select the stock game executable.");
        }
        void RefreshState()
        {
            endpoint.Text=invite==null?"Waiting for an invite":invite.Endpoint;
            endpoint.ForeColor=invite==null?Faint:Lime;
            paste.Enabled=ticket==null;
            browse.Enabled=ticket==null && !opened;
            copy.Enabled=invite!=null;
            join.Enabled=invite!=null && game!=null && !opened && ticket==null;
            join.Text=opened ? "Game already open" : ticket==null?"Join":"Opening Steam…";
            if (ticket!=null) return;
            if (opened) { Say("Game already open. Copy the console line and paste it in the game’s developer console at the main menu."); return; }
            if (invite==null) Say("Choose Paste invite or press Ctrl+V. The private code stays hidden.");
            else if (game==null) Say("Choose Browse to locate Left 4 Dead 2.",true);
            else Say("Confirm the server address above, then choose Join.");
        }
        void Say(string text, bool warning=false)
        {
            message.Text=text;
            message.ForeColor=warning?Gold:Lime;
        }
        void Browse(object sender,EventArgs e)
        {
            using (var dialog=new OpenFileDialog { Filter="Left 4 Dead 2|left4dead2.exe", Title="Choose Steam’s left4dead2.exe",
                FileName="left4dead2.exe", RestoreDirectory=true,CheckFileExists=true })
            {
                if(dialog.ShowDialog(this)!=DialogResult.OK)return;
                try {
                    if(Library.ConfigFolder(dialog.FileName)!=null) {
                        game=dialog.FileName; UpdateGamePath(); RefreshState(); return;
                    }
                } catch (Exception) { }
                Say("Choose left4dead2.exe from the installed Steam game folder.",true);
            }
        }
        void PasteInvite(object sender,EventArgs e)
        {
            if (ticket!=null) return;
            invite=null;
            try { invite=Invite.Parse(Clipboard.GetText()); } catch(Exception) { }
            RefreshState();
            if (invite==null) Say("Invalid invite. Copy just the line from the host’s Copy invite button, without extra spaces or line breaks.",true);
        }
        void Copy(object sender,EventArgs e)
        {
            if (invite==null) return;
            try { Clipboard.SetText(invite.ConsoleLine()); Say("Copied. Paste it in the game console at the main menu, then press Enter. Keep the invite private."); }
            catch (Exception) { Say("Could not copy the line. Try again.",true); }
        }
        void Start(object sender,EventArgs e)
        {
            if (invite==null || ticket!=null || game==null) return;
            try {
                opened=Desktop.Open();
                if (opened) { RefreshState(); return; }
                string steam=Desktop.Steam(true);
                if (steam==null) { Say("Open Steam and sign in, then choose Join again.",true); return; }
                ticket=Ticket.Create(game,invite);
                using (Process p=Process.Start(ticket.StartInfo(steam))) {
                    if (p==null) throw new InvalidOperationException();
                }
                clock.Restart(); missing=false; RefreshState();
                Say("Waiting for Left 4 Dead 2 to open. Leave this window open until the map loads.");
            } catch(Exception) {
                if(ticket!=null) DropTicket(true);
                RefreshState();
                Say("Could not start a temporary session. Open the game and use Copy console line.",true);
            }
        }
        void Poll(object sender,EventArgs e)
        {
            bool before=opened;
            opened=Desktop.Open();
            if(opened!=before) {
                RefreshState();
                if(ticket!=null && opened) {
                    clock.Restart();
                    Say("Game detected. If the main menu stays open, use Copy console line and paste it in the game console.");
                }
            }
            if (ticket==null) return;
            if (before && !opened) missing=true;
            if (missing || clock.Elapsed.TotalSeconds >= (opened?180:300)) DropTicket(false);
        }
        void DropTicket(bool closing)
        {
            string file=ticket.Name;
            Cleanup result;
            try { result=ticket.Remove(); } catch(Exception) { result=Cleanup.Busy; }
            if (result==Cleanup.Busy && !closing) {
                Say("The game config is still in use. Retrying cleanup…",true);
                return;
            }
            ticket=null;
            RefreshState();
            if (result!=Cleanup.Removed) {
                string reason=result==Cleanup.Changed?"The temporary config changed and was preserved.":"Could not remove the temporary config.";
                MessageBox.Show(this,reason+"\nCheck the file under left4dead2\\cfg before sharing your PC.\n"+file,Text,MessageBoxButtons.OK,MessageBoxIcon.Warning);
            } else if (!closing) {
                if(opened) Say("Temporary config removed. If needed, copy the console line and paste it at the game’s main menu.");
                else if (!missing) Say("Steam did not open the game in time. Temporary config removed. Try again or use the console line.",true);
                else Say("Temporary config removed. Get a fresh invite if the host restarted.");
            }
        }
        protected override void Dispose(bool disposing)
        {
            if (disposing) { timer.Dispose(); tips.Dispose(); }
            base.Dispose(disposing);
        }
    }
}
