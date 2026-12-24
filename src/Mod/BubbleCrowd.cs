// The guest's local scenario and population restrictions follow the player.
// These handles are owned by this script and released on every role change.
using System;
using System.Collections.Generic;
using System.Linq;
using RDR2;
using RDR2.Math;
using RDR2.Native;
using RDR2Coop.Net;

namespace RDR2Coop.Mod
{
    sealed class GuestCrowd
    {
        int _volume;
        ulong _block;
        long _nextMove, _nextTrainCheck;
        bool _trainsOff;
        readonly HashSet<int> _stuckTrains = new HashSet<int>();

        public void Tick(Vector3 at, long now)
        {
            if (!_trainsOff) { VEHICLE.SET_RANDOM_TRAINS(false); _trainsOff = true; }
            if (now < _nextMove) return;
            _nextMove = now + 250;
            if (_volume != 0 && VOLUME.DOES_VOLUME_EXIST(_volume))
            {
                VOLUME.SET_VOLUME_COORDS(_volume, at);
                return;
            }
            ReleaseVolume();
            _volume = VOLUME.CREATE_VOLUME_SPHERE(at, new Vector3(0f, 0f, 0f), new Vector3(400f, 400f, 400f));
            if (_volume == 0) { _nextMove = now + 5000; return; }
            POPULATION._ADD_AMBIENT_SPAWN_RESTRICTION(_volume, 0, 0, 0, uint.MaxValue, uint.MaxValue, 0);
            _block = PED._ADD_SCENARIO_BLOCKING_VOLUME(_volume, false, 15);
        }

        void ReleaseVolume()
        {
            if (_block != 0) PED.REMOVE_SCENARIO_BLOCKING_AREA(_block, false);
            _block = 0;
            if (_volume != 0 && VOLUME.DOES_VOLUME_EXIST(_volume))
            {
                POPULATION._REMOVE_AMBIENT_SPAWN_RESTRICTION(_volume);
                VOLUME.DELETE_VOLUME(_volume);
            }
            _volume = 0;
        }

        // keep: our character, the stand-ins and their horses (whatever they ride stays); players: everyone's positions.
        public unsafe void RetireTrains(ICollection<int> keep, IList<Vec3> players, long now)
        {
            if (now < _nextTrainCheck) return;
            _nextTrainCheck = now + 5000;
            var me = Game.Player.Character;
            var ridden = new HashSet<int>(keep.Where(h => h != 0 && Peds.Exists(h)).Select(Peds.VehicleOf).Where(v => v != 0));
            int removed = 0;
            var trains = EntityScan.Vehicles(new[] { me.Position }, 600f).Where(v => Peds.Exists(v) && VEHICLE.IS_THIS_MODEL_A_TRAIN(ENTITY.GET_ENTITY_MODEL(v))).ToList();
            var carriages = new HashSet<int>();
            foreach (int v in trains)
                for (int i = 0, n = VEHICLE._GET_TRAIN_CARRIAGE_TRAILER_NUMBER(v); i < n; i++) { int c = VEHICLE.GET_TRAIN_CARRIAGE(v, i); if (c != 0 && c != v) carriages.Add(c); }
            foreach (int v in trains)   // engines only: deleting one removes its whole train
            {
                if (carriages.Contains(v) || keep.Contains(v) || ENTITY.IS_ENTITY_A_MISSION_ENTITY(v) || ENTITY.IS_ENTITY_ON_SCREEN(v)) continue;
                int driver = VEHICLE.GET_PED_IN_VEHICLE_SEAT(v, -1);
                if (driver != 0 && PED.IS_PED_A_PLAYER(driver)) continue;
                var parts = new List<int> { v };
                for (int i = 0, n = VEHICLE._GET_TRAIN_CARRIAGE_TRAILER_NUMBER(v); i < n; i++) { int c = VEHICLE.GET_TRAIN_CARRIAGE(v, i); if (c != 0) parts.Add(c); }
                // Anyone riding it, or standing on or by it (a flatcar, the platform), keeps it.
                if (parts.Any(c => ridden.Contains(c) || ENTITY.IS_ENTITY_ON_SCREEN(c) || players.Any(p => Vec3.Distance(p, CoopScript.ToNet(Peds.Position(c))) < 60f))) continue;
                if (_stuckTrains.Contains(v)) continue;
                int h = v;
                ENTITY.SET_ENTITY_AS_MISSION_ENTITY(h, true, true);
                VEHICLE.DELETE_MISSION_TRAIN(&h);
                if (!Peds.Exists(v)) { removed++; continue; }
                _stuckTrains.Add(v);   // the game wouldn't let it go: not tried again
                CoopScript.Log($"guest: couldn't remove our train {v} (model {ENTITY.GET_ENTITY_MODEL(v):X8}, mission entity {ENTITY.IS_ENTITY_A_MISSION_ENTITY(v)}, {parts.Count - 1} carriages): left as it is");
            }
            _stuckTrains.RemoveWhere(t => !Peds.Exists(t));
            if (removed > 0) CoopScript.Log($"guest: removed {removed} of our own trains off screen (a linked game outranks us: its trains show here)");
        }

        public void Clear()
        {
            ReleaseVolume();
            if (_trainsOff) VEHICLE.SET_RANDOM_TRAINS(true);
            _trainsOff = false;
            _stuckTrains.Clear();
            _nextMove = _nextTrainCheck = 0;
        }
    }
}
