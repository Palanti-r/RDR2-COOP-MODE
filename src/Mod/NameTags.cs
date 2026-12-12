using System;
using System.Collections.Generic;
using System.Drawing;
using RDR2.Math;
using RDR2.Native;
using RDR2Coop.Net;

namespace RDR2Coop.Mod
{
    static class NameTags
    {
        static readonly Color Shadow = Color.FromArgb(230, 15, 12, 9);

        public static unsafe void Draw(IEnumerable<byte> partners, IDictionary<byte, Puppet> puppets,
            Func<byte, PlayerState?> stateOf, Func<byte, string> nameOf, byte hostId, Vector3 me, VoiceChat voice)
        {
            if (MissionProbe.InMissionScene || HUD.IS_PAUSE_MENU_ACTIVE()
                || CAM.IS_SCREEN_FADED_OUT() || CAM.IS_SCREEN_FADING_OUT()) return;
            foreach (byte id in partners)
            {
                var state = stateOf(id);
                if (!state.HasValue) continue;
                bool hasPuppet = puppets.TryGetValue(id, out var p) && p != null && p.Exists;
                // The old mode retains its entity-screen check. Through-walls mode only
                // projects coordinates; neither occlusion nor puppet visibility is required.
                if (!Visuals.NamesThroughWalls && (!hasPuppet || !ENTITY.IS_ENTITY_ON_SCREEN(p.Handle))) continue;
                var position = hasPuppet ? p.Position : CoopScript.ToGame(state.Value.Position);
                float distance = position.DistanceTo(me);
                if (!NameTag.InRange(distance, Visuals.NamesThroughWalls, Visuals.NameRange)) continue;
                var at = position + new Vector3(0f, 0f, (state.Value.Flags & StateFlags.Mounted) != 0 && !hasPuppet ? 1.8f : 1.1f);
                float x = 0f, y = 0f;
                if (!GRAPHICS.GET_SCREEN_COORD_FROM_WORLD_COORD(at, &x, &y)
                    || !(x > 0.02f && x < 0.98f && y > 0.03f && y < 0.97f)) continue;
                string name = NameTag.Clean(nameOf(id));
                if (name.Length == 0) continue;
                name = PlayerIdentity.Label(name, id == hostId);
                var rgb = PlayerIdentity.ColorOf(id);
                var colour = Color.FromArgb(245, rgb.r, rgb.g, rgb.b);
                float scale = NameTag.Scale(distance);
                float micSize = Math.Max(15f, 51f * scale);
                float left = Math.Max((micSize + 6f) / 1280f, Math.Min(0.995f - name.Length * 0.00875f * scale * 2f, x - name.Length * 0.00875f * scale));
                float top = y - 0.07f * scale;
                voice.DrawPlayer(id, left * 1280f - micSize - 4f, top * 720f + 2f, micSize);
                Ui.Text(name, left + 0.0015f, top + 0.002f, scale, Shadow, Ui.BodyFont);
                Ui.Text(name, left, top, scale, colour, Ui.BodyFont);
            }
        }
    }
}
