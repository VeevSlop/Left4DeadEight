using System;
using System.Collections.Generic;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;

namespace EightLan {
    // One link only. Virtual networks and unusual adapters can use a private invitation.
    internal sealed class Link {
        internal readonly IPAddress Local, Broadcast;
        internal readonly int Index;
        readonly uint mask, network;

        static uint Number(IPAddress ip) {
            byte[] b=ip.GetAddressBytes();
            return ((uint)b[0]<<24)|((uint)b[1]<<16)|((uint)b[2]<<8)|b[3];
        }
        static IPAddress Address(uint n) {
            return new IPAddress(new byte[]{(byte)(n>>24),(byte)(n>>16),(byte)(n>>8),(byte)n});
        }
        internal static bool Home(IPAddress ip) {
            if(ip==null || ip.AddressFamily!=AddressFamily.InterNetwork)return false;
            byte[] a=ip.GetAddressBytes();
            return a[0]==10 || (a[0]==172 && a[1]>=16 && a[1]<=31) || (a[0]==192 && a[1]==168);
        }
        internal Link(IPAddress ip, IPAddress netmask, int index) {
            Local=ip; Index=index;
            mask=Number(netmask); network=Number(ip)&mask; Broadcast=Address(network|~mask);
        }
        internal bool HasPeer(IPAddress ip) {
            if(!Home(ip))return false;
            uint a=Number(ip);
            return (a&mask)==network && a!=network && !ip.Equals(Broadcast);
        }
        internal static List<Link> Available() {
            var result=new List<Link>();
            foreach(var nic in NetworkInterface.GetAllNetworkInterfaces()) {
                if(nic.OperationalStatus!=OperationalStatus.Up ||
                   (nic.NetworkInterfaceType!=NetworkInterfaceType.Ethernet &&
                    nic.NetworkInterfaceType!=NetworkInterfaceType.Wireless80211 &&
                    nic.NetworkInterfaceType!=NetworkInterfaceType.GigabitEthernet))continue;
                try {
                    var props=nic.GetIPProperties();
                    var v4=props.GetIPv4Properties();
                    if(v4==null)continue;
                    foreach(var address in props.UnicastAddresses) {
                        if(!Home(address.Address) || address.IPv4Mask==null)continue;
                        uint m=Number(address.IPv4Mask);
                        if(m<0xff000000u || m>0xfffffffcu || ((~m)&(~m+1u))!=0)continue;
                        Link link=new Link(address.Address,address.IPv4Mask,v4.Index);
                        if(Home(link.Broadcast) && Home(Address(link.network)) &&
                            !link.Local.Equals(link.Broadcast) && Number(link.Local)!=link.network)
                            result.Add(link);
                    }
                } catch(NetworkInformationException) {} catch(NotSupportedException) {}
            }
            return result;
        }
        internal static Link At(string local) {
            return Available().Find(l=>l.Local.ToString()==local);
        }
    }

    internal static class Wire {
        internal const int Port=27186, GamePort=27185;
        internal const string Prefix="L4D8.1";
        internal static string Id() {return Guid.NewGuid().ToString("N");}
        internal static bool ValidId(string s) {
            return s!=null && s.Length==32 && Regex.IsMatch(s,@"\A[0-9a-f]{32}\z");
        }
        internal static bool Key(string s) {
            return s!=null && s.Length==24 && Regex.IsMatch(s,@"\A[A-F0-9]{24}\z");
        }
        internal static string[] Read(byte[] bytes, int count) {
            if(count<1 || count>512 || count>bytes.Length)return null;
            for(int i=0;i<count;i++)if(bytes[i]<32 || bytes[i]>126)return null;
            var parts=Encoding.ASCII.GetString(bytes,0,count).Split(' ');
            return parts.Length>=3 && parts[0]==Prefix && ValidId(parts[2]) ? parts:null;
        }
        internal static void Send(Socket sock, EndPoint to, string message) {
            sock.SendTo(Encoding.ASCII.GetBytes(message),to);
        }
        internal static Socket Client(Link link) {
            var s=new Socket(AddressFamily.InterNetwork,SocketType.Dgram,ProtocolType.Udp);
            try {
                s.Ttl=1;
                s.Bind(new IPEndPoint(link.Local,0));
                return s;
            }catch{s.Close();throw;}
        }
    }
}
