// Server-side only. The Director still selects spawn times and locations.
#pragma semicolon 1
#pragma newdecls required
#include <sourcemod>
#include <sdktools>
#include <left4dhooks>
#include "eight_strength.inc"

public Plugin myinfo =
{
    name = "Left 4 Dead Eight - Director",
    author = "Left 4 Dead Eight",
    description = "Scale campaign pressure as human and bot survivors fall or return.",
    version = "1.2.0",
    url = ""
};

// The first three values govern commons. Then the total and individual
// special limits. Timers, bosses, health, weapons and supplies are untouched.
#define SPECIAL_CAP 3
char g_Names[][] =
{
    "z_common_limit", "z_mob_spawn_min_size", "z_mob_spawn_max_size",
    "z_minion_limit", "z_smoker_limit", "z_boomer_limit", "z_hunter_limit",
    "z_spitter_limit", "z_jockey_limit", "z_charger_limit"
};
char g_LimitKeys[][] =
{
    "SmokerLimit", "BoomerLimit", "HunterLimit", "SpitterLimit", "JockeyLimit", "ChargerLimit"
};
ConVar g_Director[sizeof(g_Names)], g_Step, g_Mode;
ConVar g_Specials, g_Seats;
char g_Original[sizeof(g_Names)][64];
int g_Baseline[sizeof(g_Names)], g_Written[sizeof(g_Names)];
bool g_Owned[sizeof(g_Names)];
bool g_Configured, g_Playing, g_Finale;
int g_Applied, g_SpecialCap;

public void OnPluginStart()
{
    if (GetEngineVersion() != Engine_Left4Dead2)
        SetFailState("Requires Left 4 Dead 2.");

    g_Mode = FindConVar("mp_gamemode");
    if (g_Mode == null)
        SetFailState("Missing mp_gamemode.");
    for (int i = 0; i < sizeof(g_Names); i++)
    {
        g_Director[i] = FindConVar(g_Names[i]);
        if (g_Director[i] == null)
            SetFailState("Missing %s.", g_Names[i]);
    }
    g_Step = CreateConVar("sm_eight_step", "20",
        "Extra common infected per standing human above four. Zero leaves only the reduction for missing teammates.",
        FCVAR_NONE, true, 0.0, true, 30.0);
    g_Specials = CreateConVar("sm_eight_specials", "1",
        "Raise ordinary special limits when five or more survivors are standing. Zero restores standard limits.",
        FCVAR_NONE, true, 0.0, true, 1.0);
    g_Specials.AddChangeHook(SpecialsChanged);
    RegServerCmd("sm_eight_status", Command_Status, "Show current co-op population settings and a four-to-eight-player preview.");
    HookEvent("round_start", RoundChanged, EventHookMode_PostNoCopy);
    HookEvent("round_end", RoundChanged, EventHookMode_PostNoCopy);
    HookEvent("finale_start", FinaleStarted, EventHookMode_PostNoCopy);
    HookEventEx("gauntlet_finale_start", FinaleStarted, EventHookMode_PostNoCopy);
    // A single timer spans maps and covers deaths, rescues, idle and bot takeovers.
    CreateTimer(1.0, Tick, _, TIMER_REPEAT);
}

public void OnConfigsExecuted()
{
    g_Configured = true;
    g_Playing = true;
    // Also detect a running finale if loaded after the start event.
    if (L4D_HasMapStarted() && L4D_IsMissionFinalMap(true))
        g_Finale = L4D2_GetCurrentFinaleStage() != FINALE_NONE;
    Update();
}

public void SpecialsChanged(ConVar cv, const char[] oldValue, const char[] newValue)
{
    Update();
}

public void FinaleStarted(Event event, const char[] name, bool dontBroadcast)
{
    g_Finale = true;
    Apply(g_Applied);
}

public void RoundChanged(Event event, const char[] name, bool dontBroadcast)
{
    g_Playing = StrEqual(name, "round_start");
    g_Finale = false;
    Apply(0);
}

public void OnMapEnd()
{
    g_Configured = false;
    g_Finale = false;
    Apply(0);
}

public void OnPluginPauseChange(bool paused)
{
    if (paused)
        Apply(0);
}

public void OnPluginEnd()
{
    Apply(0);
}

public void OnClientDisconnect_Post(int client)
{
    // Release changes even if the empty server is about to hibernate.
    Update();
}

public Action Tick(Handle timer)
{
    Update();
    return Plugin_Continue;
}

int CommonShift(int humans, int standing)
{
    if (standing <= 0 || standing > 8 || humans < 0 || humans > standing)
        return 0;
    int increase = humans > 4 ? (humans - 4) * g_Step.IntValue : 0;
    return increase - 5 * (8 - standing);
}

// Zero releases the plugin's overrides and restores the map's own limits.
int SpecialCap(int standing)
{
    if (standing == 8) return 6;
    if (standing == 7) return 5;
    if (standing == 5 || standing == 6) return 4;
    return 0;
}

int Target(int baseline, int bonus)
{
    // Preserve disabled values and avoid multiplying large custom limits.
    if (baseline <= 0 || baseline >= 72)
        return baseline;
    // Round the final positive count so reductions round consistently too.
    int count = (baseline * (100 + bonus) + 50) / 100;
    return count > 72 ? 72 : count;
}

void Update()
{
    if (!g_Configured || !g_Playing)
        return;
    char mode[32];
    g_Mode.GetString(mode, sizeof(mode));
    if (g_Seats == null)
        g_Seats = FindConVar("l4d_multislots_min_survivors");
    if (!StrEqual(mode, "coop", false) || g_Seats == null || g_Seats.IntValue != 8)
    {
        Apply(0);
        return;
    }
    int standing = EightStanding();
    int cap = g_Specials.BoolValue && !g_Finale ? SpecialCap(standing) : 0;
    Apply(CommonShift(EightStanding(true), standing), cap);
}

bool StillOurs(int i)
{
    return g_Owned[i] && g_Director[i].FloatValue == float(g_Written[i]);
}

int DoubleLimit(int value, int maximum)
{
    // Disabled keys and limits already beyond the stock profile stay intact.
    if (value <= 0 || value >= maximum)
        return value;
    return value * 2 > maximum ? maximum : value * 2;
}

void Apply(int bonus, int cap = 0)
{
    if (g_Applied == bonus && g_SpecialCap == cap)
        return;
    for (int i = 0; i < sizeof(g_Names); i++)
    {
        bool special = i >= SPECIAL_CAP;
        if (special ? cap == g_SpecialCap : bonus == g_Applied)
            continue;
        bool enabled = special ? cap != 0 : bonus != 0;
        // Respect external edits. Never use our scaled result as a new baseline.
        if (!StillOurs(i))
        {
            g_Owned[i] = false;
            if (!enabled)
                continue;
            g_Director[i].GetString(g_Original[i], sizeof(g_Original[]));
            g_Baseline[i] = g_Director[i].IntValue;
        }
        int value = g_Baseline[i];
        if (enabled)
            value = special ? DoubleLimit(value, i == SPECIAL_CAP ? cap : 2) : Target(value, bonus);
        if (value == g_Baseline[i])
        {
            if (g_Owned[i])
                g_Director[i].SetString(g_Original[i]);
            g_Owned[i] = false;
        }
        else
        {
            g_Director[i].IntValue = value;
            g_Written[i] = value;
            g_Owned[i] = true;
        }
    }
    if (g_Applied != bonus)
        PrintToServer("[Eight] common target %s%d%%, limit %d, ordinary horde %d-%d", bonus < 0 ? "" : "+", bonus,
            g_Director[0].IntValue, g_Director[1].IntValue, g_Director[2].IntValue);
    if (g_SpecialCap != cap)
        PrintToServer("[Eight] double_specials=%d special_limit=%d", cap == 6, g_Director[SPECIAL_CAP].IntValue);
    g_Applied = bonus;
    g_SpecialCap = cap;
}

// Left4DHooks reports the Director's resolved options. A map can override
// the console variables, so handle its ordinary limits here as well.
// Never replace a disabled value, a boss key or a scripted finale setting.
public Action L4D_OnGetScriptValueInt(const char[] key, int &value)
{
    if (g_SpecialCap == 0 || value <= 0)
        return Plugin_Continue;
    int start = StrContains(key, "cm_") == 0 ? 3 : 0;
    int cap;
    if (StrEqual(key[start], "MaxSpecials"))
    {
        cap = g_Director[SPECIAL_CAP].IntValue;
        // Stock co-op resolves MaxSpecials to two, independently of the
        // server's three-slot limit. Only a full team gets all four.
        if (value == 2 && g_SpecialCap < 6 && cap > 3)
            cap = 3;
    }
    else if (StrEqual(key[start], "DominatorLimit"))
        cap = g_SpecialCap == 6 ? 4 : 3;
    else
    {
        for (int i = 0; i < sizeof(g_LimitKeys); i++)
        {
            if (StrEqual(key[start], g_LimitKeys[i]))
            {
                cap = g_Director[SPECIAL_CAP + 1 + i].IntValue;
                break;
            }
        }
    }
    int target = DoubleLimit(value, cap);
    if (target <= value)
        return Plugin_Continue;
    value = target;
    return Plugin_Handled;
}

int ActiveSpecials()
{
    int alive = 0;
    for (int client = 1; client <= MaxClients; client++)
    {
        if (!IsClientInGame(client) || GetClientTeam(client) != 3 || !IsPlayerAlive(client) ||
            GetEntProp(client, Prop_Send, "m_isGhost") != 0)
            continue;
        int type = GetEntProp(client, Prop_Send, "m_zombieClass");
        if (type >= 1 && type <= 6)
            alive++;
    }
    return alive;
}

public Action Command_Status(int args)
{
    char mode[32];
    g_Mode.GetString(mode, sizeof(mode));
    PrintToServer("[Eight] mode=%s standing=%d standing_humans=%d step=%d target=%s%d%% limit=%d mob=%d-%d",
        mode, EightStanding(), EightStanding(true), g_Step.IntValue, g_Applied < 0 ? "" : "+", g_Applied,
        g_Director[0].IntValue, g_Director[1].IntValue, g_Director[2].IntValue);
    PrintToServer("[Eight] specials_toggle=%d double_specials=%d special_limit=%d active_specials=%d finale=%d",
        g_Specials.BoolValue, g_SpecialCap == 6, g_Director[SPECIAL_CAP].IntValue, ActiveSpecials(), g_Finale);
    if (g_Configured && L4D_HasMapStarted())
        PrintToServer("[Eight] director_max_specials=%d director_dominators=%d",
            L4D2_GetScriptValueInt("MaxSpecials", g_Director[SPECIAL_CAP].IntValue),
            L4D2_GetScriptValueInt("DominatorLimit", 2));
    int base[SPECIAL_CAP];
    for (int i = 0; i < SPECIAL_CAP; i++)
        base[i] = StillOurs(i) ? g_Baseline[i] : g_Director[i].IntValue;
    for (int humans = 4; humans <= 8; humans++)
    {
        int bonus = CommonShift(humans, 8);
        PrintToServer("[Eight] preview humans=%d target=+%d%% limit=%d mob=%d-%d standing=8", humans, bonus,
            Target(base[0], bonus), Target(base[1], bonus), Target(base[2], bonus));
    }
    if (g_Configured)
    {
        SupplyReport("medkits", "weapon_first_aid_kit");
        SupplyReport("pills", "weapon_pain_pills");
        SupplyReport("adrenaline", "weapon_adrenaline");
        SupplyReport("defibs", "weapon_defibrillator");
    }
    return Plugin_Handled;
}

// This map-wide snapshot counts held weapons (including bot inventories) and
// unowned pickups separately. A *_spawn marker is not an extra loose pickup.
void SupplyReport(const char[] label, const char[] classname)
{
    int held = 0, ground = 0, markers = 0, other = 0;
    int entity = -1;
    while ((entity = FindEntityByClassname(entity, classname)) != -1)
    {
        if (!HasEntProp(entity, Prop_Send, "m_hOwnerEntity"))
        {
            other++;
            continue;
        }
        int owner = GetEntPropEnt(entity, Prop_Send, "m_hOwnerEntity");
        if (owner <= 0)
            ground++;
        else if (owner <= MaxClients && IsClientInGame(owner))
            held++;
        else
            other++;
    }
    char spawn[64];
    Format(spawn, sizeof(spawn), "%s_spawn", classname);
    entity = -1;
    while ((entity = FindEntityByClassname(entity, spawn)) != -1)
        markers++;

    PrintToServer("[Eight] supply=%s held=%d ground=%d spawn_points=%d other=%d",
        label, held, ground, markers, other);
}
