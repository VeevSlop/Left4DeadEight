using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows.Forms;

[assembly: System.Reflection.AssemblyTitle("Left 4 Dead Eight Host")]
[assembly: System.Reflection.AssemblyProduct("Left 4 Dead Eight")]
[assembly: System.Reflection.AssemblyVersion("1.3.0.0")]
namespace Left4DeadEight {
internal sealed class Window : Form {
    static readonly Color Ink=Color.FromArgb(245,245,237), Faint=Color.FromArgb(179,190,188),
        Tile=Color.FromArgb(40,49,50), Gold=Color.FromArgb(249,193,72), Lime=Color.FromArgb(183,219,127);
    readonly ComboBox map,level,route;
    readonly CheckBox pairs,special,share;
    EightLan.HomeServer home;
    bool homeFailed;
    void EndHome(){
        if(home!=null){home.Dispose();home=null;}
    }
    void Advertise(string[] fields){
        if(!share.Checked || ip=="127.0.0.1" || homeFailed)return;
        int humans;
        if(!int.TryParse(fields[2],out humans) || humans<0 || humans>8){EndHome();return;}
        try {
            if(!EightLan.HomeServer.Bound(ip)){EndHome();foot.Text="Waiting for the game port before showing this server to friends.";return;}
            if(home==null){
                var link=EightLan.Link.At(ip);
                if(link==null)throw new InvalidOperationException();
                home=new EightLan.HomeServer(link,code,map.SelectedIndex,humans);
                foot.Text="Visible on your home network. Friends can open Join Eight and click Join. Keep this window open.";
            } else {
                if(!home.Running)throw new InvalidOperationException();
                home.Update(map.SelectedIndex,humans);
            }
        }catch(Exception){
            EndHome();homeFailed=true;
            foot.Text="Home discovery is unavailable. Use Copy invite and have friends click Paste invite in Join Eight.";
        }
    }
    readonly NumericUpDown step;
    readonly Label status,foot,preview,routeHint;
    readonly Button start,play,copy;
    readonly string[] ips=Match.Addresses();
    readonly System.Windows.Forms.Timer tick=new System.Windows.Forms.Timer{Interval=700};
    Process proc;
    string code,ip;
    bool stopping,starting,ready,joinMenu;
    DateTime since;
    T Item<T>(T item,int x,int y,int w,int h) where T:Control {
        item.SetBounds(x,y,w,h);
        item.ForeColor=Ink;
        Controls.Add(item);
        return item;
    }
    Label TextAt(string text,int x,int y,int w,int h,Color color,float px=14,bool bold=false) {
        Label l=Item(new Label{Text=text, UseMnemonic=false,TextAlign=ContentAlignment.MiddleLeft,
            Font=new Font("Segoe UI",px,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel)},x,y,w,h);
        l.ForeColor=color;return l;
    }
    private sealed class Selector : ComboBox
        {
            public Selector() { SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true); }
            protected override void OnSelectedIndexChanged(EventArgs e) { base.OnSelectedIndexChanged(e); Invalidate(); }
            protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
            protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.Clear(Tile);
                using (var pen = new Pen(Focused ? Gold : Color.FromArgb(72,83,82)))
                    g.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
                int h = Height / 2, x = Width - h, tip = h / 4;
                using (var pen = new Pen(Ink, Math.Max(1, h / 10)))
                {
                    g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                    g.DrawLines(pen, new[] { new Point(x - tip, h - tip / 2), new Point(x, h + tip / 2), new Point(x + tip, h - tip / 2) });
                }
                TextRenderer.DrawText(g, Text, Font, new Rectangle(h / 2, 0, Width - h * 2, Height),
                    Enabled ? Ink : Faint, TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter);
            }
        }
    ComboBox Options(int x,int y,int width,string[] items,int index) {
        var c=Item(new Selector{DropDownStyle=ComboBoxStyle.DropDownList,BackColor=Tile,FlatStyle=FlatStyle.Flat},x,y,width,32);
        c.DrawMode=DrawMode.OwnerDrawFixed; c.ItemHeight=23;
        c.DrawItem+=delegate(object sender, DrawItemEventArgs e){
            int i=e.Index<0?c.SelectedIndex:e.Index;
            Color color=(e.State & DrawItemState.Selected)!=0 && (e.State & DrawItemState.ComboBoxEdit)==0?Color.FromArgb(72,83,82):Tile;
            using(SolidBrush brush=new SolidBrush(color)) e.Graphics.FillRectangle(brush,e.Bounds);
            if(i>=0)TextRenderer.DrawText(e.Graphics,c.Items[i].ToString(),c.Font,e.Bounds,c.Enabled?Ink:Faint,TextFormatFlags.Left|TextFormatFlags.VerticalCenter);
        };
        c.Items.AddRange(items);c.SelectedIndex=index;return c;
    }
    Button ActionAt(string title,int x,int w,EventHandler clicked) {
        var b=Item(new Button{Text=title,FlatStyle=FlatStyle.Flat,BackColor=Tile,Cursor=Cursors.Hand},x,500,w,43);
        b.FlatAppearance.BorderSize=0;b.Click+=clicked;return b;
    }
    public Window(){
        Text="Left 4 Dead Eight    /    Private campaign";
        Font=new Font("Segoe UI",15,FontStyle.Regular,GraphicsUnit.Pixel);
        BackColor=Color.FromArgb(20,26,27);
        ClientSize=new Size(640,650); FormBorderStyle=FormBorderStyle.FixedSingle;
        StartPosition=FormStartPosition.CenterScreen; MaximizeBox=false;
        AutoScaleMode=AutoScaleMode.None;
        TextAt("LEFT 4 DEAD",25,15,230,49,Ink,32,true);
        TextAt("EIGHT",240,15,158,49,Gold,32,true);
        TextAt("PRIVATE  /  CO-OP",422,23,192,32,Faint,16,true).TextAlign=ContentAlignment.MiddleRight;
        TextAt("Both casts play together. AI takes every open seat. Healing supplies stay standard.",27,64,590,26,Faint);
        TextAt("Campaign",27,105,306,22,Ink,14,true);
        TextAt("Difficulty",387,105,222,22,Ink,14,true);
        map=Options(28,133,339,Match.Names,0);
        level=Options(389,133,223,new[]{"Easy","Normal","Advanced","Expert"},1);
        TextAt("Host address",27,178,244,22,Ink,14,true);
        string[] choices=(string[])ips.Clone();
        choices[0]="This PC only";
        route=Options(28,206,241,choices,0);
        routeHint=TextAt("",288,187,325,53,Faint,13);
        share=Item(new CheckBox{Text="Show on home network",AutoSize=false},28,250,244,35);
        share.ForeColor=Gold;
        TextAt("Anyone on this home network can join. Use only on a network you trust.",288,245,324,48,Faint,13);
        route.SelectedIndexChanged+=delegate{share.Checked=false; RouteHint();};
        share.CheckedChanged+=delegate {
            if(share.Checked && route.SelectedIndex==0){
                try {
                    var links=EightLan.Link.Available();
                    if(links.Count==1){
                        int selected=Array.IndexOf(ips,links[0].Local.ToString());
                        if(selected>0){route.SelectedIndex=selected;share.Checked=true;return;}
                    }
                }catch(Exception){}
                share.Checked=false;
                foot.Text="Choose your home Wi-Fi or Ethernet address first. Then turn on Show on home network.";
                return;
            }
            foot.Text=share.Checked?"Click Host and play with your game closed. Friends can join once the server is ready.":
                "Close the game before Host and play. Choose a home address to play with friends.";
        };
        RouteHint();
        Item(new Panel{BackColor=Tile},28,295,584,2);
        TextAt("INFECTED",27,308,160,25,Gold,14,true);
        TextAt("Applies while you play",375,308,237,25,Faint,13).TextAlign=ContentAlignment.MiddleRight;
        special=Item(new CheckBox{Text="Double ordinary specials",Checked=true},28,342,281,32);
        pairs=Item(new CheckBox{Text="Double Tanks and Witches",Checked=true},320,342,292,32);
        TextAt("Pressure eases when anyone goes down. Boss pairs need four or more standing.",28,374,587,25,Faint,13);
        TextAt("Extra commons per standing human above four",28,410,435,32,Ink,15,true);
        step=Item(new NumericUpDown{Minimum=0,Maximum=30,Value=20,Increment=5,BackColor=Tile,BorderStyle=BorderStyle.FixedSingle},475,412,82,28);
        TextAt("%",564,410,46,30,Ink,15,true);
        preview=TextAt("",28,445,590,27,Faint);
        special.CheckedChanged+=Change;pairs.CheckedChanged+=Change;step.ValueChanged+=Change;Change(null,null);
        start=ActionAt("Host and play",28,194,StartStop);start.BackColor=Gold;start.ForeColor=BackColor;
        play=ActionAt("Server only",232,185,StartStop);
        copy=ActionAt("Copy invite",427,185,delegate{
            try {Clipboard.SetText(Match.Command(ip,code)); foot.Text="Send it privately. Friends open Join Eight, click Paste invite, then Join."; }
            catch(Exception e){Error(e);}
        });
        copy.Enabled=false;
        status=TextAt("Ready to start",28,559,590,34,Lime,16,true);
        foot=TextAt("Close the game before Host and play. For friends at home, check Show on home network.",28,592,590,49,Faint,14);
        tick.Tick+=Poll;
        using(Graphics g=CreateGraphics()){
            float scale=Math.Min(g.DpiX/96f,Math.Min((Screen.PrimaryScreen.WorkingArea.Height-66)/650f,(Screen.PrimaryScreen.WorkingArea.Width-40)/640f));
            if(scale>1.05f){Scale(new SizeF(scale,scale)); foreach(Control child in Controls)
                child.Font=new Font(child.Font.FontFamily,child.Font.Size*scale,child.Font.Style,child.Font.Unit);}
        }
    }
    void RouteHint(){
        routeHint.Text=route.SelectedIndex==0?"Seven AI teammates. Uses your LAN address and allows only this PC to play.":"Use an address everyone can reach on your LAN or shared virtual LAN. UDP port 27185.";
    }
    void Error(Exception e){MessageBox.Show(this,e.Message,Text,MessageBoxButtons.OK,MessageBoxIcon.Warning);}
    void Change(object sender,EventArgs args){
        int n=(int)step.Value;
        preview.Text="5 humans   +"+n+"%          6   +"+n*2+"%          7   +"+n*3+"%          8   +"+n*4+"%";
        if(proc!=null && !stopping) try { Match.WriteControls(pairs.Checked,special.Checked,n); } catch(Exception e){Error(e);}
    }
    async void StartStop(object sender,EventArgs args){
        try {
            if(proc!=null) {
                Match.Stop(); EndHome(); stopping=true; copy.Enabled=play.Enabled=start.Enabled=false;
                status.Text="Closing the dedicated server…";return;
            }
            ip=ips[route.SelectedIndex];
            if(share.Checked && (ip=="127.0.0.1" || EightLan.Link.At(ip)==null)){
                foot.Text="Choose your home Ethernet or Wi-Fi address, or uncheck sharing and use a private invite.";return;
            }
            homeFailed=false;
            code=Match.GroupCode();
            int campaign=map.SelectedIndex,difficulty=level.SelectedIndex,n=(int)step.Value;
            bool launch=sender==start, bosses=pairs.Checked, specials=special.Checked;
            joinMenu=launch && ip=="127.0.0.1" && Process.GetProcessesByName("left4dead2").Length>0;
            if(joinMenu) launch=false;
            starting=true;
            share.Enabled=route.Enabled=map.Enabled=level.Enabled=play.Enabled=start.Enabled=step.Enabled=pairs.Enabled=special.Enabled=false;
            status.Text=launch?"Waiting for Steam to launch the game…":"Starting the server…";
            foot.Text="The match will use the selected private address. Keep this window open.";
            try{
                proc=await System.Threading.Tasks.Task.Run(()=>Match.Start(ip,code,campaign,difficulty,bosses,specials,n,launch));
            }finally{
                starting=false; start.Enabled=step.Enabled=pairs.Enabled=special.Enabled=true;
                if(proc==null){
                    status.Text="Could not start. Check the message and try again.";
                    share.Enabled=route.Enabled=map.Enabled=level.Enabled=play.Enabled=true;
                }
            }
            since=DateTime.UtcNow;stopping=ready=false;
            start.Text="Stop server"; status.Text="Starting "+Match.Names[map.SelectedIndex]+"…";
            foot.Text="Checking the server plugins and eight survivor slots.";
            tick.Start();
        }catch(Exception e){Error(e);}
    }
    void Poll(object sender,EventArgs args){
        if(proc==null)return;
        if(proc.HasExited){
            EndHome();tick.Stop();int result=proc.ExitCode;proc.Dispose();proc=null;code=null;
            try{Match.Clear();}catch(Exception e){Error(e);}
            share.Enabled=route.Enabled=map.Enabled=level.Enabled=start.Enabled=play.Enabled=true;copy.Enabled=false;
            start.Text="Host and play";
            status.Text=stopping && result==0?"Server closed.":stopping?"Server closed with a shutdown error.":"Server exited. Check the log before retrying.";
            foot.Text=result==0?"Start again for a new private invite.":result==-1073740791 && stopping?"The dedicated server faulted after quit. You can start a fresh session.":"Exit "+result+". See server\\left4dead2\\console.log for details.";
            return;
        }
        if(stopping)return;
        string raw=Match.Read();
        string[] parts=raw.Split(' ');
        if(parts.Length<9 || parts[0]!="READY"){
            EndHome();copy.Enabled=false; if((DateTime.UtcNow-since).TotalSeconds>10){
                status.Text="Waiting for the map and server checks…";
                copy.Enabled=play.Enabled=false;
            }
            return;
        }
        if(!ready){
            if(joinMenu){
                joinMenu=false;
                try{Match.JoinLocal();}catch(Exception e){Error(e);}
            }
            ready=true;foot.Text=ip=="127.0.0.1"?"This PC only. If Steam doesn’t join, paste the invite into the game console.":"Use Copy invite. Friends can paste it in Join Eight with the game closed.";
        }
        Advertise(parts); copy.Enabled=true;
        status.Text=parts[1]+"    •    Humans "+parts[2]+"    •    AI "+parts[3]+"    •    Characters "+parts[4]+"/8";
        if(parts.Length>=11 && parts[9]!="8" && parts[2]!="0")
            status.Text="Standing "+parts[9]+"/8    •    Humans "+parts[2]+"    •    AI "+parts[3]+"    •    Special cap "+parts[10];
        if(parts[2]=="0" && parts[3]=="0") status.Text="Server ready. The team forms when you join.";
        if(String.Join(" ",parts,6,3)!=Match.Settings(pairs.Checked,special.Checked,(int)step.Value))
            status.Text="Applying infected settings…";
    }
    protected override void OnFormClosing(FormClosingEventArgs e){
        if((starting || (proc!=null && !proc.HasExited)) && e.CloseReason==CloseReason.UserClosing){
            e.Cancel=true;foot.Text="Use Stop server before closing. Minimize this window to keep playing.";
        }
        EndHome();base.OnFormClosing(e);
    }
    [STAThread] static void Main(string[] args){
        Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
        bool fresh;
        using(var guard=new Mutex(false,@"Local\Left4DeadEightHost",out fresh)){
            if(!fresh){MessageBox.Show("Left 4 Dead Eight is already open.");return;}
            using(var w=new Window()){
                if(args.Length==1 && (args[0]=="--solo" || args[0]=="--solo-mercy")){
                    w.map.SelectedIndex=args[0]=="--solo-mercy"?1:0;
                    w.Shown+=delegate{w.start.PerformClick();};
                }
                Application.Run(w);
            }
            GC.KeepAlive(guard);
        }
    }
}
}
