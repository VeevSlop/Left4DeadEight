// Eight co-op. The Director determines whether the first boss exists.
// There is no polling spawn loop and no change to boss health or loot.
#pragma semicolon 1
#pragma newdecls required
#include <sourcemod>
#include <sdktools>
#include <left4dhooks>
#include "eight_strength.inc"

#define WITCH 0
#define TANK 1

bool IsBoss(int entity, int kind)
{
    if (kind == TANK)
        return entity > 0 && entity <= MaxClients && IsClientInGame(entity)
            && GetClientTeam(entity) == 3 && IsPlayerAlive(entity)
            && GetEntProp(entity, Prop_Send, "m_zombieClass") == 8;
    if (entity <= MaxClients || !IsValidEntity(entity))
        return false;
    char cls[32];
    GetEntityClassname(entity, cls, sizeof(cls));
    return StrEqual(cls, "witch") && GetEntProp(entity, Prop_Data, "m_iHealth") > 0;
}

int BossCount(int kind)
{
    int count;
    if (kind == TANK)
    {
        for (int i = 1; i <= MaxClients; i++)
            if (IsBoss(i, TANK)) count++;
    }
    else
    {
        int witch = -1;
        while ((witch = FindEntityByClassname(witch, "witch")) != -1)
            if (IsBoss(witch, WITCH)) count++;
    }
    return count;
}

bool OrdinaryChapter()
{
    char mode[32], map[PLATFORM_MAX_PATH];
    ConVar seats = FindConVar("l4d_multislots_min_survivors");
    if (seats == null || seats.IntValue != 8)
        return false;
    FindConVar("mp_gamemode").GetString(mode, sizeof(mode));
    if (!StrEqual(mode, "coop", false) || L4D_IsMissionFinalMap(true))
        return false;
    GetCurrentMap(map, sizeof(map));
    // Sugar Mill and its return leg, the wedding, and the train-car Tank.
    return !StrEqual(map, "c4m2_sugarmill_a", false) && !StrEqual(map, "c4m3_sugarmill_b", false)
        && !StrEqual(map, "c6m1_riverbank", false) && !StrEqual(map, "c7m1_docks", false);
}

bool ClearCenter(Address area, float point[3])
{
    if (area == Address_Null) return false;
    int flags = L4D_GetNavArea_SpawnAttributes(area);
    if (flags & (NAV_SPAWN_EMPTY | NAV_SPAWN_FINALE | NAV_SPAWN_PLAYER_START |
                 NAV_SPAWN_CHECKPOINT | NAV_SPAWN_NO_MOBS | NAV_SPAWN_RESCUE_VEHICLE |
                 NAV_SPAWN_RESCUE_CLOSET | NAV_SPAWN_NOTHREAT))
        return false;
    int attributes = L4D_GetNavArea_AttributeFlags(area);
    if (attributes & (NAV_BASE_CROUCH | NAV_BASE_JUMP | NAV_BASE_CLIFF | NAV_BASE_OBSTACLE_TOP |
                      NAV_BASE_PLAYERCLIP | NAV_BASE_FLOW_BLOCKED | NAV_BASE_OUTSIDE_WORLD |
                      NAV_BASE_HAS_ELEVATOR | NAV_BASE_MOB_ONLY | NAV_BASE_NAV_BLOCKER))
        return false;
    if (L4D_NavArea_IsBlocked(area, 3, false)) return false;
    L4D_GetNavAreaCenter(area, point);
    point[2] += 5.0;
    float mins[3] = {-24.0, -24.0, 0.0}, maxs[3] = {24.0, 24.0, 88.0};
    Handle trace = TR_TraceHullEx(point, point, mins, maxs, MASK_PLAYERSOLID);
    bool clear = !TR_StartSolid(trace) && !TR_DidHit(trace);
    delete trace;
    if (!clear) return false;

    float eye[3], upper[3];
    upper = point;
    upper[2] += 62.0;
    for (int i = 1; i <= MaxClients; i++)
    {
        if (!IsClientInGame(i) || GetClientTeam(i) != 2 || !IsPlayerAlive(i)) continue;
        GetClientEyePosition(i, eye);
        if (GetVectorDistance(eye, point) < 450.0) return false;
        trace = TR_TraceRayEx(eye, upper, MASK_VISIBLE, RayType_EndPoint);
        bool hidden = TR_DidHit(trace);
        delete trace;
        if (!hidden) return false;
    }
    return true;
}

// Keep the second boss on the same local path. Reject unreachable floors,
// distant detours and overlapping hulls. A failed search leaves a single boss.
bool Companion(float origin[3], float candidate[3])
{
    float probe[3];
    for (int k = 0; k < 36; k++)
    {
        float angle = float(k % 12) * FLOAT_PI / 6.0;
        float radius = 160.0 + float(k / 12) * 128.0;
        probe[0] = origin[0] + radius * Cosine(angle);
        probe[1] = origin[1] + radius * Sine(angle);
        probe[2] = origin[2] + 16.0;
        Address area = L4D_GetNearestNavArea(probe, 92.0, false, false, false, 3);
        if (!ClearCenter(area, candidate)) continue;
        float distance = GetVectorDistance(origin, candidate);
        if (distance < 120.0 || distance > 520.0 || FloatAbs(origin[2] - candidate[2]) > 75.0) continue;
        float travel = L4D2_NavAreaTravelDistance(origin, candidate, false);
        if (travel >= 0.0 && travel <= 760.0)
            return true;
    }
    return false;
}

#if !defined EIGHT_PAIRS_QA
public Plugin myinfo =
{
    name = "Eight campaign boss pairs",
    author = "Left 4 Dead Eight",
    description = "Allow one companion for an isolated campaign Tank or Witch",
    version = "1.0.0"
};

ConVar g_Enable;
bool g_Active, g_Attempted[2], g_Pending;
int g_Generation;

public void OnPluginStart()
{
    if (GetEngineVersion() != Engine_Left4Dead2)
        SetFailState("Requires Left 4 Dead 2.");
    g_Enable = CreateConVar("sm_eight_bosses", "1", "Pair isolated campaign bosses with four to eight survivors standing.", FCVAR_NONE, true, 0.0, true, 1.0);
    g_Enable.AddChangeHook(ToggleChanged);
    RegServerCmd("sm_eight_pairs", Status);
    HookEvent("tank_spawn", BossSpawn);
    HookEvent("witch_spawn", BossSpawn);
    HookEvent("round_start", RoundEvent, EventHookMode_PostNoCopy);
    HookEvent("round_end", RoundEvent, EventHookMode_PostNoCopy);
    HookEvent("map_transition", RoundEvent, EventHookMode_PostNoCopy);
}

void Reset(bool active)
{
    g_Generation++;
    g_Pending = false;
    g_Active = active;
    if (active)
    {
        g_Attempted[WITCH] = false;
        g_Attempted[TANK] = false;
    }
}
public void OnMapStart() { Reset(false); }
public void OnConfigsExecuted() { g_Active = true; }
public void OnMapEnd() { Reset(false); }
public void RoundEvent(Event event, const char[] eventName, bool dontBroadcast)
{
    Reset(StrEqual(eventName, "round_start"));
}
public void ToggleChanged(ConVar setting, const char[] before, const char[] after)
{
    g_Generation++;
    g_Pending = false;
}

// Losing five of the eight seats suppresses new companions. Dead, downed and
// hanging survivors all count as losses until they can help the team again.
bool EnoughStanding(int standing)
{
    return standing >= 4 && standing <= 8;
}

public Action Status(int args)
{
    int standing = EightStanding();
    PrintToServer("[EightPairs] enabled=%d active=%d ordinary=%d tanks=%d witches=%d attempted_tank=%d attempted_witch=%d standing=%d pending=%d enough_standing=%d",
        g_Enable.BoolValue, g_Active, OrdinaryChapter(), BossCount(TANK), BossCount(WITCH),
        g_Attempted[TANK], g_Attempted[WITCH], standing, g_Pending, EnoughStanding(standing));
    return Plugin_Handled;
}

public void BossSpawn(Event event, const char[] eventName, bool dontBroadcast)
{
    int kind = StrEqual(eventName, "tank_spawn") ? TANK : WITCH;
    if (!g_Enable.BoolValue || !g_Active || g_Pending || g_Attempted[kind] || !OrdinaryChapter()) return;
    int standing = EightStanding();
    if (!EnoughStanding(standing))
    {
        PrintToServer("[EightPairs] stage=event standing=%d companion=skipped", standing);
        return;
    }
    int entity = kind == TANK ? GetClientOfUserId(event.GetInt("userid")) : event.GetInt("witchid");
    if (entity <= 0 || !IsValidEntity(entity)) return;
    g_Pending = true;
    DataPack ticket;
    CreateDataTimer(0.25, Pair, ticket, TIMER_FLAG_NO_MAPCHANGE);
    ticket.WriteCell(g_Generation);
    ticket.WriteCell(kind);
    ticket.WriteCell(EntIndexToEntRef(entity));
}

public Action Pair(Handle timer, DataPack ticket)
{
    ticket.Reset();
    if (ticket.ReadCell() != g_Generation) return Plugin_Stop;
    g_Pending = false;
    int kind = ticket.ReadCell();
    int original = EntRefToEntIndex(ticket.ReadCell());
    // The fifth casualty during the grace period cancels the queued companion.
    // Rallying later only affects future boss events. Existing bosses stay.
    if (!g_Enable.BoolValue || !g_Active || g_Attempted[kind] || !OrdinaryChapter()
        || !IsBoss(original, kind) || BossCount(kind) != 1 || BossCount(1 - kind) != 0)
        return Plugin_Stop;
    int standing = EightStanding();
    if (!EnoughStanding(standing))
    {
        PrintToServer("[EightPairs] stage=delay standing=%d companion=skipped", standing);
        return Plugin_Stop;
    }
    if (kind == TANK && (!IsFakeClient(original) || GetClientCount(false) >= MaxClients - 1))
        return Plugin_Stop;
    float origin[3], spot[3], angles[3];
    GetEntPropVector(original, Prop_Send, "m_vecOrigin", origin);
    if (!Companion(origin, spot))
    {
        PrintToServer("[EightPairs] No clear location for a second %s.", kind == TANK ? "Tank" : "Witch");
        return Plugin_Stop;
    }
    // Charge the per-round budget BEFORE the native call. This covers reentrant
    // events, delayed spawn notifications and toggle off/on during the round.
    g_Attempted[kind] = true;
    int added = kind == TANK ? L4D2_SpawnTank(spot, angles) : L4D2_SpawnWitch(spot, angles);
    PrintToServer("[EightPairs] kind=%s original=%d companion=%d separation=%.0f standing=%d",
        kind == TANK ? "tank" : "witch", original, added, GetVectorDistance(origin, spot), standing);
    return Plugin_Stop;
}
#endif
