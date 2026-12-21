using System;
using System.Net;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using EightLan;
using JoinEight;

static class LanTests {
    static int count;
    static void Test(bool b,string title) {
        if(!b)throw new Exception("Failed "+title);
        count++;
    }
    static void Main(string[] args) {
        IPAddress local=IPAddress.Parse("192.168.12.18"), peer=IPAddress.Parse("192.168.12.101");
        var link=new Link(local,IPAddress.Parse("255.255.255.0"),11);
        Test(link.Broadcast.ToString()=="192.168.12.255","broadcast");
        Test(link.HasPeer(peer),"home peer");
        foreach(string invalid in new[]{"192.168.12.0","192.168.12.255","192.168.13.18","10.0.0.1","100.64.0.1","127.0.0.1","203.0.113.8","::1"})
            Test(!link.HasPeer(IPAddress.Parse(invalid)),"foreign or reserved");
        string nonce=Wire.Id(), id=Wire.Id();
        var ep=new IPEndPoint(peer,Wire.Port);
        string valid=Wire.Prefix+" GAME "+nonce+" "+id+" 1 3";
        byte[] msg=Encoding.ASCII.GetBytes(valid);
        var item=Finder.Offer(link,ep,nonce,msg,msg.Length);
        Test(item!=null && item.Session==id && item.Address==peer.ToString() && item.Title=="No Mercy" && item.Humans==3,"valid");
        Test(Finder.Offer(link,ep,Wire.Id(),msg,msg.Length)==null,"other search");
        Test(Finder.Offer(link,new IPEndPoint(peer,1),nonce,msg,msg.Length)==null,"other port");
        foreach(string bad in new[]{valid+"; quit",valid+"\n",valid.Replace(id,"game"),valid.Replace(" 1 3"," 14 3"),valid.Replace(" 1 3"," 1 9"),valid+" extra",valid.Replace("GAME","JOIN"),"",new string('x',513)}) {
            byte[] b=Encoding.ASCII.GetBytes(bad);
            Test(Finder.Offer(link,ep,nonce,b,b.Length)==null,"invalid reply");
        }
        if(args.Length==1 && args[0]=="--network") {
            var nic=Link.Available().Find(x=>x.Local.ToString().StartsWith("192.168.")) ?? Link.Available()[0];
            var routes=new List<Link>{nic};
            string secret=Guid.NewGuid().ToString("N").Substring(0,24).ToUpperInvariant();
            using(var server=new HomeServer(nic,secret,1,2)) {
                var q=Encoding.ASCII.GetBytes(Wire.Prefix+" FIND "+nonce);
                Test(server.Reply(q,q.Length,nic.Local,nic.Broadcast,nic.Index+1)==null,"other adapter rejected");
                string response=server.Reply(q,q.Length,nic.Local,nic.Broadcast,nic.Index);
                Test(response!=null && !response.Contains(secret),"no code during discovery");
                var games=Finder.Find(routes);
                Game own=Array.Find(games,g=>g.Address==nic.Local.ToString());
                Test(own!=null && own.Title=="No Mercy" && own.Humans==2,"broadcast and response");
                server.Update(1,2);
                var invite=Invite.Parse(Finder.Join(own));
                Test(invite!=null && invite.ConsoleLine()=="setinfo eightkey "+secret+"; connect "+nic.Local+":27185","selected guest ticket");
                server.Update(1,8);
                bool full=false;
                try {Finder.Join(own);}catch(InvalidOperationException e){full=e.Message.Contains("filled");}
                Test(full,"full game refused");
                server.Update(1,2);
                string wrong=Wire.Prefix+" JOIN "+nonce+" "+Wire.Id()+" invalid";
                Test(server.Reply(Encoding.ASCII.GetBytes(wrong),wrong.Length,nic.Local,nic.Local,nic.Index)==null,"stale session");
                Thread.Sleep(3600);
                Test(server.Reply(q,q.Length,nic.Local,nic.Broadcast,nic.Index)==null,"expired");
            }
            using(var server=new HomeServer(nic,secret,0,1)) Test(server.Running,"port released");
        }
        Console.WriteLine("PASS "+count+" LAN checks");
    }
}
