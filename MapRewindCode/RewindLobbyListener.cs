using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Multiplayer.Game.Lobby;      // 修复 ILoadRunLobbyPlayer
using MegaCrit.Sts2.Core.Entities.Multiplayer;        // 修复 NetErrorInfo
using Godot;

namespace MapRewind;

public class RewindLobbyListener : ILoadRunLobbyListener
{
    public void PlayerConnected(LoadRunLobbyPlayer player)
    {
        GD.Print($"[MapRewind] Lobby: player {player.id} connected");
    }

    public void RemotePlayerDisconnected(ulong playerId)
    {
        GD.Print($"[MapRewind] Lobby: remote player {playerId} disconnected");
    }

    public Task<bool> ShouldAllowRunToBegin() => Task.FromResult(true);

    public void BeginRun()
    {
        GD.Print("[MapRewind] Lobby: BeginRun called");
    }

    public void PlayerReadyChanged(ulong playerId)
    {
        GD.Print($"[MapRewind] Lobby: player {playerId} ready changed");
    }

    public void LocalPlayerDisconnected(NetErrorInfo info)
    {
        GD.Print("[MapRewind] Lobby: local player disconnected");
    }
}