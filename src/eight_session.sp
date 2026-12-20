// Local host controls. Guests need only a current stock Steam client.
// This code is an extra gate for a private network, not a public server.
#pragma semicolon 1
#pragma newdecls required
#include <sourcemod>
#include <sdktools>
#include "eight_strength.inc"

public Plugin myinfo = {name="Eight private session", author="Left 4 Dead Eight",
    description="One-time group invite, server status and normal shutdown", version="1.0"};

char g_Secret[64], g_Status[PLATFORM_MAX_PATH], g_Stop[PLATFORM_MAX_PATH];
bool g_Active;
int g_Attempts;
bool g_Loopback, g_Solo;
char g_LocalIP[64];
char g_Controls[PLATFORM_MAX_PATH];
char g_LastControl[32];
int g_LastCount = -1;

public void OnPluginStart()
{
    char ip[64], keyPath[PLATFORM_MAX_PATH];
    GetCommandLineParam("-ip",ip,sizeof(ip));
    g_Loopback = StrEqual(ip,"127.0.0.1");
    g_Solo = FindCommandLineParam("-eightsolo");
    strcopy(g_LocalIP,sizeof(g_LocalIP),ip);
    BuildPath(Path_SM, g_Status, sizeof(g_Status), "data/eight.status");
    BuildPath(Path_SM, g_Controls, sizeof(g_Controls), "data/eight.control");
    BuildPath(Path_SM, g_Stop, sizeof(g_Stop), "data/eight.stop");
    BuildPath(Path_SM, keyPath, sizeof(keyPath), "data/eight.invite");
    File f = OpenFile(keyPath,"r");
    if (f != null) {
        f.ReadLine(g_Secret, sizeof(g_Secret));
        delete f;
        TrimString(g_Secret);
    }
    if ((!g_Loopback && !g_Solo && strlen(g_Secret)!=24) || (g_Solo && (!ip[0] || StrEqual(ip,"0.0.0.0")))) {
        PrintToServer("[Eight] No private session. Shutting down.");
        ServerCommand("quit");
    }
    CreateTimer(1.0, Report, _, TIMER_REPEAT);
}
public void OnMapStart() {g_Active=false;g_Attempts=0;g_LastCount=-1;g_LastControl[0]=0;}
public void OnConfigsExecuted() {
    g_Active=true;
    if(FindCommandLineParam("-eightdiag")) ServerCommand("exec testdiag");
}
public void OnMapEnd() {g_Active=false;}

bool Allowed(int client)
{
    if (IsFakeClient(client)) return true;
    char value[64];
    if (GetClientIP(client,value,sizeof(value)) && StrEqual(g_LocalIP,value) && (g_Solo || FindCommandLineParam("-eighthost"))) return true;
    if (g_Solo) return false;
    if (g_Loopback && !g_Secret[0]) return true;
    return strlen(g_Secret)==24 && GetClientInfo(client,"eightkey",value,sizeof(value)) && StrEqual(g_Secret,value);
}
void CheckClient(int client) {
    if (!Allowed(client)) {
        PrintToServer("[Eight] Join denied by the private session check.");
        KickClient(client,"Use the current private invite from the host.");
    } else PrintToServer("[Eight] Human connection accepted.");
}
void TestJoin(int client,const char[] stage) {
    if(!FindCommandLineParam("-eightdiag")) return;
    char value[64];
    bool present=GetClientInfo(client,"eightkey",value,sizeof(value));
    PrintToServer("[Eight] %s invite field present=%d length=%d",stage,present,strlen(value));
}
public void OnClientConnected(int client)
{
    if (IsFakeClient(client)) return;
    TestJoin(client,"connected");
    // The transport address is available immediately. Source user info
    // arrives later. Require it for guests once Source has authorized them.
    if (g_Solo || g_Loopback && !g_Secret[0]) CheckClient(client);
}
public void OnClientPutInServer(int client)
{
    if (IsFakeClient(client)) return;
    TestJoin(client,"putinserver");
}
public void OnClientPostAdminCheck(int client)
{
    if (IsFakeClient(client)) return;
    TestJoin(client,"postadmin");
    if (!g_Solo && (!g_Loopback || g_Secret[0])) CheckClient(client);
}
bool Exact(const char[] name,int want)
{
    ConVar cv=FindConVar(name);
    return cv!=null && cv.IntValue==want;
}
bool Loaded(const char[] name)
{
    Handle plug=FindPluginByFile(name);
    return plug!=null && GetPluginStatus(plug)==Plugin_Running;
}
bool CheckSetup()
{
    return Loaded("eight_cast.smx") && Loaded("eight_pairs.smx") && Loaded("eight_director.smx") && Loaded("l4dmultislots.smx")
        && Loaded("left4dhooks.smx") && Loaded("l4d_CreateSurvivorBot.smx")
        && Exact("sv_force_unreserved",1) && Exact("sv_maxplayers",8) && Exact("sv_allow_lobby_connect_only",0)
        && Exact("sv_steam_bypass",0) && Exact("sv_cheats",0)
        && Exact("l4d_multislots_min_survivors",8) && Exact("l4d_multislots_max_survivors",8)
        && Exact("l4d_multislots_spawn_survivors_roundstart",1)
        && Exact("l4d_multislots_forthweapon",0) && Exact("l4d_multislots_fifthweapon",0)
        && Exact("l4d_multislots_saferoom_extra_first_aid",0) && Exact("l4d_multislots_finale_extra_first_aid",0);
}
void Controls()
{
    File f=OpenFile(g_Controls,"r");
    if(f==null) return;
    char line[32], values[3][8];
    f.ReadLine(line,sizeof(line));
    delete f;
    TrimString(line);
    if(StrEqual(line,g_LastControl) || ExplodeString(line," ",values,3,8)!=3) return;
    int bosses, specials, step;
    if(StringToIntEx(values[0],bosses)!=1 || StringToIntEx(values[1],specials)!=1 ||
        StringToIntEx(values[2],step)<1 || bosses<0 || bosses>1 || specials<0 || specials>1 || step<0 || step>30) return;
    ConVar b=FindConVar("sm_eight_bosses"), s=FindConVar("sm_eight_specials"), d=FindConVar("sm_eight_step");
    if (b==null || s==null || d==null) return;
    b.IntValue=bosses;
    s.IntValue=specials;
    d.IntValue=step;
    strcopy(g_LastControl,sizeof(g_LastControl),line);
    PrintToServer("[Eight] Control update. Bosses=%d specials=%d common step=%d",bosses,specials,step);
}
public Action Report(Handle timer)
{
    if (FileExists(g_Stop)) {
        DeleteFile(g_Stop);
        ServerCommand("quit");
        return Plugin_Stop;
    }
    if (!g_Active) return Plugin_Continue;
    Controls();
    char map[64];
    GetCurrentMap(map,sizeof(map));
    int humans,bots,alive,unique;
    bool ids[8];
    for(int i=1;i<=MaxClients;i++) {
        if(!IsClientInGame(i) || GetClientTeam(i)!=2) continue;
        if(IsFakeClient(i)) bots++;
        else {
            humans++;
            if(IsPlayerAlive(i)) alive++;
        }
        int id=GetEntProp(i,Prop_Send,"m_survivorCharacter");
        if(id>=0 && id<8 && !ids[id]) {ids[id]=true; unique++;}
    }
    bool good=CheckSetup();
    if (good) g_Attempts=0; else g_Attempts++;
    File f=OpenFile(g_Status,"w");
    if(f!=null) {
        f.WriteLine("%s %s %d %d %d %d %s %d %d",good?"READY":"CHECK",map,humans,bots,unique,alive,g_LastControl,EightStanding(),FindConVar("z_minion_limit").IntValue);
        delete f;
    }
    if(g_LastCount!=humans) {
        PrintToServer("[Eight] setup=%d map=%s humans=%d bots=%d",good,map,humans,bots);
        g_LastCount=humans;
    }
    if(g_Attempts>=15 && !FindCommandLineParam("-eightqa")) {
        PrintToServer("[Eight] Incompatible server setup. Closing.");
        ServerCommand("quit");
        return Plugin_Stop;
    }
    return Plugin_Continue;
}
