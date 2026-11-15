using System.Linq;
using RimVore2;
using RimWorld;
using UnityEngine;
using Verse;

namespace PRV2E
{
    public abstract class Designator_VoreCommand : Designator
    {
        protected abstract DesignationDef VoreDesignation { get; }
        protected abstract bool IsValidTarget(Pawn pawn);

        protected Designator_VoreCommand(string labelKey, string descriptionKey, string iconPath)
        {
            defaultLabel = labelKey.Translate();
            defaultDesc = descriptionKey.Translate();
            icon = ContentFinder<Texture2D>.Get(iconPath, true);
            soundDragSustain = SoundDefOf.Designate_DragStandard;
            soundDragChanged = SoundDefOf.Designate_DragStandard_Changed;
            soundSucceeded = SoundDefOf.Designate_Hunt;
            useMouseIcon = true;
        }

        public override AcceptanceReport CanDesignateThing(Thing thing)
        {
            if(!(thing is Pawn pawn) || !pawn.Spawned || pawn.Map != Map)
            {
                return "PRV2E.Designator.InvalidTarget".Translate();
            }
            if(Map.designationManager.DesignationOn(pawn, VoreDesignation) != null)
            {
                return true;
            }
            return IsValidTarget(pawn)
                ? (AcceptanceReport)true
                : "PRV2E.Designator.InvalidTarget".Translate();
        }

        public override AcceptanceReport CanDesignateCell(IntVec3 cell)
        {
            if(!cell.InBounds(Map))
            {
                return false;
            }
            return cell.GetThingList(Map).OfType<Pawn>()
                .Any(pawn => CanDesignateThing(pawn).Accepted);
        }

        public override void DesignateSingleCell(IntVec3 cell)
        {
            foreach(Pawn pawn in cell.GetThingList(Map).OfType<Pawn>().ToList())
            {
                if(CanDesignateThing(pawn).Accepted)
                {
                    DesignateThing(pawn);
                }
            }
        }

        public override void DesignateThing(Thing thing)
        {
            Pawn pawn = (Pawn)thing;
            DesignationManager manager = Map.designationManager;
            Designation current = manager.DesignationOn(pawn, VoreDesignation);
            if(current != null)
            {
                manager.RemoveDesignation(current);
                return;
            }

            RemoveCommandDesignation(manager, pawn, PRV2E_DefOf.PRV2E_VoreFatal);
            RemoveCommandDesignation(manager, pawn, PRV2E_DefOf.PRV2E_VoreCapture);
            RemoveCommandDesignation(manager, pawn, PRV2E_DefOf.PRV2E_VoreHeal);
            manager.AddDesignation(new Designation(pawn, VoreDesignation));
        }

        private static void RemoveCommandDesignation(DesignationManager manager, Pawn pawn, DesignationDef designationDef)
        {
            if(designationDef == null)
            {
                return;
            }
            Designation designation = manager.DesignationOn(pawn, designationDef);
            if(designation != null)
            {
                manager.RemoveDesignation(designation);
            }
        }
    }

    public class Designator_VoreFatal : Designator_VoreCommand
    {
        protected override DesignationDef VoreDesignation => PRV2E_DefOf.PRV2E_VoreFatal;

        public Designator_VoreFatal()
            : base("PRV2E.Designator.Fatal.Label", "PRV2E.Designator.Fatal.Desc", "UI/DevourFatal")
        {
        }

        protected override bool IsValidTarget(Pawn pawn)
        {
            return pawn.Downed
                && !pawn.IsMechanoid()
                && pawn.Faction?.HostileTo(Faction.OfPlayer) == true;
        }
    }

    public class Designator_VoreCapture : Designator_VoreCommand
    {
        protected override DesignationDef VoreDesignation => PRV2E_DefOf.PRV2E_VoreCapture;

        public Designator_VoreCapture()
            : base("PRV2E.Designator.Capture.Label", "PRV2E.Designator.Capture.Desc", "UI/DevourEndo")
        {
        }

        protected override bool IsValidTarget(Pawn pawn)
        {
            return pawn.Downed
                && pawn.IsHumanoid()
                && !pawn.IsMechanoid()
                && pawn.Faction?.HostileTo(Faction.OfPlayer) == true;
        }
    }

    public class Designator_VoreHeal : Designator_VoreCommand
    {
        protected override DesignationDef VoreDesignation => PRV2E_DefOf.PRV2E_VoreHeal;

        public Designator_VoreHeal()
            : base("PRV2E.Designator.Heal.Label", "PRV2E.Designator.Heal.Desc", "UI/DevourHeal")
        {
        }

        protected override bool IsValidTarget(Pawn pawn)
        {
            return pawn.Faction == Faction.OfPlayer
                && pawn.IsColonist
                && !pawn.IsMechanoid()
                && pawn.health?.summaryHealth?.SummaryHealthPercent <= 0.9f;
        }
    }
}
