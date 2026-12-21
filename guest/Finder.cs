using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace EightLan {
    internal sealed class Game {
        internal readonly string Address, Title, Session;
        internal readonly int Humans;
        internal readonly Link Route;
        internal Game(Link route,IPAddress host,string title,string session,int humans) {
            Address=host.ToString();Title=title;Session=session;Humans=humans;Route=route;
        }
    }
    internal static class Finder {
        static readonly string[] Names={"Dead Center","No Mercy","Dark Carnival","Swamp Fever","Hard Rain","The Parish",
            "The Passing","The Sacrifice","Crash Course","Death Toll","Dead Air","Blood Harvest","Cold Stream","The Last Stand"};
        internal static Game Offer(Link link,IPEndPoint source,string nonce,byte[] data,int n) {
            if(source.Port!=Wire.Port || !link.HasPeer(source.Address))return null;
            var p=Wire.Read(data,n);
            int map,people;
            if(p==null || p.Length!=6 || p[1]!="GAME" || p[2]!=nonce || !Wire.ValidId(p[3]) ||
               !Int32.TryParse(p[4],out map) || map<0 || map>=Names.Length ||
               !Int32.TryParse(p[5],out people) || people<0 || people>8)return null;
            return new Game(link,source.Address,Names[map],p[3],people);
        }
        internal static Task<Game[]> FindAsync(){return Task.Run(()=>Find(Link.Available()));}
        internal static Game[] Find(List<Link> links) {
            var games=new SortedDictionary<string,Game>(StringComparer.Ordinal);
            var sockets=new Dictionary<Socket,Link>();
            string nonce=Wire.Id();
            try {
                foreach(Link link in links){
                    Socket s=null;
                    try {
                        s=Wire.Client(link);s.EnableBroadcast=true;
                        Wire.Send(s,new IPEndPoint(link.Broadcast,Wire.Port),Wire.Prefix+" FIND "+nonce);
                        sockets.Add(s,link);
                    }catch(SocketException){if(s!=null)s.Dispose();}
                }
                var time=Stopwatch.StartNew();
                var packet=new byte[513];
                while(sockets.Count>0 && time.ElapsedMilliseconds<950 && games.Count<32) {
                    var ready=new List<Socket>(sockets.Keys);
                    Socket.Select(ready,null,null,90000);
                    foreach(Socket s in ready){
                        try {
                            EndPoint from=new IPEndPoint(IPAddress.Any,0);
                            int n=s.ReceiveFrom(packet,ref from);
                            Game g=Offer(sockets[s],(IPEndPoint)from,nonce,packet,n);
                            if(g!=null)games[g.Address]=g;
                        }catch(SocketException){sockets.Remove(s);s.Dispose();}
                    }
                }
            }finally{foreach(var s in sockets.Keys)s.Dispose();}
            return new List<Game>(games.Values).ToArray();
        }
        internal static Task<string> JoinAsync(Game game) {return Task.Run(()=>Join(game));}
        internal static string Join(Game game) {
            IPAddress host=IPAddress.Parse(game.Address);
            if(!game.Route.HasPeer(host) || !Wire.ValidId(game.Session) || game.Humans>=8)
                throw new InvalidOperationException("Choose an available game on your home network.");
            string nonce=Wire.Id();
            try {
                using(var rsa=new RSACng(2048))
                using(var sock=Wire.Client(game.Route)){
                    string request=Wire.Prefix+" JOIN "+nonce+" "+game.Session+" "+Convert.ToBase64String(rsa.ExportParameters(false).Modulus);
                    sock.Connect(host,Wire.Port);
                    sock.ReceiveTimeout=1200;
                    byte[] b=new byte[513];
                    for(int i=0;i<3;i++) {
                        sock.Send(Encoding.ASCII.GetBytes(request));
                        int n;
                        try {n=sock.Receive(b);}catch(SocketException){continue;}
                        string[] p=Wire.Read(b,n);
                        if(p==null || p.Length<4 || p[2]!=nonce || p[3]!=game.Session)continue;
                        if(p[1]=="FULL")throw new InvalidOperationException("The game filled up. Wait for a free spot.");
                        if(p.Length!=5 || p[1]!="TICKET" || p[4].Length!=344)continue;
                        string[] ticket=Encoding.ASCII.GetString(rsa.Decrypt(Convert.FromBase64String(p[4]),RSAEncryptionPadding.OaepSHA256)).Split(' ');
                        if(ticket.Length==3 && ticket[0]==nonce && ticket[1]==game.Session && Wire.Key(ticket[2]))
                            return "setinfo eightkey "+ticket[2]+"; connect "+host+":"+Wire.GamePort;
                    }
                }
            }catch(SocketException){}catch(FormatException){}catch(CryptographicException){}
            throw new InvalidOperationException("The host stopped sharing or restarted. Refresh the list or paste a new invite.");
        }
    }
}
