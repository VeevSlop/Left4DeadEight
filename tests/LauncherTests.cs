using System;
using System.Diagnostics;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Reflection;
using System.Drawing;
using System.Windows.Forms;
using System.Threading;

namespace Left4DeadEight {
internal static class LauncherTests {
    static void Require(bool ok, string message) {
        if(!ok) throw new Exception("Failed "+message);
        Console.WriteLine("PASS "+message);
    }
    static bool HasSettings(string line,string value){
        var fields=line.Split(' ');
        return fields.Length>=9 && String.Join(" ",fields,6,3)==value;
    }
    static T Field<T>(Form w,string id) where T:class { return (T)w.GetType().GetField(id,BindingFlags.Instance|BindingFlags.NonPublic).GetValue(w); }
    [STAThread] static int Main(string[] args) {
        string root=Environment.CurrentDirectory;
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        var app=Assembly.LoadFile(Path.Combine(root,"Left 4 Dead Eight.exe"));
        using(var w=(Form)Activator.CreateInstance(app.GetType("Left4DeadEight.Window"))) {
            Require(Field<CheckBox>(w,"special").Checked && Field<CheckBox>(w,"pairs").Checked,"both toggles default on");
            Require(Field<NumericUpDown>(w,"step").Value==20,"20 percent common step");
            Require(Field<ComboBox>(w,"map").Items.Count==14,"14 campaigns");
            Require(Field<ComboBox>(w,"route").SelectedIndex==0,"local default");
            var panel=new Panel{Size=w.ClientSize,BackColor=w.BackColor,Font=w.Font};
            while(w.Controls.Count>0){var child=w.Controls[0];w.Controls.Remove(child);panel.Controls.Add(child);}
            panel.CreateControl();
            using(var bitmap=new Bitmap(panel.Width,panel.Height)) {
                panel.DrawToBitmap(bitmap,new Rectangle(Point.Empty,panel.Size));
                bitmap.Save(Path.Combine(root,@"work\host.png"));
            }
        }
        Match.Validate();
        Require(Match.Private(IPAddress.Parse("192.168.3.4")) && Match.Private(IPAddress.Parse("100.64.1.2")) && !Match.Private(IPAddress.Parse("203.0.113.2")), "private interfaces");
        var keys=new HashSet<string>();
        for(int i=0;i<200;i++) keys.Add(Match.GroupCode());
        Require(keys.Count==200 && Match.Command("127.0.0.1",Match.GroupCode()).Length<90,"short disposable invitations");
        string secret=Match.GroupCode();
        string sample="192.168.1.23";
        Require(Match.Command(sample,secret)=="setinfo eightkey "+secret+"; connect "+sample+":"+Match.Port,"guest invite command");
        Require(Match.Command("127.0.0.1",secret)=="connect "+Match.Address("127.0.0.1")+":"+Match.Port && !Match.Command("127.0.0.1",secret).Contains("127.0.0.1"),"solo uses a reachable address");
        Require(Match.Settings(false,true,0)=="0 1 0" && Match.Settings(true,false,30)=="1 0 30","independent settings");
        foreach(string map in Match.Maps) {
            bool found=false;
            foreach(string dir in Directory.GetDirectories(Match.Server)) {
                if(File.Exists(Path.Combine(dir,"maps",map+".bsp"))) found=true;
            }
            if(!found) throw new Exception(map);
        }
        Require(true,"every starting map installed");
        if(args.Length==0)return 0;
        bool menu=args[0]=="menu";
        bool group=args[0]=="playgroup";
        bool human=args[0]=="play" || menu || group;
        if(human && !menu && Process.GetProcessesByName("left4dead2").Length!=0)throw new Exception("game already running");
        string code=Match.GroupCode();
        var timer=Stopwatch.StartNew();
        using(var p=Match.Start(group?Match.Address("127.0.0.1"):"127.0.0.1",code,group?1:0,1,true,true,20,human && !menu)){
            string last="";
            bool joined=false;
            try {
                for(int i=0;i<(human?300:34);i++){
                    if(p.WaitForExit(1000)){Console.WriteLine("Server closed before test finished.");return 2;}
                    string s=Match.Read();
                    if(s.Length==0)continue;
                    if(last!=s){Console.WriteLine("t="+(int)timer.Elapsed.TotalSeconds+" "+s);last=s;}
                    if(!s.StartsWith("READY"))continue;
                    if(human){
                        if(!joined){
                            if (menu) Match.JoinLocal();
                            else Console.WriteLine("Client started first.");
                            Console.WriteLine("Sent Steam the local join command.");
                            joined=true;
                        }
                        if(s.Contains(" 1 7 8 1 ")){
                            Require(true,"stock client joined alongside 7 AI survivors");
                            Thread.Sleep(4000);
                            Match.WriteControls(false,false,10);
                            Thread.Sleep(4000);
                            Require(HasSettings(Match.Read(),"0 0 10"),"host toggles off");
                            Match.WriteControls(true,true,20);
                            Thread.Sleep(5000);
                            Require(HasSettings(Match.Read(),"1 1 20"),"host toggles restored");
                            return 0;
                        }
                    } else {
                        if(!joined && HasSettings(s,"1 1 20")){Match.WriteControls(false,false,10); joined=true;}
                        else if(joined && HasSettings(s,"0 0 10")){Match.WriteControls(true,true,20);Thread.Sleep(3000);Require(HasSettings(Match.Read(),"1 1 20"),"live control round trip");return 0;}
                    }
                }
                return 3;
            } finally {
                if(!p.HasExited) Match.Stop();
                if(p.WaitForExit(13000)){Console.WriteLine("Server exit "+p.ExitCode);Match.Clear();}
                else Console.WriteLine("Still running PID "+p.Id);
            }
        }
    }
}
}
