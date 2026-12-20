// Isolated test. Include just the production placement and count helpers.
// The separately loaded production plugin must handle the real spawn event.
#define EIGHT_PAIRS_QA
#include "../src/eight_pairs.sp"

public Plugin myinfo =
{
    name = "Eight boss QA",
    author = "Local tests",
    description = "One loopback boss seed per map",
    version = "1.0.0"
};

bool g_Used;
int g_Kind, g_Expected, g_Standing;

public void OnPluginStart()
{
    char ip[48];
    GetCommandLineParam("-ip", ip, sizeof(ip));
    if (!FindCommandLineParam("-eightqa") || !FindCommandLineParam("-nomaster") || !StrEqual(ip, "127.0.0.1"))
        SetFailState("Requires isolated loopback QA.");
    RegServerCmd("sm_eight_pair_test", Test, "sm_eight_pair_test witch|tank [down|delay|four]");
}
public void OnMapStart() { g_Used = false; }

bool Isolated()
{
    int bots;
    for (int i = 1; i <= MaxClients; i++)
    {
        if (!IsClientConnected(i)) continue;
        if (!IsFakeClient(i)) return false;
        if (IsClientInGame(i) && GetClientTeam(i) == 2) bots++;
    }
    // sv_lan governs Steam authentication. The rehearsal binds to loopback
    // with -nomaster and checks for zero humans even in authenticated mode.
    return bots == 8;
}

// Real bot losses in a throwaway round. Only touch the required number of
// standing bots and never a human, team 4 actor, or an infected bot.
void ReduceRoster()
{
    if (!Isolated() || (g_Standing != 3 && g_Standing != 4)) return;
    int remaining = EightStanding() - g_Standing;
    for (int i = MaxClients; i > 0 && remaining > 0; i--)
    {
        if (!IsClientInGame(i) || !IsFakeClient(i) || GetClientTeam(i) != 2 || !IsPlayerAlive(i) ||
            GetEntProp(i, Prop_Send, "m_isIncapacitated") || GetEntProp(i, Prop_Send, "m_isHangingFromLedge"))
            continue;
        ForcePlayerSuicide(i);
        remaining--;
        PrintToServer("[EightPairs QA] bot_lost=%d standing=%d", i, EightStanding());
    }
}

public Action CheckReplacements(Handle timer)
{
    // One bounded correction before the production timer. Later replacements
    // fail the live count checks rather than being hidden by continuous resets.
    if (EightStanding() > g_Standing) ReduceRoster();
    return Plugin_Stop;
}

public Action DelayedLoss(Handle timer)
{
    ReduceRoster();
    ServerCommand("sm_eight_pairs");
    return Plugin_Stop;
}

bool FindSeed(float spot[3])
{
    ArrayList areas = new ArrayList();
    L4D_GetAllNavAreas(areas);
    float test[3];
    bool ok;
    int tries;
    for (int i = 0; i < areas.Length && tries < 96; i++)
    {
        Address area = view_as<Address>(areas.Get(i));
        if (area == Address_Null) continue;
        float flow = L4D2Direct_GetTerrorNavAreaFlow(area);
        if (flow < 950.0 || flow > 3200.0 || !ClearCenter(area, spot)) continue;
        tries++;
        if (Companion(spot, test))
        {
            ok = true;
            break;
        }
    }
    PrintToServer("[EightPairs QA] areas=%d candidates=%d seed_ok=%d", areas.Length, tries, ok);
    delete areas;
    return ok;
}

public Action Test(int args)
{
    char kind[16], scenario[16];
    GetCmdArg(1, kind, sizeof(kind));
    if (args == 2) GetCmdArg(2, scenario, sizeof(scenario));
    bool down = StrEqual(scenario, "down");
    bool delayed = StrEqual(scenario, "delay");
    bool four = StrEqual(scenario, "four");
    ConVar enabled = FindConVar("sm_eight_bosses");
    if (args > 2 || (args == 2 && !down && !delayed && !four) || g_Used || enabled == null ||
        !OrdinaryChapter() || !Isolated() || EightStanding() != 8 ||
        BossCount(TANK) || BossCount(WITCH) || (!StrEqual(kind, "witch") && !StrEqual(kind, "tank")))
    {
        PrintToServer("[EightPairs QA] Skipped. Requires empty loopback session, eight survivors, zero bosses and an ordinary map.");
        return Plugin_Handled;
    }
    g_Used = true;
    g_Kind = StrEqual(kind, "tank") ? TANK : WITCH;
    g_Standing = four ? 4 : ((down || delayed) ? 3 : 8);
    g_Expected = enabled.BoolValue && (four || (!down && !delayed)) ? 2 : 1;
    float seed[3], angle[3];
    if (!FindSeed(seed)) return Plugin_Handled;
    if (down || four)
    {
        ReduceRoster();
        if (EightStanding() != g_Standing)
        {
            PrintToServer("[EightPairs QA] result=FAIL before seed standing=%d expected=%d", EightStanding(), g_Standing);
            return Plugin_Handled;
        }
    }
    int original = g_Kind == TANK ? L4D2_SpawnTank(seed, angle) : L4D2_SpawnWitch(seed, angle);
    if (delayed) CreateTimer(0.10, DelayedLoss, _, TIMER_FLAG_NO_MAPCHANGE);
    if (g_Standing < 8) CreateTimer(0.17, CheckReplacements, _, TIMER_FLAG_NO_MAPCHANGE);
    PrintToServer("[EightPairs QA] kind=%s enabled=%d original=%d standing=%d delayed=%d",
        kind, enabled.BoolValue, original, EightStanding(), delayed);
    ServerCommand("sm_eight_pairs");
    CreateTimer(1.5, Report, 15, TIMER_FLAG_NO_MAPCHANGE);
    CreateTimer(4.0, Report, 40, TIMER_FLAG_NO_MAPCHANGE);
    return Plugin_Handled;
}
public Action Report(Handle timer, int tenths)
{
    int alive = BossCount(g_Kind);
    int other = BossCount(1 - g_Kind);
    int standing = EightStanding();
    bool passed = alive == g_Expected && other == 0 && Isolated() && standing == g_Standing;
    PrintToServer("[EightPairs QA] kind=%s t=%.1f live=%d other=%d expected=%d result=%s standing=%d",
        g_Kind == TANK ? "tank" : "witch", tenths / 10.0, alive, other, g_Expected,
        passed ? "PASS" : "FAIL", standing);
    ServerCommand("sm_eight_pairs");
    return Plugin_Stop;
}
