using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using System.Runtime.Versioning;
using Microsoft.Win32;

[assembly: System.Reflection.AssemblyTitle("Join Eight")]
[assembly: System.Reflection.AssemblyProduct("Left 4 Dead Eight")]
[assembly: System.Reflection.AssemblyVersion("1.3.0.0")]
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
        readonly Button paste, browse, copy, join, refresh;
        readonly Label heading, count, placeholder, alternate, location, message;
        readonly ListBox games;
        readonly Stopwatch clock=new Stopwatch();
        EightLan.Game[] found=new EightLan.Game[0];
        string game;
        bool opened, missing, manual, searching, requesting, closing, updating, chooseAgain;
        int searchId, nextSearch;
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
                Cursor=Cursors.Hand, UseVisualStyleBackColor=false, UseMnemonic=false,
                Font=new Font("Segoe UI",primary?18:14,FontStyle.Bold,GraphicsUnit.Pixel) };
            b.FlatAppearance.BorderSize=0;
            b.FlatAppearance.MouseOverBackColor=primary?Color.FromArgb(255,211,121):Color.FromArgb(54,66,67);
            b.SetBounds(x,y,width,primary?52:36); b.Click+=action; Controls.Add(b);
            return b;
        }
        public JoinWindow()
        {
            Text="Join Eight    /    Left 4 Dead 2";
            ClientSize=new Size(640,502); StartPosition=FormStartPosition.CenterScreen;
            FormBorderStyle=FormBorderStyle.FixedSingle; MaximizeBox=false; AutoScaleMode=AutoScaleMode.None;
            BackColor=Color.FromArgb(20,26,27); ForeColor=Ink; KeyPreview=true;
            TextAt("JOIN",24,14,99,44,Ink,32,true);
            TextAt("EIGHT",123,14,183,44,Gold,32,true);
            TextAt("LEFT 4 DEAD 2  /  GUEST",310,20,304,34,Faint,15,true).TextAlign=ContentAlignment.MiddleRight;
            TextAt("Start Steam and close Left 4 Dead 2. Choose a game you recognize.",26,58,588,25,Faint);

            heading=TextAt("Home games",26,99,236,36,Ink,17,true);
            count=TextAt("",263,99,190,36,Lime,14,true);
            count.TextAlign=ContentAlignment.MiddleRight;
            refresh=ActionAt("Refresh",470,99,144,RefreshGames);
            games=new ListBox { AccessibleName="Games on your home network", BorderStyle=BorderStyle.None,
                BackColor=Tile, ForeColor=Ink, Font=new Font("Segoe UI",15,FontStyle.Bold,GraphicsUnit.Pixel),
                DrawMode=DrawMode.OwnerDrawFixed, ItemHeight=42, IntegralHeight=false, TabIndex=0 };
            games.SetBounds(26,145,588,126);
            games.DrawItem+=DrawGame;
            games.SelectedIndexChanged+=delegate {
                if (updating) return;
                if (Selected!=null) chooseAgain=false;
                RefreshState();
            };
            Controls.Add(games);
            placeholder=TextAt("Looking for games…",26,145,588,126,Faint,15);
            placeholder.BackColor=Tile;
            placeholder.TextAlign=ContentAlignment.MiddleCenter;
            placeholder.BringToFront();
            games.Visible=false;
            alternate=TextAt("Don’t see your game? Ask your host for a private invite.",26,280,435,36,Faint);
            paste=ActionAt("Paste invite",470,280,144,PasteInvite);
            tips.SetToolTip(paste,"Press Ctrl+V to paste a private invite. Friends in other homes need a shared virtual LAN.");
            copy=ActionAt("Copy console line",26,280,176,Copy);
            copy.Visible=false;
            TextAt("",26,331,588,1,Faint).BackColor=Tile;

            TextAt("Left 4 Dead 2",26,346,412,23,Ink,14,true);
            location=TextAt("Looking for your game…",26,369,426,23,Faint);
            browse=ActionAt("Browse…",470,351,144,Browse);
            message=TextAt("",26,408,367,76,Lime,15,true);
            join=ActionAt("Join",410,419,204,Start,true);
            join.Enabled=false;
            join.TabIndex=1;
            Shown+=delegate {
                try {game=Library.Find(Desktop.Steam(false));} catch (Exception) { game=null; }
                UpdateGamePath(); opened=Desktop.Open(); RefreshState(); timer.Start(); Search();
            };
            KeyDown+=delegate(object sender,KeyEventArgs e) {
                if (paste.Enabled && e.Control && e.KeyCode==Keys.V) { e.SuppressKeyPress=true; PasteInvite(sender,e); }
            };
            timer.Tick+=Poll;
            FormClosing+=delegate {
                closing=true; timer.Stop(); CancelSearch();
                if (ticket!=null) DropTicket(true);
            };
        }
        static string Players(EightLan.Game g)
        {
            return g.Humans>=8?"Full":g.Humans+" / 8 players";
        }
        void DrawGame(object sender,DrawItemEventArgs e)
        {
            if (e.Index<0 || e.Index>=found.Length) return;
            var g=found[e.Index];
            bool selected=(e.State&DrawItemState.Selected)!=0;
            var r=e.Bounds;
            using(var brush=new SolidBrush(selected?Color.FromArgb(60,68,54):Tile))
                e.Graphics.FillRectangle(brush,r);
            if (selected) using (var bar=new SolidBrush(Gold)) e.Graphics.FillRectangle(bar,r.X,r.Y,4,r.Height);
            const TextFormatFlags flags=TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis|
                TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine;
            TextRenderer.DrawText(e.Graphics,g.Title,games.Font,new Rectangle(r.X+13,r.Y,r.Width-316,r.Height),
                selected?Gold:Ink,flags);
            TextRenderer.DrawText(e.Graphics,g.Address,alternate.Font,new Rectangle(r.Right-299,r.Y,157,r.Height),Faint,flags);
            TextRenderer.DrawText(e.Graphics,Players(g),alternate.Font,new Rectangle(r.Right-139,r.Y,124,r.Height),
                g.Humans>=8?Gold:Lime,flags|TextFormatFlags.Right);
            e.DrawFocusRectangle();
        }
        EightLan.Game Selected
        {
            get {
                int i=games.SelectedIndex;
                return !manual && i>=0 && i<found.Length?found[i]:null;
            }
        }
        static bool Same(EightLan.Game a,EightLan.Game b)
        {
            return a!=null && b!=null && a.Address==b.Address && a.Session==b.Session;
        }
        bool Busy { get { return requesting || ticket!=null; } }
        void CancelSearch()
        {
            // A late result must never replace a pasted invite or a join in progress.
            ++searchId;
            searching=false;
        }
        async void Search()
        {
            if (manual || Busy || closing || searching || games.Capture) return;
            int id=++searchId;
            searching=true;
            refresh.Enabled=false;
            if (found.Length==0) count.Text="Searching…";
            EightLan.Game[] results;
            try { results=await EightLan.Finder.FindAsync(); }
            catch (Exception) { results=null; }
            if (id!=searchId || closing || IsDisposed) return;
            searching=false;
            nextSearch=4;
            refresh.Enabled=true;
            if (games.Capture) return;
            ApplyGames(results);
        }
        void ApplyGames(EightLan.Game[] results)
        {
            bool failed=results==null;
            if (failed) results=new EightLan.Game[0];
            Array.Sort(results,(a,b)=>String.CompareOrdinal(a.Address,b.Address));
            var previous=Selected;
            int index=Array.FindIndex(results,g=>Same(previous,g));
            if (previous!=null && index<0) chooseAgain=true;
            if (index<0 && !chooseAgain && results.Length==1) index=0;
            int n=results.Length;
            count.Text=failed?"Search unavailable":n==1?"1 nearby":n+" nearby";
            placeholder.Text=failed?"Couldn’t search this network. Try Refresh or paste an invite.":
                "No games found yet. Ask your host to turn on Show on home network.\nWe’ll keep looking while this window is open.";
            bool changed=n!=found.Length;
            for(int i=0;i<n && !changed;i++) changed=!Same(results[i],found[i]) ||
                results[i].Title!=found[i].Title || results[i].Humans!=found[i].Humans;
            if (changed) {
                updating=true;
                games.BeginUpdate();
                try {
                    found=results;
                    games.Items.Clear();
                    foreach(var g in found) games.Items.Add(g.Title+"  "+g.Address+"  "+Players(g));
                    games.SelectedIndex=index;
                } finally { games.EndUpdate(); updating=false; }
            }
            bool first=placeholder.Visible && n>0;
            placeholder.Visible=n==0;
            games.Visible=n!=0;
            if (first || changed) RefreshState();
        }
        void RefreshGames(object sender,EventArgs e)
        {
            if (Busy || searching) return;
            if (manual) {
                manual=false;
                invite=null;
                chooseAgain=false;
                placeholder.Text="Looking for games…";
                RefreshState();
            }
            Search();
        }
        void UpdateGamePath()
        {
            location.Text=game==null?"Choose left4dead2.exe in your Steam library.":"Found in Steam";
            tips.SetToolTip(location,game??"Choose the installed game file.");
        }
        void RefreshState()
        {
            var target=Selected;
            heading.Text=manual?"Private invite":"Home games";
            if (manual) {
                count.Text="";
                placeholder.Text=invite==null?"Copy the full invite from your host, then choose Paste invite.":
                    "Private game at "+invite.Endpoint+"\nCheck the address with your host before joining.";
            }
            refresh.Text=manual?"Find games":"Refresh";
            refresh.Enabled=!Busy && !searching;
            games.Enabled=!Busy;
            paste.Enabled=!Busy;
            browse.Enabled=!Busy && !opened;
            copy.Visible=manual && invite!=null;
            copy.Enabled=!Busy;
            alternate.Visible=!copy.Visible;
            join.Enabled=!Busy && game!=null && !opened && (manual?invite!=null:target!=null && target.Humans<8);
            join.Text=requesting?"Connecting…":ticket!=null?(opened?"Game open":"Starting…"):"Join";
            if (Busy) return;
            if (opened) Say("Close Left 4 Dead 2 first. Keep Steam open, then choose Join.",true);
            else if (game==null) Say("Choose Browse to find Left 4 Dead 2.",true);
            else if (manual && invite==null) Say("Paste your invite or choose Find games.");
            else if (!manual && target==null) {
                if (chooseAgain) Say(found.Length==0?"The game disappeared. Check with your host.":"Your game changed. Select a game again.",true);
                else Say(found.Length==0?"Your host needs to start a game in Left 4 Dead Eight.":"Choose your host’s game above.");
            }
            else if (target!=null && target.Humans>=8) Say("That game is full. Wait for a free spot or choose another game.",true);
            else Say("Ready to join. Keep this window open until the map loads.");
        }
        void Say(string text, bool warning=false)
        {
            message.Text=text;
            message.ForeColor=warning?Gold:Lime;
            tips.SetToolTip(message,text);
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
            if (Busy) return;
            string value=null;
            try { value=Clipboard.GetText(); } catch(Exception) { }
            UseInvite(value);
        }
        void UseInvite(string value)
        {
            CancelSearch();
            manual=true;
            invite=Invite.Parse(value);
            games.Visible=false;
            placeholder.Visible=true;
            found=new EightLan.Game[0];
            games.Items.Clear();
            RefreshState();
            if (invite==null) Say("That invite didn’t work. Copy the whole line from your host and paste again.",true);
        }
        void Copy(object sender,EventArgs e)
        {
            if (invite==null || Busy) return;
            try { Clipboard.SetText(invite.ConsoleLine()); Say("Copied. Keep this invite private."); }
            catch (Exception) { Say("Could not copy the line. Try again.",true); }
        }
        async void Start(object sender,EventArgs e)
        {
            var target=Selected;
            var approved=invite;
            if (Busy || closing || game==null || (manual?approved==null:target==null || target.Humans>=8)) return;
            try {
                opened=Desktop.Open();
                if (opened) { RefreshState(); return; }
                string steam=Desktop.Steam(true);
                if (steam==null) { Say("Open Steam and sign in, then choose Join again.",true); return; }
                if (!manual) {
                    CancelSearch();
                    requesting=true;
                    RefreshState();
                    Say("Checking your game connection before starting Steam…");
                    string problem=null;
                    try {
                        approved=Invite.Parse(await EightLan.Finder.JoinAsync(target));
                    } catch(InvalidOperationException ex) { problem=ex.Message; }
                    catch(Exception) { problem="Couldn’t reach your host. Refresh or paste a private invite."; }
                    if (closing || IsDisposed) return;
                    requesting=false;
                    RefreshState();
                    if (problem!=null) { Say(problem,true); return; }
                    if (!Same(target,Selected) || approved==null || approved.Endpoint!=target.Address+":27185") {
                        Say("The game changed. Refresh and select your host again.",true); return;
                    }
                    opened=Desktop.Open();
                    if (opened) { RefreshState(); return; }
                    steam=Desktop.Steam(true);
                    if (steam==null) { Say("Open Steam and sign in, then choose Join again.",true); return; }
                }
                ticket=Ticket.Create(game,approved);
                using (Process p=Process.Start(ticket.StartInfo(steam))) {
                    if (p==null) throw new InvalidOperationException();
                }
                clock.Restart(); missing=false; RefreshState();
                Say("Steam is starting your game. Keep this window open until the map loads.");
            } catch(Exception) {
                if (closing || IsDisposed) return;
                requesting=false;
                if(ticket!=null) DropTicket(true);
                RefreshState();
                Say("Couldn’t start the game. Check Steam and your game folder, then try again.",true);
            }
        }
        void Poll(object sender,EventArgs e)
        {
            if (requesting || closing) return;
            bool before=opened;
            opened=Desktop.Open();
            if(opened!=before) {
                RefreshState();
                if(ticket!=null && opened) {
                    clock.Restart();
                    Say("Left 4 Dead 2 is open. Leave Join Eight running while the map loads.");
                }
            }
            if (ticket==null) {
                if (!manual && !searching && --nextSearch<=0) Search();
                return;
            }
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
                if(opened) Say("Setup finished. Close the game before joining a different server.");
                else if (!missing) Say("Steam did not open the game. Check Steam and try again.",true);
                else Say("Game closed. Choose Join to play again.");
            }
        }
        protected override void Dispose(bool disposing)
        {
            if (disposing) { timer.Dispose(); tips.Dispose(); }
            base.Dispose(disposing);
        }
    }
}
