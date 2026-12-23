using RimWorld;
using Verse;

namespace ReSpliceCore
{
    // The vanilla StopMentalState effect checks the caster's psyfocus even for non-psycasts.
    public class CompAbilityEffect_CalmingSoothe : CompAbilityEffect
    {
        public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
        {
            return target.Pawn != null && base.Valid(target, throwMessages)
                && AbilityUtility.ValidateHasMentalState(target.Pawn, throwMessages, parent);
        }

        public override bool CanApplyOn(LocalTargetInfo target, LocalTargetInfo dest)
        {
            return Valid(target) && base.CanApplyOn(target, dest);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            Pawn pawn = target.Pawn;
            Hediff catatonia = pawn.health.hediffSet.GetFirstHediffOfDef(HediffDefOf.CatatonicBreakdown);
            if (catatonia != null)
            {
                pawn.health.RemoveHediff(catatonia);
            }
            pawn.MentalState?.RecoverFromState();
        }
    }
}
