#pragma semicolon 1
#pragma newdecls required
#include <sourcemod>
#include <sdktools>
#include <l4d_CreateSurvivorBot>

public Plugin myinfo = {name="Eight offline QA", author="Local tests", description="Private loopback campaign checks", version="1"};
int scenario;
public void OnPluginStart()
{
    char host[48];
    GetCommandLineParam("-ip",host,sizeof(host));
    if(!FindCommandLineParam("-eightqa") || !StrEqual(host,"127.0.0.1"))
        SetFailState("QA is only available on loopback.");
}
void SetTest(const char[] name, int value) {
    ConVar cv=FindConVar(name);
    if(cv!=null) cv.IntValue=value;
}
public void OnConfigsExecuted()
{
    SetTest("sv_hibernate_when_empty",0);
    SetTest("sb_all_bot_game",1);
    SetTest("allow_all_bot_survivor_team",1);
    SetTest("director_no_survivor_bots",0);
    SetTest("sb_stop",1);
    SetTest("director_no_specials",1);
    SetTest("director_no_mobs",1);
    if(scenario==0) {
        if(FindCommandLineParam("-pairtests")) ServerCommand("sm plugins load disabled/eight_pairs_test");
        ServerCommand("plugin_print; meta list; sm plugins list; sm plugins load disabled/eight_director_test");
        ServerCommand("sm plugins unload disabled/eight_director_test");
    }
    CreateTimer(1.0, Seed, _, TIMER_FLAG_NO_MAPCHANGE);
    CreateTimer(8.0, Results, _, TIMER_FLAG_NO_MAPCHANGE);
    CreateTimer(15.0, Advance, _, TIMER_FLAG_NO_MAPCHANGE);
}
public Action Seed(Handle timer)
{
    int count;
    for (int i=1;i<=MaxClients;i++)
        if (IsClientInGame(i) && GetClientTeam(i)==2) count++;
    PrintToServer("[Eight QA] Baseline seats before seeding %d",count);
    for(int n=count; n<4; n++) {
        int bot=CreateSurvivorBot();
        PrintToServer("[Eight QA] Seeded base-game slot %d",bot);
    }
    return Plugin_Stop;
}
public Action Results(Handle timer)
{
    PrintToServer("[Eight QA] scenario=%d",scenario);
    if(FindCommandLineParam("-pairtests")) {
        ServerCommand("echo CHECK_SPECIAL_OFF; sm_eight_specials 0; sm_eight_status; echo CHECK_SPECIAL_ON; sm_eight_specials 1");
        if(FindCommandLineParam("-nopairbonus")) ServerCommand("sm_eight_bosses 0");
        ServerCommand("sm_eight_pairs");
        if (FindCommandLineParam("-testfour"))
            ServerCommand(scenario==0 ? "sm_eight_pair_test witch four" : "sm_eight_pair_test tank four");
        else if (FindCommandLineParam("-testloss"))
            ServerCommand(scenario==0 ? "sm_eight_pair_test witch down" : "sm_eight_pair_test tank delay");
        else ServerCommand(scenario==0 ? "sm_eight_pair_test witch" : "sm_eight_pair_test tank");
    }
    ServerCommand("sm_eight_status; sm_eight_cast; sv_lan; sv_force_unreserved; sv_maxplayers; sv_setmax; sm_cvar survivor_limit; l4d_multislots_min_survivors; l4d_multislots_max_survivors; l4d_multislots_saferoom_extra_first_aid; l4d_multislots_finale_extra_first_aid");
    return Plugin_Stop;
}
public Action Advance(Handle timer)
{
    ServerCommand("sm_eight_cast; sm_eight_status; sm_eight_pairs; sm exts list");
    if (!FindCommandLineParam("-singletest") && scenario++ == 0) ServerCommand("changelevel c8m1_apartment");
    else if (FindCommandLineParam("-releaseplugins"))
        ServerCommand("echo EIGHT_QA_END; meta unload 1; quit");
    else ServerCommand("echo EIGHT_QA_END; quit");
    return Plugin_Stop;
}
