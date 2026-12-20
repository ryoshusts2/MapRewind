using HarmonyLib;
using MegaCrit.Sts2.Core.Multiplayer;

namespace MapRewind;

public static class RewindState
{
    public static bool IsRewinding = false;
}

[HarmonyPatch(typeof(NetHostGameService), "Disconnect")]
public static class NetHostDisconnectPatch
{
    [HarmonyPrefix]
    public static bool Prefix() => !RewindState.IsRewinding;
}

[HarmonyPatch(typeof(NetClientGameService), "Disconnect")]
public static class NetClientDisconnectPatch
{
    [HarmonyPrefix]
    public static bool Prefix() => !RewindState.IsRewinding;
}