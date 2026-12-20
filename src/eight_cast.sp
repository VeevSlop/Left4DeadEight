// Server-side campaign roster. The game and MultiSlots own the bots, inventory,
// life state, and team changes. Only playable survivor identities are assigned here.
#pragma semicolon 1
#pragma newdecls required
#include <sourcemod>
#include <sdktools>

// Optional when the campaign is one of the stock maps. No include pack needed.
native int L4D2_GetSurvivorSetMod();

public Plugin myinfo =
{
    name = "Eight Cast",
    author = "Left 4 Dead Eight",
    description = "Keeps the two survivor groups distinct in campaign co-op",
    version = "1.0.0"
};

#define HEROES 8
#define SURVIVORS 2
static const char g_Names[HEROES][] =
{
    "Nick", "Rochelle", "Coach", "Ellis", "Bill", "Zoey", "Francis", "Louis"
};
static const char g_Models[HEROES][] =
{
    "models/survivors/survivor_gambler.mdl",
    "models/survivors/survivor_producer.mdl",
    "models/survivors/survivor_coach.mdl",
    "models/survivors/survivor_mechanic.mdl",
    "models/survivors/survivor_namvet.mdl",
    "models/survivors/survivor_teenangst.mdl",
    "models/survivors/survivor_biker.mdl",
    "models/survivors/survivor_manager.mdl"
};

// Each row maps the network character number to our model index.
// Original campaigns use Louis before Francis. Their last four IDs have no
// native sequel portraits, so we reserve them in sequel order on the server.
static const int g_ById[2][HEROES] =
{
    {4, 5, 7, 6, 0, 1, 2, 3},
    {0, 1, 2, 3, 4, 5, 6, 7}
};

ConVar g_Mode;
int g_Previous[MAXPLAYERS + 1];
bool g_CheckName[MAXPLAYERS + 1];
bool g_Ready;
bool g_RoundOver;
float g_After;

public APLRes AskPluginLoad2(Handle myself, bool late, char[] error, int maxlen)
{
    if (GetEngineVersion() != Engine_Left4Dead2)
    {
        strcopy(error, maxlen, "Eight Cast requires Left 4 Dead 2.");
        return APLRes_SilentFailure;
    }
    MarkNativeAsOptional("L4D2_GetSurvivorSetMod");
    return APLRes_Success;
}

public void OnPluginStart()
{
    g_Mode = FindConVar("mp_gamemode");
    if (g_Mode == null)
        SetFailState("The game mode is unavailable.");

    RegServerCmd("sm_eight_cast", ShowCast, "Print survivor models and character IDs.");
    HookEvent("player_bot_replace", Handoff);
    HookEvent("bot_player_replace", Handoff);
    HookEvent("round_start", TrackRound, EventHookMode_PostNoCopy);
    HookEvent("round_end", TrackRound, EventHookMode_PostNoCopy);
    HookEvent("map_transition", TrackRound, EventHookMode_PostNoCopy);
}

bool Campaign()
{
    char mode[32];
    g_Mode.GetString(mode, sizeof(mode));
    return StrEqual(mode, "coop", false);
}

int SurvivorSet()
{
    if (GetFeatureStatus(FeatureType_Native, "L4D2_GetSurvivorSetMod") == FeatureStatus_Available)
    {
        int current = L4D2_GetSurvivorSetMod();
        if (current == 1 || current == 2)
            return current;
    }
    char map[PLATFORM_MAX_PATH];
    GetCurrentMap(map, sizeof(map));
    if (map[0] != 'c' && map[0] != 'C')
        return 0;
    int campaign;
    int digits = StringToIntEx(map[1], campaign);
    if (digits < 1 || digits > 2 || (map[digits + 1] != 'm' && map[digits + 1] != 'M'))
        return 0;
    if (campaign >= 7 && campaign <= 12 || campaign == 14)
        return 1;
    if (campaign >= 1 && campaign <= 6 || campaign == 13)
        return 2;
    return 0;
}

public void OnMapStart()
{
    for (int i = 1; i <= MaxClients; i++)
        g_Previous[i] = -1;

    g_RoundOver = false;
    g_Ready = false;
    g_After = GetGameTime() + 0.5;
    if (Campaign())
        PrepareModels();
    CreateTimer(0.75, Scan, _, TIMER_REPEAT | TIMER_FLAG_NO_MAPCHANGE);
}

void PrepareModels()
{
    for (int i = 0; i < HEROES; i++)
    {
        if (PrecacheModel(g_Models[i], true) <= 0)
            SetFailState("Could not precache %s", g_Models[i]);
    }
    g_Ready = true;
}

public void OnClientConnected(int client)
{
    g_Previous[client] = -1;
    g_CheckName[client] = true;
}

public void TrackRound(Event event, const char[] eventName, bool dontBroadcast)
{
    g_RoundOver = !StrEqual(eventName, "round_start");
    g_After = GetGameTime() + 0.5;
}

// Move the remembered role with the body, including AFK and rejoin. Delaying
// the next scan lets the game finish removing the outgoing player or bot.
public void Handoff(Event event, const char[] eventName, bool dontBroadcast)
{
    if (!Campaign())
        return;
    bool toBot = StrEqual(eventName, "player_bot_replace");
    int human = GetClientOfUserId(event.GetInt("player"));
    int bot = GetClientOfUserId(event.GetInt("bot"));
    int from = toBot ? human : bot;
    int to = toBot ? bot : human;
    if (!to || !IsClientInGame(to) || GetClientTeam(to) != SURVIVORS)
        return;
    g_Previous[to] = from > 0 ? g_Previous[from] : -1;
    g_CheckName[to] = toBot;
    if (from > 0)
        g_Previous[from] = -1;
    g_After = GetGameTime() + 0.35;
}

bool Survivor(int client)
{
    return IsClientInGame(client) && !IsClientInKickQueue(client)
        && GetClientTeam(client) == SURVIVORS;
}

int Identify(const char[] model)
{
    for (int hero = 0; hero < HEROES; hero++)
        if (StrEqual(model, g_Models[hero], false))
            return hero;
    return -1;
}

int WireId(int set, int hero)
{
    for (int id = 0; id < HEROES; id++)
        if (g_ById[set - 1][id] == hero)
            return id;
    return -1;
}

public Action Scan(Handle timer)
{
    if (!Campaign() || g_RoundOver || GetGameTime() < g_After)
        return Plugin_Continue;
    int set = SurvivorSet();
    if (!set)
        return Plugin_Continue;
    if (!g_Ready)
        PrepareModels();

    int roster[HEROES], count;
    for (int i = 1; i <= MaxClients; i++)
    {
        if (!Survivor(i))
        {
            g_Previous[i] = -1;
            continue;
        }
        if (count == HEROES)
            return Plugin_Continue;  // transient overlap during a transfer
        roster[count++] = i;
    }

    // Plan every seat before writing. Existing identities have priority, then
    // new human models, then the bots. A dead survivor keeps a reserved role.
    int assigned[HEROES], visible[HEROES];
    bool taken[HEROES];
    char model[PLATFORM_MAX_PATH];
    for (int i = 0; i < count; i++)
    {
        GetClientModel(roster[i], model, sizeof(model));
        visible[i] = Identify(model);
        assigned[i] = -1;
    }
    for (int pass = 0; pass < 4; pass++)
    {
        for (int i = 0; i < count; i++)
        {
            int client = roster[i];
            if (assigned[i] >= 0 || IsFakeClient(client) != ((pass % 2) == 1))
                continue;
            int hero = pass < 2 ? g_Previous[client] : visible[i];
            if (hero >= 0 && !taken[hero])
            {
                assigned[i] = hero;
                taken[hero] = true;
            }
        }
    }
    for (int i = 0; i < count; i++)
    {
        if (assigned[i] >= 0)
            continue;
        for (int id = 0; id < HEROES; id++)
        {
            int hero = g_ById[set - 1][id];
            if (!taken[hero])
            {
                assigned[i] = hero;
                taken[hero] = true;
                break;
            }
        }
    }

    for (int i = 0; i < count; i++)
    {
        int client = roster[i];
        int hero = assigned[i];
        if (hero < 0 || !Survivor(client))
            continue;
        bool newSeat = (g_Previous[client] != hero);
        g_Previous[client] = hero;
        if (!IsPlayerAlive(client))
            continue;  // never rewrite a corpse or interfere with defibrillation
        int number = WireId(set, hero);
        bool changed = GetEntProp(client, Prop_Send, "m_survivorCharacter") != number;
        if (changed)
            SetEntProp(client, Prop_Send, "m_survivorCharacter", number);
        if (visible[i] != hero)
            SetEntityModel(client, g_Models[hero]);
        if (IsFakeClient(client) && (g_CheckName[client] || newSeat || changed || visible[i] != hero))
        {
            g_CheckName[client] = false;
            char current[MAX_NAME_LENGTH];
            GetClientName(client, current, sizeof(current));
            if (!StrEqual(current, g_Names[hero]))
                SetClientName(client, g_Names[hero]);
        }
    }
    return Plugin_Continue;
}

// Independent observation of the actual roster, including empty servers and
// dead survivors. No client names or account identifiers are written here.
public Action ShowCast(int args)
{
    char map[PLATFORM_MAX_PATH], mode[32], model[PLATFORM_MAX_PATH], name[16];
    GetCurrentMap(map, sizeof(map));
    g_Mode.GetString(mode, sizeof(mode));
    int set = Campaign() ? SurvivorSet() : 0;
    bool seenHero[HEROES], seenId[HEROES];
    int ids, unique, matched, bots, humans, botsAlive, humansAlive;
    for (int client = 1; client <= MaxClients; client++)
    {
        if (!Survivor(client))
            continue;
        bool bot = IsFakeClient(client);
        bool alive = IsPlayerAlive(client);
        if (bot)
        {
            bots++;
            if (alive) botsAlive++;
        }
        else
        {
            humans++;
            if (alive) humansAlive++;
        }
        GetClientModel(client, model, sizeof(model));
        int hero = Identify(model);
        int id = GetEntProp(client, Prop_Send, "m_survivorCharacter");
        if (hero >= 0)
        {
            strcopy(name, sizeof(name), g_Names[hero]);
            if (!seenHero[hero]) unique++;
            seenHero[hero] = true;
        }
        else
            strcopy(name, sizeof(name), "Unknown");
        if (id >= 0 && id < HEROES)
        {
            if (!seenId[id]) ids++;
            seenId[id] = true;
            if (set && g_ById[set - 1][id] == hero) matched++;
        }
        PrintToServer("[EightCast] slot=%d role=%s alive=%d id=%d name=%s model=%s",
            client, bot ? "bot" : "human", alive, id, name, model);
    }
    PrintToServer("[EightCast] map=%s mode=%s set=%d total=%d humans=%d bots=%d unique=%d unique_ids=%d matched=%d humans_alive=%d humans_dead=%d bots_alive=%d bots_dead=%d",
        map, mode, set, humans + bots, humans, bots, unique, ids, matched,
        humansAlive, humans - humansAlive, botsAlive, bots - botsAlive);
    return Plugin_Handled;
}
