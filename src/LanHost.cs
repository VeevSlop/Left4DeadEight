using System;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Threading;

namespace EightLan {
    // Exists only while an opted-in, non-solo match is reporting READY.
    internal sealed class HomeServer : IDisposable {
        readonly Link link;
        readonly Socket listener;
        readonly string session=Wire.Id(), code;
        readonly Thread worker;
        readonly Stopwatch elapsed=Stopwatch.StartNew();
        long expires;
        volatile string summary;
        volatile bool closed;
        internal static bool Bound(string local) {
            foreach(var ep in System.Net.NetworkInformation.IPGlobalProperties.GetIPGlobalProperties().GetActiveUdpListeners())
                if(ep.Port==Wire.GamePort && (ep.Address.Equals(IPAddress.Any) || ep.Address.ToString()==local))return true;
            return false;
        }
        internal bool Running { get {return !closed && worker.IsAlive;} }
        internal HomeServer(Link local, string invite, int campaign,int humans) {
            if(local==null || !Wire.Key(invite))throw new ArgumentException("Invalid home game.");
            link=local;code=invite;
            Update(campaign,humans);
            listener=new Socket(AddressFamily.InterNetwork,SocketType.Dgram,ProtocolType.Udp);
            try {
                // Receive broadcasts, but check both the Windows interface index and destination.
                listener.ExclusiveAddressUse=true;
                listener.Ttl=1;
                listener.SetSocketOption(SocketOptionLevel.IP,SocketOptionName.PacketInformation,true);
                listener.Bind(new IPEndPoint(IPAddress.Any,Wire.Port));
                listener.ReceiveTimeout=500;
                worker=new Thread(Listen){IsBackground=true,Name="Eight home games"};
                worker.Start();
            } catch {listener.Close();throw;}
        }
        internal void Update(int campaign,int humans) {
            if(campaign<0 || campaign>=14 || humans<0 || humans>8)throw new ArgumentOutOfRangeException();
            summary=campaign+" "+humans;
            Interlocked.Exchange(ref expires,elapsed.ElapsedMilliseconds+3500);
        }
        bool Open {get {return !closed && elapsed.ElapsedMilliseconds<Interlocked.Read(ref expires);}}
        static string Seal(string encoded,string value) {
            if(encoded.Length!=344)return null;
            byte[] modulus=Convert.FromBase64String(encoded);
            if(modulus.Length!=256)return null;
            using(var rsa=new RSACng()) {
                rsa.ImportParameters(new RSAParameters{Modulus=modulus,Exponent=new byte[]{1,0,1}});
                return Convert.ToBase64String(rsa.Encrypt(System.Text.Encoding.ASCII.GetBytes(value),RSAEncryptionPadding.OaepSHA256));
            }
        }
        internal string Reply(byte[] data,int length,IPAddress from,IPAddress destination,int incoming) {
            if(!Open || incoming!=link.Index || !link.HasPeer(from)) return null;
            string[] p=Wire.Read(data,length);
            if(p==null)return null;
            if(p.Length==3 && p[1]=="FIND" &&
                (link.Broadcast.Equals(destination) || link.Local.Equals(destination) || IPAddress.Broadcast.Equals(destination)))
                return Wire.Prefix+" GAME "+p[2]+" "+session+" "+summary;
            // Never release the invite in a discovery response. After a click, only
            // the requesting guest can open the unicast, session-bound reply.
            if(p.Length!=5 || p[1]!="JOIN" || !link.Local.Equals(destination) || p[3]!=session)return null;
            if(summary.EndsWith(" 8",StringComparison.Ordinal))return Wire.Prefix+" FULL "+p[2]+" "+session;
            string box=Seal(p[4],p[2]+" "+session+" "+code);
            return box==null ? null : Wire.Prefix+" TICKET "+p[2]+" "+session+" "+box;
        }
        void Listen() {
            byte[] bytes=new byte[513];
            long second=0;int sent=0;
            try {
                while(!closed) {
                    try {
                        IPPacketInformation info;
                        EndPoint sender=new IPEndPoint(IPAddress.Any,0);
                        SocketFlags flags=SocketFlags.None;
                        int n=listener.ReceiveMessageFrom(bytes,0,bytes.Length,ref flags,ref sender,out info);
                        if(flags!=SocketFlags.None && (flags&SocketFlags.Truncated)!=0)continue;
                        long now=elapsed.ElapsedMilliseconds/1000;
                        if(second!=now){second=now;sent=0;}
                        var peer=(IPEndPoint)sender;
                        if(sent>=32 || peer.Port<1024 || peer.Port==Wire.Port || peer.Port==Wire.GamePort)continue;
                        string reply=Reply(bytes,n,peer.Address,info.Address,info.Interface);
                        if(reply!=null && Open){sent++;Wire.Send(listener,peer,reply);}
                    }catch(FormatException){}catch(CryptographicException){}catch(ArgumentException){}
                     catch(SocketException e) {
                        if(e.SocketErrorCode!=SocketError.TimedOut && e.SocketErrorCode!=SocketError.ConnectionReset &&
                           e.SocketErrorCode!=SocketError.MessageSize && e.SocketErrorCode!=SocketError.NetworkUnreachable)break;
                    }
                }
            } catch(ObjectDisposedException){} finally {closed=true;listener.Dispose();}
        }
        public void Dispose() {
            closed=true;
            listener.Close();
            if(worker.IsAlive) worker.Join(300);
        }
    }
}
