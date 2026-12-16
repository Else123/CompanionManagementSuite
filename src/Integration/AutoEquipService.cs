using System;
using System.Collections.Generic;
using CompanionSuite.Core;
using CompanionSuite.Diagnostics;
using CompanionSuite.Equip;
using CompanionSuite.Persistence;
using CompanionSuite.Suitability;
using TaleWorlds.CampaignSystem;

namespace CompanionSuite.Integration
{
    /// <summary>
    /// Decides who gets equipped and when. Automation is per hero and per facet: only heroes whose
    /// equip facet is set to <see cref="AutomationLevel.Auto"/> are touched by the automatic pass,
    /// while the manual command equips regardless of level. The player hero is equipped automatically
    /// only for ARMOR and only while the MCM switch is on (<see cref="PlayerArmorSettings"/>, default off);
    /// the player can also be equipped on demand.
    /// </summary>
    public sealed class AutoEquipService
    {
        private readonly CompanionSuiteBehavior _behavior;
        private readonly EquipApplier _applier;

        // Lock state before this inventory session's pass that changed the player's armor; restored when vanilla
        // rolls that pass back (Reset/Cancel), so a rollback is never mistaken for a hand change. Reset at the
        // start of every inventory pass, so a skipped pass leaves nothing to roll back.
        private readonly PlayerArmorRollback _playerArmorRollback = new PlayerArmorRollback();

        public AutoEquipService(CompanionSuiteBehavior behavior, EquipApplier applier)
        {
            _behavior = behavior;
            _applier = applier;
        }

        /// <summary>
        /// Automatic pass, triggered when the inventory screen opens. Only heroes opted into
        /// <see cref="AutomationLevel.Auto"/> are equipped, plus the player's armor if that switch is on.
        /// </summary>
        public int RunAutomaticPass()
        {
            // A new inventory session: no snapshot from an earlier one may survive, whatever this pass does.
            _playerArmorRollback.Begin();

            // An inventory screen can be pushed outside an active campaign (other mods, custom battle);
            // without a campaign there is no player clan to manage.
            if (Campaign.Current == null)
            {
                return 0;
            }

            return Guarded("automatic equip pass (inventory opened)", true, () =>
            {
                // The player goes first (armor only, behind the switch): the player opted in, so a better piece
                // bought or looted is theirs before an Auto companion takes it from the same inventory.
                int changed = RunPlayerArmorPass("inventory");
                int skippedNotAuto = 0;
                foreach (Hero hero in _behavior.ManagedHeroes())
                {
                    if (hero == Hero.MainHero)
                    {
                        continue;
                    }

                    // Away heroes are out of this pass's scope; AwayEquipService owns their skip line.
                    if (!HeroEligibility.IsInMainParty(hero))
                    {
                        continue;
                    }

                    CompanionProfile profile = _behavior.GetProfile(hero);
                    if (profile.EquipAutomation != AutomationLevel.Auto)
                    {
                        skippedNotAuto++;
                        SuiteLog.Skip("equip", hero.Name.ToString(), "auto-equip is " + profile.EquipAutomation + ", not Auto");
                        continue;
                    }

                    changed += EquipWithProfile(hero, profile, "inventory");
                }

                SuiteLog.Trace("heroes not opted into auto-equip: " + skippedNotAuto
                    + (skippedNotAuto > 0
                        ? " (turn it on per hero via Alt+A -> hero -> Auto-equip)"
                        : string.Empty));

                return changed;
            });
        }

        /// <summary>
        /// Daily pass: one equip pass for every Auto hero travelling with the main party, on the same
        /// rules as the inventory-open pass (never locked items, never a downgrade; the player only for
        /// armor behind the switch). Reports each hero's changed slots in <paramref name="changes"/> for the
        /// day's single summary line; no UI of its own. <paramref name="trigger"/> labels the player's
        /// proof-log lines ("daily", or "session-start" for the first round of a session).
        /// </summary>
        public int RunDailyPass(List<EquipChange> changes, string trigger = "daily")
        {
            if (Campaign.Current == null)
            {
                return 0;
            }

            return Guarded("automatic equip pass (daily)", true, () =>
            {
                int total = 0;
                int checkedHeroes = 0;

                // The player first, as in the inventory pass: their opted-in armor upgrade comes before the companions'.
                int playerChanged = RunPlayerArmorPass(trigger);
                if (playerChanged > 0)
                {
                    total += playerChanged;
                    changes.Add(new EquipChange(Hero.MainHero.Name.ToString(), playerChanged));
                }

                foreach (Hero hero in new List<Hero>(_behavior.ManagedHeroes()))
                {
                    if (hero == Hero.MainHero)
                    {
                        continue;
                    }

                    // Away heroes are out of this pass's scope; AwayEquipService owns their skip line.
                    if (!HeroEligibility.IsInMainParty(hero))
                    {
                        continue;
                    }

                    CompanionProfile profile = _behavior.GetProfile(hero);
                    if (profile.EquipAutomation != AutomationLevel.Auto)
                    {
                        SuiteLog.Skip("equip", hero.Name.ToString(), "auto-equip is " + profile.EquipAutomation + ", not Auto");
                        continue;
                    }

                    checkedHeroes++;
                    int changed = EquipWithProfile(hero, profile, "daily");
                    if (changed > 0)
                    {
                        total += changed;
                        changes.Add(new EquipChange(hero.Name.ToString(), changed));
                    }
                }

                SuiteLog.Decision("equip", "daily pass", checkedHeroes + " hero(es) checked", total + " slot(s) changed", null, null);
                return total;
            });
        }

        /// <summary>
        /// The player's armor-only pass (T-0630): better armor from the main party inventory, never gold, never
        /// weapons or the horse, never a downgrade, never a slot the player changed by hand. The switch is
        /// checked first; while it is off nothing is touched and one "switch off" skip line is logged (the
        /// skip dedupe writes it once until the reason changes, so it does not spam). Returns the changed slots.
        /// </summary>
        private int RunPlayerArmorPass(string trigger)
        {
            Hero player = Hero.MainHero;
            if (player == null || player.IsDead || player.Name == null)
            {
                return 0;
            }

            if (player.IsPrisoner)
            {
                SuiteLog.Skip("equip", player.Name.ToString(), "player is a prisoner");
                return 0;
            }

            if (!PlayerArmorSettings.Enabled)
            {
                SuiteLog.Skip("equip", player.Name.ToString(), PlayerArmorRules.SwitchOff);
                return 0;
            }

            PlayerArmorLocks locks = _behavior.PlayerArmor;
            bool inventory = trigger == "inventory";
            string before = inventory ? locks.Serialize() : null;
            int changed = _applier.EquipHero(player, CombatArchetype.Infantry, trigger, null, null, locks);
            if (inventory && changed > 0)
            {
                _playerArmorRollback.Capture(before);
            }

            return changed;
        }

        /// <summary>
        /// Vanilla rolled the last inventory pass back (Reset/Cancel restored the pre-open equipment): put the
        /// player's armor memory back too, otherwise the restored old piece would look like a hand change.
        /// </summary>
        public void RollBackPlayerArmorPass()
        {
            string snapshot = _playerArmorRollback.TakeForRollback();
            if (snapshot == null)
            {
                return;
            }

            _behavior.PlayerArmor.Load(snapshot);
            SuiteLog.Line("equip: inventory pass rolled back by vanilla, player armor memory restored");
        }

        /// <summary>
        /// Whether a hero can be equipped at all. Gear comes out of the main party's inventory, so a
        /// hero who is not travelling with it cannot be reached - equipping a governor two provinces
        /// away would teleport the items to them.
        /// </summary>
        public static bool CanEquip(Hero hero)
        {
            return HeroEligibility.IsInMainParty(hero);
        }

        /// <summary>Equip a single hero on explicit player command, whatever its automation level.</summary>
        public int EquipNow(Hero hero)
        {
            if (hero == null)
            {
                return 0;
            }

            if (hero == Hero.MainHero)
            {
                return Guarded("manual equip: " + hero.Name, false, EquipPlayerManually);
            }

            if (!CanEquip(hero))
            {
                SuiteLog.Skip("equip", hero.Name.ToString(), "manual equip refused: not travelling with the party");
                return 0;
            }

            return Guarded("manual equip: " + hero.Name, false, () => EquipWithProfile(hero, _behavior.GetProfile(hero), "manual"));
        }

        /// <summary>
        /// On-demand equip of the player's own hero: never the full companion equip (weapons, horse), only the
        /// armor-only pass with the hand locks (label "manual"), and only while the MCM switch is on; with the
        /// switch off the player is skipped with a log line.
        /// </summary>
        private int EquipPlayerManually()
        {
            if (PlayerArmorRules.ManualPath(PlayerArmorSettings.Enabled) == ManualPlayerEquip.Skip)
            {
                SuiteLog.Skip("equip", Hero.MainHero.Name.ToString(), PlayerArmorRules.SwitchOff);
                return 0;
            }

            return RunPlayerArmorPass("manual");
        }

        /// <summary>
        /// Equip every hero travelling with the party on explicit player command. The player hero gets
        /// only the armor-only path, and only while the MCM switch is on (<see cref="EquipPlayerManually"/>).
        /// </summary>
        public int EquipAllNow()
        {
            return Guarded("manual equip: everyone", false, () =>
            {
                List<Hero> heroes = new List<Hero>(_behavior.ManagedHeroes());

                // The player first, as in the automatic passes.
                int changed = heroes.Contains(Hero.MainHero) ? EquipPlayerManually() : 0;
                int skippedAway = 0;
                foreach (Hero hero in heroes)
                {
                    if (hero == Hero.MainHero)
                    {
                        continue;
                    }

                    if (!CanEquip(hero))
                    {
                        skippedAway++;
                        SuiteLog.Skip("equip", hero.Name.ToString(), "not travelling with the party");
                        continue;
                    }

                    changed += EquipWithProfile(hero, _behavior.GetProfile(hero), "manual");
                }

                if (skippedAway > 0)
                {
                    SuiteLog.Trace("heroes away from the party (governors, own parties): " + skippedAway);
                }

                return changed;
            });
        }

        /// <summary>
        /// Runs a pass inside a logged section, turning any fault into a log entry instead of an
        /// unexplained crash mid-game - the whole point of a playtest trace.
        /// </summary>
        private static int Guarded(string what, bool quietWhenUnchanged, Func<int> pass)
        {
            using (PassScope scope = SuiteLog.Pass(what, quietWhenUnchanged))
            {
                try
                {
                    int changed = pass();
                    scope.Complete(changed > 0, "total slots changed: " + changed);
                    return changed;
                }
                catch (Exception ex)
                {
                    SuiteLog.Error(what, ex);
                    SuiteLog.Count("equip", ProofOutcome.Failed);
                    scope.Fail("aborted after error");
                    return 0;
                }
            }
        }

        private int EquipWithProfile(Hero hero, CompanionProfile profile, string trigger)
        {
            if (hero == Hero.MainHero)
            {
                // Safety net: the player never gets the full companion equip, whatever the caller.
                SuiteLog.Skip("equip", hero.Name.ToString(), "full equip refused for the player");
                return 0;
            }

            string source;
            CombatArchetype archetype = ResolveArchetype(hero, profile, out source);

            SuiteLog.Trace(hero.Name + ": archetype " + archetype + " from " + source
                + ", equip automation " + profile.EquipAutomation);

            return _applier.EquipHero(hero, archetype, trigger);
        }

        /// <summary>
        /// The role a hero is equipped as: the pinned archetype, else the live suggestion (skills change),
        /// with a fallback role for a hero without any weapon skill instead of skipping them. Shared with
        /// the away pass so both equip the same way.
        /// </summary>
        internal CombatArchetype ResolveArchetype(Hero hero, CompanionProfile profile, out string source)
        {
            CombatArchetype archetype = profile.Archetype;
            source = "pinned";
            if (profile.ArchetypeSource != ValueSource.ManualOverride || archetype == CombatArchetype.Undefined)
            {
                ArchetypeSuggestion suggestion = ArchetypeFallback.Resolve(
                    _behavior.ApplySuggestion(hero), new HeroStatsAdapter(hero));
                archetype = suggestion.Archetype;
                source = "live suggestion (" + suggestion.Reason + ")";
            }

            return archetype;
        }
    }
}
