using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using RDR2.Native;
using RDR2Coop.Net;
using Vector3 = RDR2.Math.Vector3;

namespace RDR2Coop.Mod
{
    public partial class CoopScript
    {
        sealed class Observer
        {
            public byte Id;
            public int Source, Actor;
            public uint Model;
            public bool Shown;
        }

        internal static readonly HashSet<int> ObserverActors = new HashSet<int>();
        readonly List<Observer> _observers = new List<Observer>();
        bool _showObservers, _observersChecked, _observerPlaced;
        int _observerScene, _observerHost;
        long _observerStart, _observerPlacedAt;
        Vector3 _observerOrigin;

        void ToggleObservers()
        {
            _showObservers = !_showObservers;
            if (!_showObservers) ClearObservers();
            try
            {
                Ini.Set(_iniPath, "Gameplay", new Dictionary<string, string> {
                    { "CutsceneObservers", _showObservers ? "Yes" : "No" }
                });
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                Log("observer setting save failed: " + ex.Message);
                Say("Co-op: observer preference changed for this session only.");
            }
        }

        bool ObserverSource(byte id, out int source, long now)
        {
            source = 0;
            if (!_remotes.TryGetValue(id, out var r) || !r.HasLast || r.Puppet == null || !r.Puppet.Exists) return false;
            source = r.Puppet.Handle;
            return SceneObserverRules.Eligible(r.Last, now - r.HeardMs, Vec3.Distance(r.Last.Position, ToNet(_observerOrigin)),
                       _party.HasGuest(id), r.Puppet.ActualPedModel)
                && Peds.Ours.Contains(source) && PED.IS_PED_HUMAN(source) && PED.IS_PED_ON_FOOT(source)
                && !PED.IS_PED_DEAD_OR_DYING(source, true) && !ANIMSCENE.IS_ENTITY_PLAYING_ANIM_SCENE(source, _observerScene);
        }

        // Never bind to the game's cast. Only stage once, after the host has settled.
        void TickObservers(int host, long now)
        {
            try { UpdateObservers(host, now); }
            catch (Exception ex) when (ex.GetType().Name != "ScriptAbortedException")
            {
                _observerPlaced = true;
                Log("cutscene observers disabled for scene: " + ex.Message);
                RemoveActors();
            }
        }

        void UpdateObservers(int host, long now)
        {
            int scene = MissionProbe.Scene;
            if (scene == 0 || string.IsNullOrEmpty(MissionProbe.SceneLabel) || !ANIMSCENE.DOES_ANIM_SCENE_EXIST(scene)
                || !ANIMSCENE.IS_ANIM_SCENE_RUNNING(scene, false)) return;
            if (scene != _observerScene || host != _observerHost)
            {
                ClearObservers();
                _observerScene = scene;
                _observerHost = host;
                _observerOrigin = Peds.Position(host);
                _observerStart = now;
            }
            _observersChecked = true;
            if (_observerPlaced && _observers.Count == 0) return;
            if (!_observerPlaced)
            {
                if (now - _observerStart > 3000) { _observerPlaced = true; return; }
                if (now - _observerStart < 600 || !CAM.IS_SCREEN_FADED_IN() || ENTITY.GET_ENTITY_SPEED(host) > 0.6f
                    || !ANIMSCENE.IS_ENTITY_PLAYING_ANIM_SCENE(host, scene)) return;
                _observerOrigin = Peds.Position(host);
            }
            if (Peds.Position(host).DistanceTo(_observerOrigin) > 1.5f || !PED.IS_PED_ON_FOOT(host)
                || !ANIMSCENE.IS_ENTITY_PLAYING_ANIM_SCENE(host, scene)
                || INTERIOR.GET_INTERIOR_FROM_ENTITY(host) != 0 || CAM.IS_DEATH_FAIL_CAMERA_RUNNING())
            {
                _observerPlaced = true;
                RemoveActors();
                return;
            }
            if (!_observerPlaced)
            {
                _observerPlaced = true;
                _observerPlacedAt = now;
                var models = new HashSet<uint> { ENTITY.GET_ENTITY_MODEL(host) };
                foreach (int ped in EntityScan.Peds(new[] { _observerOrigin }, 30f))
                    if (Peds.Exists(ped) && ANIMSCENE.IS_ENTITY_PLAYING_ANIM_SCENE(ped, scene))
                        models.Add(ENTITY.GET_ENTITY_MODEL(ped));
                int slot = 0;
                foreach (var player in _link.Roster.OrderBy(p => p.Id))
                {
                    if (slot >= SceneObserverRules.Limit) break;
                    if (!ObserverSource(player.Id, out int source, now) || !Peds.IsRenderable(source)) continue;
                    uint model = ENTITY.GET_ENTITY_MODEL(source);
                    if (models.Contains(model)) continue;
                    while (slot < SceneObserverRules.Limit)
                    {
                        if (!TryObserverSpot(slot++, out var spot)) continue;
                        SpawnObserver(player.Id, source, model, spot);
                        models.Add(model);
                        break;
                    }
                }
                Log($"cutscene observers: scene={MissionProbe.SceneLabel} staged={_observers.Count}");
            }

            for (int i = _observers.Count - 1; i >= 0; i--)
            {
                var o = _observers[i];
                if (!ObserverSource(o.Id, out int source, now) || source != o.Source || !OwnsActor(o)
                    || ENTITY.GET_ENTITY_MODEL(source) != o.Model || (!o.Shown && now - _observerPlacedAt > 2000))
                { RemoveObserver(i); continue; }
                if (o.Shown || !Peds.IsRenderable(source) || !PED.IS_PED_READY_TO_RENDER(o.Actor) || PED._GET_NUM_COMPONENTS_IN_PED(o.Actor) <= 0) continue;
                ENTITY.SET_ENTITY_VISIBLE(o.Actor, true);
                o.Shown = true;
                ENTITY.SET_ENTITY_VISIBLE(source, false);
                Log($"cutscene observer: guest={o.Id} model={o.Model:X8} visible");
            }
        }

        unsafe bool TryObserverSpot(int slot, out Vector3 spot)
        {
            var desired = SceneObserverRules.Position(ToNet(_observerOrigin), ENTITY.GET_ENTITY_HEADING(_observerHost), slot);
            var safe = new Vector3();
            spot = default(Vector3);
            float ground, hostGround;
            if (!MISC.GET_GROUND_Z_FOR_3D_COORD(_observerOrigin.X, _observerOrigin.Y, _observerOrigin.Z + 2, &hostGround, false)
                || !PATHFIND.GET_SAFE_COORD_FOR_PED(desired.X, desired.Y, desired.Z, true, &safe, 0)
                || !MISC.GET_GROUND_Z_FOR_3D_COORD(safe.X, safe.Y, safe.Z + 2, &ground, false)) return false;
            spot = new Vector3(safe.X, safe.Y, ground);
            desired.Z = hostGround;
            return SceneObserverRules.SafeSpot(desired, ToNet(spot),
                MISC.IS_POSITION_OCCUPIED(safe.X, safe.Y, ground + 0.8f, 0.65f, false, true, true, true, false, 0, false));
        }

        void SpawnObserver(byte id, int source, uint model, Vector3 spot)
        {
            int actor = Function.Call<int>(0xEF29A16337FACADBUL, source, false, false, true); // CLONE_PED
            if (actor == source || actor == _observerHost || !Peds.Exists(actor) || Peds.Ours.Contains(actor)
                || ENTITY.GET_ENTITY_MODEL(actor) != model) return;
            _observers.Add(new Observer { Id = id, Source = source, Actor = actor, Model = model });
            ObserverActors.Add(actor);
            Peds.Ours.Add(actor);
            ENTITY.SET_ENTITY_AS_MISSION_ENTITY(actor, true, true);
            ENTITY.SET_ENTITY_VISIBLE(actor, false);
            ENTITY.SET_ENTITY_COLLISION(actor, false, false);
            ENTITY.SET_ENTITY_INVINCIBLE(actor, true);
            PED.SET_BLOCKING_OF_NON_TEMPORARY_EVENTS(actor, true);
            ENTITY.SET_ENTITY_COORDS(actor, spot, false, false, false, false);
            ENTITY.SET_ENTITY_HEADING(actor, ENTITY.GET_ENTITY_HEADING(_observerHost));
            ENTITY.FREEZE_ENTITY_POSITION(actor, true);
            WEAPON.SET_CURRENT_PED_WEAPON(actor, MISC.GET_HASH_KEY("WEAPON_UNARMED"), true, 0, false, false);
            TASK.TASK_STAND_STILL(actor, -1);
            TASK.TASK_LOOK_AT_ENTITY(actor, _observerHost, -1, 0, 2, 0);
        }

        static bool OwnsActor(Observer o) => ObserverActors.Contains(o.Actor) && Peds.Ours.Contains(o.Actor)
            && Peds.Exists(o.Actor) && ENTITY.GET_ENTITY_MODEL(o.Actor) == o.Model;

        void RemoveObserver(int index)
        {
            var o = _observers[index];
            try
            {
                if (o.Shown && _remotes.TryGetValue(o.Id, out var r) && r.Puppet?.Handle == o.Source
                    && Peds.Ours.Contains(o.Source) && Peds.Exists(o.Source) && ENTITY.GET_ENTITY_MODEL(o.Source) == o.Model)
                    ENTITY.SET_ENTITY_VISIBLE(o.Source, true);
            }
            catch (Exception ex) when (ex.GetType().Name != "ScriptAbortedException")
            { Log("observer visibility restore failed: " + ex.Message); }
            try
            {
                if (OwnsActor(o)) Peds.Delete(o.Actor);
                else Peds.Ours.Remove(o.Actor);
            }
            catch (Exception ex) when (ex.GetType().Name != "ScriptAbortedException")
            { Log("observer removal failed: " + ex.Message); }
            ObserverActors.Remove(o.Actor);
            _observers.RemoveAt(index);
        }

        void RemoveActors()
        {
            while (_observers.Count > 0) RemoveObserver(_observers.Count - 1);
        }

        void ClearObservers()
        {
            RemoveActors();
            _observerScene = 0;
            _observerPlaced = false;
        }
    }
}
