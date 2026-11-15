using System;
using System.Collections.Generic;
using System.Linq;
using RimVore2;
using RimWorld;
using Verse;
using Verse.AI;

namespace PRV2E
{
    public static class DesignatedVoreUtility
    {
        private const float minimumPathWeight = 0.01f;
        private const float enemySafetyRadius = 30f;
        private static readonly List<VoreGoalDef> captureGoals = new List<VoreGoalDef>
        {
            VoreGoalDefOf.Store,
            VoreGoalDefOf.Heal
        };
        private static readonly List<VoreGoalDef> healGoals = new List<VoreGoalDef>
        {
            VoreGoalDefOf.Heal
        };

        public static void ProcessMap(Map map)
        {
            if(map == null)
            {
                return;
            }
            foreach(Pawn target in map.mapPawns.AllPawnsSpawned.ToList())
            {
                if(target == null || target.Dead || !target.Spawned)
                {
                    continue;
                }
                DesignationDef designation = FindCommandDesignation(map, target);
                if(designation == null || HasPendingVoreJob(map, target))
                {
                    continue;
                }

                try
                {
                    if(TryFindPredator(map, target, designation, out Pawn predator, out VorePathDef path))
                    {
                        StartVore(predator, target, path);
                    }
                }
                catch(Exception e)
                {
                    Log.Error($"PRV2E: failed to start designated vore for {target.LabelShort}: {e}");
                }
            }
        }

        public static void HandleVoreStarted(VoreTrackerRecord record)
        {
            Pawn prey = record?.Prey;
            if(prey == null)
            {
                return;
            }
            Map map = prey.Map ?? record.Predator?.Map;
            if(map == null)
            {
                return;
            }

            DesignationManager manager = map.designationManager;
            if(manager.DesignationOn(prey, PRV2E_DefOf.PRV2E_VoreFatal) != null
                && record.VoreGoal?.IsLethal == true)
            {
                RemoveCommandDesignation(manager, prey, PRV2E_DefOf.PRV2E_VoreFatal);
                return;
            }

            if(manager.DesignationOn(prey, PRV2E_DefOf.PRV2E_VoreCapture) != null
                && (record.VoreGoal == VoreGoalDefOf.Store || record.VoreGoal == VoreGoalDefOf.Heal))
            {
                if(prey.Downed
                    && prey.IsHumanoid()
                    && prey.Faction?.HostileTo(Faction.OfPlayer) == true
                    && prey.guest != null)
                {
                    prey.guest.SetGuestStatus(Faction.OfPlayer, GuestStatus.Prisoner);
                }
                RemoveCommandDesignation(manager, prey, PRV2E_DefOf.PRV2E_VoreCapture);
                return;
            }

            if(manager.DesignationOn(prey, PRV2E_DefOf.PRV2E_VoreHeal) != null
                && record.VoreGoal == VoreGoalDefOf.Heal)
            {
                RemoveCommandDesignation(manager, prey, PRV2E_DefOf.PRV2E_VoreHeal);
            }
        }

        private static DesignationDef FindCommandDesignation(Map map, Pawn target)
        {
            if(map.designationManager.DesignationOn(target, PRV2E_DefOf.PRV2E_VoreFatal) != null)
            {
                return PRV2E_DefOf.PRV2E_VoreFatal;
            }
            if(map.designationManager.DesignationOn(target, PRV2E_DefOf.PRV2E_VoreCapture) != null)
            {
                return PRV2E_DefOf.PRV2E_VoreCapture;
            }
            if(map.designationManager.DesignationOn(target, PRV2E_DefOf.PRV2E_VoreHeal) != null)
            {
                return PRV2E_DefOf.PRV2E_VoreHeal;
            }
            return null;
        }

        private static bool TryFindPredator(Map map, Pawn target, DesignationDef designation, out Pawn predator, out VorePathDef path)
        {
            predator = null;
            path = null;
            List<VoreGoalDef> goals = GoalsFor(designation);
            List<Pawn> candidates = map.mapPawns.FreeColonistsSpawned
                .Where(candidate => IsValidPredator(candidate, target))
                .OrderBy(candidate => candidate.Position.DistanceToSquared(target.Position))
                .ToList();

            foreach(Pawn candidate in candidates)
            {
                VoreInteraction interaction = VoreInteractionManager.Retrieve(
                    new VoreInteractionRequest(candidate, target, VoreRole.Predator, goalWhitelist: goals));
                if(!interaction.IsValid)
                {
                    continue;
                }
                List<VorePathDef> usablePaths = interaction.ValidPaths
                    .Where(candidatePath => IsUsablePath(candidatePath, designation))
                    .ToList();
                if(usablePaths.NullOrEmpty())
                {
                    continue;
                }
                predator = candidate;
                path = PickPath(candidate, interaction, usablePaths);
                return true;
            }
            return false;
        }

        private static List<VoreGoalDef> GoalsFor(DesignationDef designation)
        {
            if(designation == PRV2E_DefOf.PRV2E_VoreCapture)
            {
                return captureGoals;
            }
            if(designation == PRV2E_DefOf.PRV2E_VoreHeal)
            {
                return healGoals;
            }
            return null;
        }

        private static bool IsUsablePath(VorePathDef path, DesignationDef designation)
        {
            if(path?.stages == null || path.stages.Count < 2)
            {
                return false;
            }
            if(designation == PRV2E_DefOf.PRV2E_VoreFatal)
            {
                return path.voreGoal?.IsLethal == true;
            }
            return path.voreGoal != null
                && path.stages.Any(stage => stage?.partGoal?.defName == path.voreGoal.defName);
        }

        private static bool IsValidPredator(Pawn candidate, Pawn target)
        {
            if(candidate == null || candidate == target || candidate.jobs == null)
            {
                return false;
            }
            if(candidate.Dead || !candidate.Spawned || candidate.Downed || candidate.Drafted || candidate.InMentalState)
            {
                return false;
            }
            if(!candidate.IsColonistPlayerControlled || IsBusyWithVore(candidate))
            {
                return false;
            }
            if(GenAI.InDangerousCombat(candidate) || GenAI.EnemyIsNear(candidate, enemySafetyRadius))
            {
                return false;
            }
            return candidate.CanReach(target, PathEndMode.Touch, Danger.Some)
                && candidate.CanReserve(target, 1, -1, null, false);
        }

        private static bool IsBusyWithVore(Pawn pawn)
        {
            if(pawn.jobs.curJob is VoreJob)
            {
                return true;
            }
            JobQueue jobQueue = pawn.jobs.jobQueue;
            if(jobQueue == null)
            {
                return false;
            }
            foreach(QueuedJob queuedJob in jobQueue)
            {
                if(queuedJob.job is VoreJob)
                {
                    return true;
                }
            }
            return false;
        }

        private static bool HasPendingVoreJob(Map map, Pawn target)
        {
            foreach(Pawn colonist in map.mapPawns.FreeColonistsSpawned)
            {
                if(colonist?.jobs == null)
                {
                    continue;
                }
                if(IsVoreJobFor(colonist.jobs.curJob, target))
                {
                    return true;
                }
                JobQueue jobQueue = colonist.jobs.jobQueue;
                if(jobQueue == null)
                {
                    continue;
                }
                foreach(QueuedJob queuedJob in jobQueue)
                {
                    if(IsVoreJobFor(queuedJob.job, target))
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        private static bool IsVoreJobFor(Job job, Pawn target)
        {
            return job is VoreJob
                && job.def == VoreJobDefOf.RV2_VoreInitAsPredator
                && job.targetA.Pawn == target;
        }

        private static VorePathDef PickPath(Pawn predator, VoreInteraction interaction, List<VorePathDef> usablePaths)
        {
            VorePathDef preferredPath = interaction.PreferredPath;
            if(preferredPath != null && usablePaths.Contains(preferredPath))
            {
                return preferredPath;
            }
            return RandomUtility.RandomElementByWeight(
                usablePaths,
                candidatePath => Math.Max(minimumPathWeight, candidatePath.GetPreference(predator, VoreRole.Predator)));
        }

        private static void StartVore(Pawn predator, Pawn target, VorePathDef path)
        {
            VoreJob job = VoreJobMaker.MakeJob(VoreJobDefOf.RV2_VoreInitAsPredator, predator, target);
            job.VorePath = path;
            job.Initiator = predator;
            job.IsForced = true;
            job.count = 1;
            predator.jobs.TryTakeOrderedJob(job);
        }

        private static void RemoveCommandDesignation(DesignationManager manager, Pawn pawn, DesignationDef designationDef)
        {
            Designation designation = manager.DesignationOn(pawn, designationDef);
            if(designation != null)
            {
                manager.RemoveDesignation(designation);
            }
        }
    }
}
