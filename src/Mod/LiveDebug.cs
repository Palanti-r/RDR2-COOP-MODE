using System;
using System.IO;
using RDR2;
using RDR2.Native;
using RDR2Coop.Net;

namespace RDR2Coop.Mod
{
    // The launcher requests actions; only the game tick calls game natives.
    sealed class LiveDebug
    {
        LiveDebugRequest _request;
        long _nextRead, _lastHeal, _started = LiveDebugConfig.Now;
        bool _previousInvincible, _statusError, _readError;
        string _action = "No action yet";
        public bool Active { get; private set; }

        // Called from the session menu, not a hotkey or a network packet.
        // Only Tick applies the native effects, after rechecking the live room.
        public bool RequestTrainerAction(string ini, TrainerAction action, bool allowed)
        {
            var current = action == TrainerAction.DisableAll ? default(LiveDebugRequest) : LiveDebugConfig.Read(ini);
            if (!current.TryTrainerAction(action, LiveDebugConfig.Now, allowed, out var next)) return false;
            LiveDebugConfig.Save(ini, next);
            _request = next;
            _nextRead = 0;
            return true;
        }

        public void Tick(string ini, long tick, bool localRoom, bool safe, Ped ped, string session)
        {
            bool refresh = tick >= _nextRead;
            if (refresh)
            {
                _nextRead = tick + 1000;
                try { _request = LiveDebugConfig.Read(ini); _readError = false; }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    _request = default;
                    if (!_readError) CoopScript.Log("live debug request: " + ex.Message);
                    _readError = true;
                }
            }

            long now = LiveDebugConfig.Now;
            bool allowed = localRoom && safe;
            bool wanted = _request.GodRequested(now);
            if (allowed && wanted)
            {
                if (!Active)
                {
                    _previousInvincible = PLAYER.GET_PLAYER_INVINCIBLE(Game.Player.Handle);
                    PLAYER.SET_PLAYER_INVINCIBLE(Game.Player.Handle, true);
                    Active = true;
                    CoopScript.Log("live debug: god mode enabled in local test room");
                }
                else PLAYER.SET_PLAYER_INVINCIBLE(Game.Player.Handle, true);
            }
            else Release();

            if (allowed && _request.HealAt >= _started && _request.HealAt > _lastHeal && _request.HealRequested(now))
            {
                _lastHeal = _request.HealAt;
                ENTITY.SET_ENTITY_HEALTH(ped.Handle, ped.MaxHealth, 0);
                _action = "Healed local player";
                CoopScript.Log("live debug: healed local player");
            }
            if (!refresh) return;
            try
            {
                string model = ped != null && ped.Exists() ? "0x" + ENTITY.GET_ENTITY_MODEL(ped.Handle).ToString("X8") : "unavailable";
                LiveDebugConfig.WriteStatus(ini,
                    "Mod: " + BuildInfo.Version + " | Protocol: " + Protocol.Version + "\r\n" + session
                    + "\r\nPlayer model: " + model
                    + "\r\nLocal test room: " + (localRoom ? "yes" : "no")
                    + "\r\nGod mode: " + (Active ? "ACTIVE" : wanted ? "waiting / blocked" : "off")
                    + "\r\nLast action: " + _action
                    + "\r\nUpdated UTC: " + DateTime.UtcNow.ToString("u"));
                _statusError = false;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                if (!_statusError) CoopScript.Log("live debug status: " + ex.Message);
                _statusError = true;
            }
        }

        public void Release()
        {
            if (!Active) return;
            PLAYER.SET_PLAYER_INVINCIBLE(Game.Player.Handle, _previousInvincible);
            Active = false;
            CoopScript.Log("live debug: god mode released");
        }
    }
}
