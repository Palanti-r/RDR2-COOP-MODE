// The clothes browser dresses a separate, local ped. Only an explicit Wear
// action can change the guest. The caller excludes the preview from world sync.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using RDR2;
using RDR2.Native;
using RDR2Coop.Net;
using Keys = System.Windows.Forms.Keys;

namespace RDR2Coop.Mod
{
    sealed class WardrobePreview : IDisposable
    {
        readonly string _name;
        readonly uint _model;
        readonly Func<bool> _safe;
        readonly bool _clean;
        readonly GuestOutfitPreview _preview = new GuestOutfitPreview();
        readonly Func<int, bool> _wear;
        readonly Action _back;
        readonly int _current, _direction;
        readonly Stopwatch _clock = Stopwatch.StartNew();
        bool _requested, _ready;
        int _index, _shown = -1, _count;
        long _outfitSince;
        float _heading;

        public int Actor { get; private set; }

        public WardrobePreview(string name, uint model, bool clean, Func<bool> safe, Func<int, bool> wear, Action back, int current, int direction)
        {
            _name = name;
            _model = model;
            _clean = clean;
            _safe = safe;
            _wear = wear;
            _back = back;
            _current = current;
            _direction = direction;
        }

        internal static int Presets(int ped) => Function.Call<int>(0x10C70A515BC03707UL, ped);

        public static bool TryEquip(int ped, int preset, bool clean = false)
        {
            if (!Peds.Exists(ped) || !GuestOutfitRecovery.ValidPreset(preset, Presets(ped))) return false;
            // Validate before clearing. Equip and refresh in the same tick.
            if (clean) PED._RESET_PED_COMPONENTS(ped);
            Function.Call(0x77FF8D35EEC6BBC4UL, ped, preset, false);
            PED._UPDATE_PED_VARIATION(ped, false, true, true, true, false);
            return true;
        }

        bool Ready()
        {
            bool rendered = Peds.IsRenderable(Actor);
            return _preview.Observe(_index, rendered ? PED._GET_PED_META_OUTFIT_HASH(Actor) : 0u,
                rendered, rendered ? PED._GET_NUM_COMPONENTS_IN_PED(Actor) : 0, _clock.ElapsedMilliseconds);
        }

        public void Tick()
        {
            if (!_safe()) { PickList.Close(); return; }
            PAD.DISABLE_ALL_CONTROL_ACTIONS(0);
            if (Actor == 0)
            {
                if (!_requested)
                {
                    STREAMING.REQUEST_MODEL(_model, false);
                    _requested = true;
                }
                if (!STREAMING.HAS_MODEL_LOADED(_model))
                {
                    if (_clock.ElapsedMilliseconds < 8000) Draw("Loading character…");
                    else Finish("The game could not load " + _name + ".");
                    return;
                }
                Spawn();
                if (Actor == 0) { Finish("Could not display " + _name + "."); return; }
                _outfitSince = _clock.ElapsedMilliseconds;
            }
            if (!Peds.Exists(Actor) || ENTITY.GET_ENTITY_MODEL(Actor) != _model) { PickList.Close(); return; }
            _count = Math.Min(GuestOutfitRecovery.MaxMenuPresets, Presets(Actor));
            if (_count <= 0)
            {
                _ready = false;
                _preview.Reset();
                Draw(_clock.ElapsedMilliseconds - _outfitSince < 2000 ? "Loading outfits…" : "No indexed outfits available.");
                return;
            }
            if (_shown < 0) _index = GuestOutfitPreview.StartIndex(_current, _count, _direction);
            if (_index >= _count) _index = 0;
            if (_shown != _index)
            {
                _ready = false;
                _preview.Reset();
                if (!TryEquip(Actor, _index, _clean)) { Finish("The game could not apply this preset."); return; }
                _shown = _index;
                _outfitSince = _clock.ElapsedMilliseconds;
                Draw("Loading outfit…");
                return;
            }
            _ready = Ready();
            string status = $"Outfit {_index + 1} of {_count}";
            if (!_ready) status += _clock.ElapsedMilliseconds - _outfitSince < 3000 ? "  (loading)" : "  (unavailable)";
            Draw(status);
        }

        unsafe void Spawn()
        {
            float yaw = CAM.GET_GAMEPLAY_CAM_ROT(2).Z;
            var here = CoopScript.ToNet(Game.Player.Character.Position);
            var at = CoopScript.ToGame(Aim.Along(here, new Vec3(0, 0, yaw), 2.5f));
            float z = 0;
            if (MISC.GET_GROUND_Z_FOR_3D_COORD(at.X, at.Y, at.Z + 2f, &z, false) && Math.Abs(z - at.Z) < 2f) at.Z = z;
            _heading = yaw + 180f;
            Actor = Peds.Spawn(_model, at, _heading);
            _requested = false; // The model was loaded. Peds.Spawn released it after CREATE_PED.
            if (Actor == 0) return;
            ENTITY.FREEZE_ENTITY_POSITION(Actor, true);
            ENTITY.SET_ENTITY_COLLISION(Actor, false, false);
            ENTITY.SET_ENTITY_INVINCIBLE(Actor, true);
            PED.SET_PED_CAN_BE_TARGETTED(Actor, false);
        }

        void Draw(string status)
        {
            var lines = new List<(string, Color)> { (_name + "  /  Clothes", Color.Gold), (status, Color.White) };
            if (_count > 1) lines.Add(("Q / E or Left / Right   Cycle outfits", Color.White));
            if (Actor != 0) lines.Add(("Up / Down   Turn character", Color.White));
            if (_wear != null && _ready) lines.Add((_direction == 0 ? "Enter   Wear this outfit" : "Enter   Select character + outfit", Color.White));
            if (_wear == null) lines.Add(("Preview only", Color.LightGray));
            lines.Add((_direction == 0 ? "Esc   Back to " + _name : "Esc   Back to character list", Color.LightGray));
            Ui.Panel(lines, 350f);
        }

        public void OnKey(Keys key)
        {
            if (key == Keys.Escape)
            {
                bool canReturn = _safe();
                PickList.Close();
                if (canReturn) _back();
                return;
            }
            if (!_safe() || !Peds.Exists(Actor) || ENTITY.GET_ENTITY_MODEL(Actor) != _model) return;
            if (key == Keys.Left || key == Keys.Right || key == Keys.Q || key == Keys.E)
            {
                if (_count > 1)
                {
                    _index = GuestOutfitRecovery.CyclePreset(_index, _count, key == Keys.Right || key == Keys.E ? 1 : -1);
                    _ready = false;
                }
            }
            else if (key == Keys.Up || key == Keys.Down)
            {
                _heading += key == Keys.Up ? 30f : -30f;
                ENTITY.SET_ENTITY_HEADING(Actor, _heading);
            }
            else if (key == Keys.Enter && _wear != null && _shown == _index && _ready && Ready())
            {
                bool worn = _wear(_index);
                string message = worn ? $"Outfit {_index + 1} selected for {_name}." : "The outfit is unavailable on your current character.";
                PickList.Close();
                if (_direction == 0 || !worn) _back();
                CoopScript.Say(message);
            }
        }

        static void Finish(string message)
        {
            PickList.Close();
            CoopScript.Say(message);
        }

        public void Dispose()
        {
            if (Peds.Exists(Actor) && ENTITY.GET_ENTITY_MODEL(Actor) == _model) Peds.Delete(Actor);
            Actor = 0;
            if (_requested)
            {
                STREAMING.SET_MODEL_AS_NO_LONGER_NEEDED(_model);
                _requested = false;
            }
        }
    }
}
