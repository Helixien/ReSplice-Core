using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace ReSpliceCore
{
    public class Verb_ArchiteResurrect : Verb_CastAbilityTouch
    {
        public override bool TryCastShot()
        {
            return ability.pawn.abilities?.GetAbility(ability.def, false) == ability
                && ability.CanCast && ValidateTarget(currentTarget, false) && base.TryCastShot();
        }
    }

    public class CompAbilityEffect_ArchiteResurrect : CompAbilityEffect_Resurrect
    {
        public override bool CanCast => parent.pawn.genes?.GetGene(RS_DefOf.RS_Resurrect)?.Active == true;

        public override bool ShouldHideGizmo => !CanCast;

        public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
        {
            if (!CanCast || !(target.Thing is Corpse corpse) || corpse.Destroyed)
            {
                return false;
            }

            Pawn pawn = corpse.InnerPawn;
            if (corpse is UnnaturalCorpse || pawn == null || !pawn.Dead || pawn.Discarded
                || !corpse.AllComps.Exists(comp => comp is CompRottable))
            {
                if (throwMessages)
                {
                    Messages.Message("RS.ResurrectInvalidCorpse".Translate(), corpse, MessageTypeDefOf.RejectInput, false);
                }
                return false;
            }

            return base.Valid(target, throwMessages);
        }

        public override bool CanApplyOn(LocalTargetInfo target, LocalTargetInfo dest)
        {
            return Valid(target) && base.CanApplyOn(target, dest);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            if (!Valid(target))
            {
                parent.ResetCooldown();
                return;
            }

            Pawn pawn = ((Corpse)target.Thing).InnerPawn;
            base.Apply(target, dest);
            if (pawn.Dead)
            {
                parent.ResetCooldown();
            }
        }
    }

    public class ResurrectCooldowns : GameComponent
    {
        private Dictionary<int, int> endTicks = new Dictionary<int, int>();

        public ResurrectCooldowns(Game game) { }

        public static void Capture(Pawn_AbilityTracker tracker, AbilityDef def)
        {
            if (def.defName != nameof(RS_DefOf.RS_Resurrect))
            {
                return;
            }

            int remaining = tracker.GetAbility(def, false)?.CooldownTicksRemaining ?? 0;
            if (remaining > 0 && Current.Game?.GetComponent<ResurrectCooldowns>() is ResurrectCooldowns cooldowns)
            {
                cooldowns.endTicks[tracker.pawn.thingIDNumber] = GenTicks.TicksGame + remaining;
            }
        }

        public static void Restore(Pawn_AbilityTracker tracker, AbilityDef def)
        {
            if (def.defName != nameof(RS_DefOf.RS_Resurrect))
            {
                return;
            }

            ResurrectCooldowns cooldowns = Current.Game?.GetComponent<ResurrectCooldowns>();
            int id = tracker.pawn.thingIDNumber;
            if (cooldowns == null || !cooldowns.endTicks.TryGetValue(id, out int endTick))
            {
                return;
            }

            Ability ability = tracker.GetAbility(def, false);
            if (ability != null)
            {
                int remaining = endTick - GenTicks.TicksGame;
                if (remaining > ability.CooldownTicksRemaining)
                {
                    ability.StartCooldown(remaining);
                }
                cooldowns.endTicks.Remove(id);
            }
        }

        public override void ExposeData()
        {
            if (Scribe.mode == LoadSaveMode.Saving && endTicks.Count > 0)
            {
                int now = GenTicks.TicksGame;
                foreach (int id in endTicks.Where(pair => pair.Value <= now).Select(pair => pair.Key).ToList())
                {
                    endTicks.Remove(id);
                }
            }
            Scribe_Collections.Look(ref endTicks, "resurrectEndTicks", LookMode.Value, LookMode.Value);
            endTicks ??= new Dictionary<int, int>();
        }
    }
}
