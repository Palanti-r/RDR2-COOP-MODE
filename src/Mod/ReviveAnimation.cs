using RDR2.Native;
using RDR2Coop.Net;

namespace RDR2Coop.Mod
{
    sealed class ReviveAnimation
    {
        const string Dictionary = "mech_revive@mp@normal";
        const string Clip = "revive_r_front";
        bool requested;

        public void Prepare()
        {
            if (requested || !STREAMING.DOES_ANIM_DICT_EXIST(Dictionary)) return;
            STREAMING.REQUEST_ANIM_DICT(Dictionary);
            requested = true;
        }

        public void Clear()
        {
            if (requested) STREAMING.REMOVE_ANIM_DICT(Dictionary);
            requested = false;
        }

        public int Play(int helper, int partner)
        {
            if (!requested || !STREAMING.HAS_ANIM_DICT_LOADED(Dictionary) || MissionProbe.InMissionScene
                || !Peds.Exists(helper) || !Peds.Exists(partner) || helper == partner
                || Cutscenes.Scripted.Contains(helper) || !PED.IS_PED_HUMAN(helper) || !PED.IS_PED_HUMAN(partner)
                || ENTITY.IS_ENTITY_DEAD(helper) || PED.IS_PED_RAGDOLL(helper) || PED.IS_PED_SWIMMING(helper)
                || PED.IS_PED_ON_MOUNT(helper) || PED.IS_PED_IN_ANY_VEHICLE(helper, false)) return 0;

            var origin = Peds.Position(helper);
            var target = Peds.Position(partner);
            if (target.DistanceTo(origin) > 3.5f) return 0;
            int duration = PartyDown.ReviveDuration(ENTITY.GET_ANIM_DURATION(Dictionary, Clip));
            if (duration == 0) return 0;
            float dx = target.X - origin.X, dy = target.Y - origin.Y;
            if (dx * dx + dy * dy > 0.01f)
                ENTITY.SET_ENTITY_HEADING(helper, MISC.GET_HEADING_FROM_VECTOR_2D(dx, dy));
            TASK.TASK_PLAY_ANIM(helper, Dictionary, Clip, 8f, -8f, duration, 0, 0f, false, 0, false, "", false);
            return duration;
        }
    }
}
