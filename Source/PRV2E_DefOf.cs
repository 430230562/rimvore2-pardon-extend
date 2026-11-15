using RimWorld;
using Verse;

namespace PRV2E
{
    [DefOf]
    public static class PRV2E_DefOf
    {
        //public static ThingDef LBD_DragonSkyNukeStrikeController;
        //public static ThingDef LBD_DragonSkyNukeFlyerLeaving;
        //public static ThingDef LBD_DragonSkyNukeFlyerArrival;
        //public static SoundDef LBD_Dragon_Fire_Ability_Maintain;
        //public static JobDef LBD_Job_Dragon_Launch_FireBall;

        public static PrisonerInteractionModeDef PRV2E_InBodyCell;
        public static PrisonerInteractionModeDef PRV2E_ConvertMaterial;
        public static DesignationDef PRV2E_VoreFatal;
        public static DesignationDef PRV2E_VoreCapture;
        public static DesignationDef PRV2E_VoreHeal;

        static PRV2E_DefOf()
        {
            DefOfHelper.EnsureInitializedInCtor(typeof(PRV2E_DefOf));
        }
    }
}
