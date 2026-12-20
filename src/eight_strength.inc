#if defined _eight_strength_included
    #endinput
#endif
#define _eight_strength_included

// "Standing" means available to help the team. A ledge hang can be
// reported independently of incapacitation, so check both flags.
stock int EightStanding(bool humansOnly = false)
{
    int count = 0;
    for (int client = 1; client <= MaxClients; client++)
    {
        if (!IsClientInGame(client) || GetClientTeam(client) != 2 ||
            !IsPlayerAlive(client) || (humansOnly && IsFakeClient(client)))
            continue;
        if (GetEntProp(client, Prop_Send, "m_isIncapacitated") != 0 ||
            GetEntProp(client, Prop_Send, "m_isHangingFromLedge") != 0)
            continue;
        count++;
    }
    return count;
}
