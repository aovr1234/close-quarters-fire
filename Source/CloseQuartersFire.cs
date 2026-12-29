using System;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace CloseQuartersFire
{
    public class Settings : ModSettings
    {
        public bool enemiesToo = true;
        public float longGunAimFactor = 1.5f;

        public override void ExposeData()
        {
            Scribe_Values.Look(ref enemiesToo, "enemiesToo", true);
            Scribe_Values.Look(ref longGunAimFactor, "longGunAimFactor", 1.5f);
        }
    }

    public class CloseQuartersFireMod : Mod
    {
        public static Settings Settings;

        public CloseQuartersFireMod(ModContentPack content) : base(content)
        {
            Settings = GetSettings<Settings>();
            new Harmony("closequarters.fire").PatchAll(typeof(CloseQuartersFireMod).Assembly);
        }

        public override string SettingsCategory() => "Close Quarters Fire";

        public override void DoSettingsWindowContents(Rect inRect)
        {
            var list = new Listing_Standard();
            list.Begin(inRect);
            list.CheckboxLabeled("Enemies and allies can fire point-blank too", ref Settings.enemiesToo);
            list.Label("Long gun aiming time against an adjacent enemy: x" + Settings.longGunAimFactor.ToString("0.00"));
            Settings.longGunAimFactor = (float)Math.Round(list.Slider(Settings.longGunAimFactor, 1f, 3f), 2);
            list.End();
        }
    }

    internal static class Rules
    {
        // Guns with a longer range than this count as long guns (assault, bolt-action and sniper rifles).
        private const float LongGunRange = 27f;

        // Bursts this large mean a minigun-class heavy weapon.
        private const int SpinUpBurst = 20;

        // The gun this pawn may fire point-blank, or null. Launchers, grenades, miniguns and
        // flame or beam weapons are left as the game has them.
        public static Verb_Shoot PointBlankGun(Thing caster)
        {
            if (!(caster is Pawn pawn) || !pawn.RaceProps.Humanlike) return null;
            if (pawn.Faction != Faction.OfPlayer && !CloseQuartersFireMod.Settings.enemiesToo) return null;
            if (!(pawn.equipment?.PrimaryEq?.PrimaryVerb is Verb_Shoot verb)) return null;
            VerbProperties props = verb.verbProps;
            if (props.onlyManualCast || props.minRange > 0f || props.ForcedMissRadius > 0f) return null;
            if (props.burstShotCount >= SpinUpBurst) return null;
            ThingDef projectile = verb.Projectile;
            if (projectile == null || projectile.projectile.explosionRadius > 0f) return null;
            return verb;
        }

        public static bool IsAdjacentEnemy(Pawn pawn, Thing target)
        {
            return target is Pawn other && other.Spawned && pawn.Spawned && other.HostileTo(pawn)
                && pawn.Position.AdjacentTo8WayOrInside(other.Position);
        }

        public static bool IsLongGun(Verb verb) => verb.verbProps.range > LongGunRange;
    }

    // The game gives guns a 1.421 tile minimum range against a standing enemy. Remove it.
    [HarmonyPatch(typeof(VerbProperties), nameof(VerbProperties.EffectiveMinRange), typeof(LocalTargetInfo), typeof(Thing))]
    internal static class MinRangePatch
    {
        private static void Postfix(VerbProperties __instance, Thing caster, ref float __result)
        {
            Verb_Shoot gun = Rules.PointBlankGun(caster);
            if (gun != null && gun.verbProps == __instance) __result = 0f;
        }
    }

    // Non-player pawns have their gun disabled while someone is hitting them in melee.
    [HarmonyPatch(typeof(Verb_LaunchProjectile), nameof(Verb_LaunchProjectile.Available))]
    internal static class AvailablePatch
    {
        private static void Postfix(Verb_LaunchProjectile __instance, ref bool __result)
        {
            if (__result || __instance.Projectile == null) return;
            if (__instance.CasterIsPawn && Rules.PointBlankGun(__instance.CasterPawn) == __instance
                && __instance.DirectOwner is CompEquippable)
            {
                Pawn pawn = __instance.CasterPawn;
                Pawn threat = pawn.mindState.meleeThreat;
                // Only undo the melee block, not other reasons a gun can be unavailable.
                if (pawn.Faction != Faction.OfPlayer && pawn.mindState.MeleeThreatStillThreat
                    && pawn.Position.AdjacentTo8WayOrInside(threat.Position))
                {
                    __result = true;
                }
            }
        }
    }

    // A pawn standing ready (drafted colonist, raider holding position) swings the gun at
    // anyone adjacent. Shoot them instead. Ordered melee attacks use a different job and are kept.
    [HarmonyPatch(typeof(Pawn_MeleeVerbs), nameof(Pawn_MeleeVerbs.TryMeleeAttack))]
    internal static class StandingAttackPatch
    {
        private static bool Prefix(Pawn ___pawn, Thing target, ref bool __result)
        {
            Job job = ___pawn.CurJob;
            if (job == null || job.def != JobDefOf.Wait_Combat || !job.canUseRangedWeapon) return true;
            if (___pawn.drafter != null && !___pawn.drafter.FireAtWill) return true;
            if (Rules.PointBlankGun(___pawn) == null || !Rules.IsAdjacentEnemy(___pawn, target)) return true;
            __result = ___pawn.TryStartAttack(target);
            return false;
        }
    }

    // Pawns reacting to a melee attacker get a melee job. Give gun users a shooting job.
    [HarmonyPatch(typeof(JobGiver_ReactToCloseMeleeThreat), "TryGiveJob")]
    internal static class ReactPatch
    {
        private static void Postfix(Pawn pawn, ref Job __result)
        {
            if (__result == null || __result.def != JobDefOf.AttackMelee) return;
            Verb_Shoot gun = Rules.PointBlankGun(pawn);
            Thing threat = __result.targetA.Thing;
            if (gun == null || !Rules.IsAdjacentEnemy(pawn, threat)) return;
            Job job = JobMaker.MakeJob(JobDefOf.AttackStatic, threat);
            job.verbToUse = gun;
            job.maxNumStaticAttacks = 1;
            job.expiryInterval = 600;
            job.endIfCantShootTargetFromCurPos = true;
            job.reactingToMeleeThreat = true;
            __result = job;
        }
    }

    // The trade-off: long guns take longer to aim at someone right next to the shooter.
    [HarmonyPatch(typeof(Verb), nameof(Verb.TryStartCastOn), typeof(LocalTargetInfo), typeof(LocalTargetInfo),
        typeof(bool), typeof(bool), typeof(bool), typeof(bool))]
    internal static class AimTimePatch
    {
        private static void Postfix(Verb __instance, LocalTargetInfo castTarg, bool __result)
        {
            if (!__result || !__instance.CasterIsPawn) return;
            Pawn pawn = __instance.CasterPawn;
            if (Rules.PointBlankGun(pawn) != __instance || !Rules.IsLongGun(__instance)) return;
            if (!Rules.IsAdjacentEnemy(pawn, castTarg.Thing)) return;
            if (pawn.stances.curStance is Stance_Warmup warmup && warmup.verb == __instance)
            {
                warmup.ticksLeft = Mathf.RoundToInt(warmup.ticksLeft * CloseQuartersFireMod.Settings.longGunAimFactor);
            }
        }
    }
}
