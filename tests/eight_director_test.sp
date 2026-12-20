// Local QA only. No event hooks, player changes or Director writes.
// Replace the roster reads and detach the production plugin's lifecycle.
#pragma semicolon 1
#pragma newdecls required
#include <sourcemod>
#include <sdktools>
#include <left4dhooks>

int g_TestPlayers, g_Present = 8, g_Down, g_Hanging, g_Dead;
bool TestInGame(int slot) { return slot <= g_Present || (slot >= 10 && slot <= 12); }
bool TestFake(int slot) { return slot <= 9 && slot > g_TestPlayers; }
bool TestAlive(int slot) { return slot != 10 && slot != g_Dead; }
int TestTeam(int slot) { return slot == 11 ? 1 : (slot == 12 ? 3 : 2); }
bool TestMapStarted() { return false; }
int TestProp(int slot, PropType prop, const char[] field)
{
    if (prop != Prop_Send)
        SetFailState("Unexpected property source.");
    if (StrEqual(field, "m_isIncapacitated")) return slot == g_Down ? 1 : 0;
    if (StrEqual(field, "m_isHangingFromLedge")) return slot == g_Hanging ? 1 : 0;
    return 0;
}

#define myinfo ProductionInfo
#define OnPluginStart UnusedProductionStart
#define OnConfigsExecuted TestConfigured
#define OnPluginEnd TestUnload
#define OnPluginPauseChange TestPause
#define OnMapEnd TestMapEnd
#define OnClientDisconnect_Post TestDisconnect
#define MaxClients 13
#define IsClientInGame TestInGame
#define IsFakeClient TestFake
#define IsPlayerAlive TestAlive
#define GetClientTeam TestTeam
#define GetEntProp TestProp
#define L4D_HasMapStarted TestMapStarted
#define L4D_OnGetScriptValueInt TestDirectorValue
#include "../src/eight_director.sp"
#undef myinfo
#undef OnPluginStart

public Plugin myinfo =
{
    name = "Left 4 Dead Eight - isolated Director tests",
    author = "Left 4 Dead Eight",
    description = "Synthetic survivors and isolated ConVars for testing.",
    version = "1.0.0",
    url = ""
};

int g_Checks;

void ExpectSpecials(int limit)
{
    g_Checks++;
    bool active = limit > 3;
    if (g_SpecialCap != (active ? limit : 0) || g_Director[SPECIAL_CAP].IntValue != limit)
        SetFailState("QA check %d failed. Expected special_limit=%d.", g_Checks, limit);
    for (int i = SPECIAL_CAP + 1; i < sizeof(g_Names); i++)
        if (g_Director[i].IntValue != (active ? 2 : 1))
            SetFailState("QA check %d failed for %s.", g_Checks, g_Names[i]);
}

void ExpectStrength(int standing, int human, int shift, int cap, int low, int specials, int director)
{
    Update();
    g_Checks++;
    if (EightStanding() != standing || EightStanding(true) != human)
        SetFailState("QA check %d failed. Expected %d standing including %d humans.", g_Checks, standing, human);
    Expect(shift, cap, low, cap);
    ExpectSpecials(specials);
    ExpectKey("MaxSpecials", 2, director);
    ExpectKey("cm_MaxSpecials", 2, director);
    ExpectKey("DominatorLimit", 2, director);
}

void StrengthTransitions()
{
    // A ledge hang with both flags set still removes just one teammate.
    g_Down = 8;
    ExpectStrength(7, 7, 55, 47, 16, 5, 3);
    g_Hanging = 8;
    ExpectStrength(7, 7, 55, 47, 16, 5, 3);
    g_Hanging = 7;
    ExpectStrength(6, 6, 30, 39, 13, 4, 3);
    g_Dead = 6;
    ExpectStrength(5, 5, 5, 32, 11, 4, 3);
    g_Present = 5;
    g_Down = 5;
    ExpectStrength(4, 4, -20, 24, 8, 3, 2);
    g_Present = 8;
    g_Down = g_Hanging = g_Dead = 0;
    ExpectStrength(8, 8, 80, 54, 18, 6, 4);

    // Test bot losses with a single player and no multiplayer boost.
    g_TestPlayers = 1;
    g_Hanging = 8;
    ExpectStrength(7, 1, -5, 29, 10, 5, 3);
    g_Down = 7;
    ExpectStrength(6, 1, -10, 27, 9, 4, 3);
    g_Dead = 6;
    ExpectStrength(5, 1, -15, 26, 9, 4, 3);
    g_Down = g_Hanging = g_Dead = 0;
    g_Present = 4;
    ExpectStrength(4, 1, -20, 24, 8, 3, 2);
    g_Present = 3;
    ExpectStrength(3, 1, -25, 23, 8, 3, 2);
    g_Present = 2;
    ExpectStrength(2, 1, -30, 21, 7, 3, 2);
    g_Present = 1;
    ExpectStrength(1, 1, -35, 20, 7, 3, 2);
    g_Down = 1;
    ExpectStrength(0, 0, 0, 30, 10, 3, 2);
    g_Present = 8;
    ExpectStrength(7, 0, -5, 29, 10, 5, 3);
    g_Down = 0;
    ExpectStrength(8, 1, 0, 30, 10, 6, 4);

    // Special and common host controls stay independent.
    g_TestPlayers = 8;
    g_Step.IntValue = 0;
    g_Dead = 2;
    ExpectStrength(7, 7, -5, 29, 10, 5, 3);
    g_Specials.IntValue = 0;
    ExpectStrength(7, 7, -5, 29, 10, 3, 2);
    g_Specials.IntValue = 1;
    g_Step.IntValue = 20;
    g_Dead = 0;
    ExpectStrength(8, 8, 80, 54, 18, 6, 4);
}

void ExpectKey(const char[] key, int initial, int expected)
{
    g_Checks++;
    int value = initial;
    Action result = TestDirectorValue(key, value);
    if (value != expected || result != (initial == expected ? Plugin_Continue : Plugin_Handled))
        SetFailState("QA check %d failed for %s. Got %d, expected %d.", g_Checks, key, value, expected);
}

void Expect(int bonus, int limit, int low, int high)
{
    g_Checks++;
    if (g_Applied != bonus || g_Director[0].IntValue != limit ||
        g_Director[1].IntValue != low || g_Director[2].IntValue != high)
        SetFailState("QA check %d failed. Got %d%% and %d/%d/%d, expected %d%% and %d/%d/%d.",
            g_Checks, g_Applied, g_Director[0].IntValue, g_Director[1].IntValue, g_Director[2].IntValue,
            bonus, limit, low, high);
}

public void OnPluginStart()
{
    g_Director[0] = CreateConVar("d8_qa_cap", "30");
    g_Director[1] = CreateConVar("d8_qa_low", "10");
    g_Director[2] = CreateConVar("d8_qa_high", "30");
    for (int i = SPECIAL_CAP; i < sizeof(g_Names); i++)
    {
        char name[48];
        Format(name, sizeof(name), "d8_qa_%s", g_Names[i]);
        g_Director[i] = CreateConVar(name, "1");
        g_Director[i].IntValue = i == SPECIAL_CAP ? 3 : 1;
    }
    g_Seats = CreateConVar("d8_qa_seats", "8");
    g_Seats.IntValue = 8;
    g_Specials = CreateConVar("d8_qa_specials", "1");
    g_Specials.IntValue = 1;
    g_Step = CreateConVar("d8_qa_step", "20");
    g_Mode = CreateConVar("d8_qa_mode", "coop");
    g_Step.IntValue = 20;
    g_Mode.SetString("coop");
    g_Director[0].IntValue = 30;
    g_Director[1].IntValue = 10;
    g_Director[2].IntValue = 30;
    TestConfigured();
    ExpectSpecials(6);
    ExpectKey("MaxSpecials", 3, 6);
    ExpectKey("cm_MaxSpecials", 3, 6);
    ExpectKey("DominatorLimit", 2, 4);
    ExpectKey("MaxSpecials", 6, 6);
    ExpectKey("MaxSpecials", 0, 0);
    ExpectKey("DominatorLimit", -1, -1);
    ExpectKey("TankLimit", 1, 1);
    ExpectKey("WitchLimit", 1, 1);
    ExpectKey("SpecialRespawnInterval", 45, 45);
    for (int i = 0; i < sizeof(g_LimitKeys); i++)
        ExpectKey(g_LimitKeys[i], 1, 2);
    g_Seats.IntValue = 4;
    Update();
    ExpectSpecials(3);
    g_Seats.IntValue = 8;
    for (int n = 0; n <= 8; n++)
    {
        g_TestPlayers = n;
        Update();
        if (EightStanding(true) != n || EightStanding() != 8)
            SetFailState("Expected %d standing human survivors and counted %d.", n, EightStanding(true));
        int extras = n <= 4 ? 0 : n - 4;
        Expect(20*extras, 30 + 6*extras, 10 + 2*extras, 30 + 6*extras);
        ExpectSpecials(6);
    }
    StrengthTransitions();
    g_Specials.IntValue = 0;
    Update();
    ExpectSpecials(3);
    ExpectKey("MaxSpecials", 3, 3);
    Expect(80, 54, 18, 54);
    g_Specials.IntValue = 1;
    Update();
    ExpectSpecials(6);
    FinaleStarted(null, "finale_start", false);
    Update();
    ExpectSpecials(3);
    ExpectKey("MaxSpecials", 3, 3);
    RoundChanged(null, "round_start", false);
    Update();
    ExpectSpecials(6);
    Expect(80, 54, 18, 54);
    g_TestPlayers = 6;
    TestDisconnect(7);
    Expect(40, 42, 14, 42);
    g_TestPlayers = 4;
    TestDisconnect(5);
    Expect(0, 30, 10, 30);
    g_TestPlayers = 8;
    g_Step.IntValue = 30;
    Update();
    Expect(120, 66, 22, 66);
    g_Step.IntValue = 0;
    Update();
    Expect(0, 30, 10, 30);
    ExpectSpecials(6);
    g_Step.IntValue = 20;
    Update();
    g_Mode.SetString("versus");
    Update();
    Expect(0, 30, 10, 30);
    ExpectSpecials(3);
    g_Mode.SetString("coop");
    Update();
    RoundChanged(null, "round_end", false);
    Update();
    Expect(0, 30, 10, 30);
    ExpectSpecials(3);
    RoundChanged(null, "round_start", false);
    Update();
    Expect(80, 54, 18, 54);
    TestPause(true);
    Expect(0, 30, 10, 30);
    ExpectSpecials(3);
    TestPause(false);
    Update();
    TestMapEnd();
    Update();
    Expect(0, 30, 10, 30);
    ExpectSpecials(3);
    TestConfigured();
    g_Director[1].IntValue = 7;
    TestUnload();
    Expect(0, 30, 7, 30);
    g_Director[0].IntValue = 45;
    g_Director[1].IntValue = 0;
    g_Director[2].IntValue = 25;
    Update();
    Expect(80, 72, 0, 45);
    TestUnload();
    Expect(0, 45, 0, 25);
    ExpectSpecials(3);
    PrintToServer("[Eight QA] PASS %d checks using synthetic players and scratch ConVars.", g_Checks);
}
