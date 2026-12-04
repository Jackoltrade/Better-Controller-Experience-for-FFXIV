// SPDX-License-Identifier: GPL-3.0-only
#nullable enable
using System;
using System.Linq;
using System.Text.Json;
using DualSenseLighting;
using DualSenseLighting.Core;
using DualSenseLighting.Ui;

// The configuration contract is the only Dalamud dependency of Configuration.cs.
// Keep these tests independent of a game installation while compiling the actual class.
namespace Dalamud.Configuration
{
    public interface IPluginConfiguration { int Version { get; set; } }
}

internal static class HapticConfigurationChecks
{
    internal static void Run(Action<bool, string> check)
    {
        for (var mask = 0; mask < 64; mask++)
        {
            var config = new Configuration
            {
                CharacterHaptics = (mask & 1) != 0,
                HapticBossEnabled = (mask & 2) != 0,
                HapticRegularEnemyEnabled = (mask & 4) != 0,
                FootstepAmplifier = (mask & 8) != 0,
                HapticHitReactions = (mask & 16) != 0,
                HapticScreenEffects = (mask & 32) != 0, HapticScreenStrength = 0.33f,
                HapticStrength = 0.63f, HapticEnemyStrength = 0.42f, FootstepMultiplier = 3,
                HapticImpactBias = 0.37f, HapticAutomaticDistance = false,
                HapticCharacterNearDistance = 4, HapticCharacterFarDistance = 21,
                Language = UiLanguage.Japanese, Red = 57, HasSeenGeneralInfo = true,
            };
            var saved = JsonSerializer.Serialize(config);
            var lighting = config.Snapshot();
            var selected = config.HapticsSnapshot();
            check(selected.Enabled == ((mask & 1) != 0) && selected.BossEnabled == ((mask & 2) != 0) &&
                selected.RegularEnemyEnabled == ((mask & 4) != 0) && selected.FootstepAmplifier == ((mask & 8) != 0) &&
                selected.HitReactions == ((mask & 16) != 0) && selected.ScreenEffects == ((mask & 32) != 0) && selected.ScreenStrength == 0.33f,
                "Master-on did not preserve the selected haptic categories");

            // Exercise every category selection with both independent group switches.
            // Combat pauses its four sources, while footsteps and screen effects need only the full master.
            for (var switches = 0; switches < 4; switches++)
            {
                config.HapticEnabled = (switches & 1) != 0;
                config.CombatHaptics = (switches & 2) != 0;
                var effective = config.HapticsSnapshot();
                var master = config.HapticEnabled; var combat = master && config.CombatHaptics;
                check(effective.Enabled == (combat && config.CharacterHaptics) &&
                    effective.BossEnabled == (combat && config.HapticBossEnabled) &&
                    effective.RegularEnemyEnabled == (combat && config.HapticRegularEnemyEnabled) &&
                    effective.HitReactions == (combat && config.HapticHitReactions) &&
                    effective.FootstepAmplifier == (master && config.FootstepAmplifier) &&
                    effective.ScreenEffects == (master && config.HapticScreenEffects),
                    "Master/combat switches changed category choices or gated a non-combat source with combat");
                check(effective.CombatEnabled == (combat && (mask & 23) != 0) &&
                    effective.NeedsAudio == (master && ((mask & 40) != 0 || config.CombatHaptics && (mask & 23) != 0)),
                    "The audio requirement did not follow the effective combat, footstep and screen categories");
                check(effective.AdditionalGain(true, 2, 0, false) == (combat && config.CharacterHaptics ? 0.63f : 0) &&
                    effective.AdditionalGain(false, 10, 0, false, EnemySoundKind.Boss) == (combat && config.HapticBossEnabled ? 0.42f : 0) &&
                    effective.AdditionalGain(false, 2, 0, false, EnemySoundKind.Regular) == (combat && config.HapticRegularEnemyEnabled ? 0.42f : 0) &&
                    effective.AdditionalGain(true, 2, 0, false, hitReaction: true) == (combat && config.HapticHitReactions ? 0.42f : 0) &&
                    effective.AdditionalGain(false, 5, 0, false, EnemySoundKind.Boss, arenaEffect: true) == (combat && config.HapticBossEnabled ? 0.42f : 0) &&
                    effective.NativeFootstepExtraGain(6, true, 1) == (master && config.FootstepAmplifier ? 2 : 0),
                    "A disabled group leaked feedback or combat-off suppressed the independent footstep send");
            }
            config.HapticEnabled = config.CombatHaptics = true;
            config.SetFeature(ControllerFeature.Haptics, FeatureSwitch.Off);
            var paused = config.HapticsSnapshot();
            check(!paused.NeedsAudio && !paused.Enabled && !paused.EnemiesEnabled && !paused.FootstepAmplifier && !paused.HitReactions && !paused.ScreenEffects &&
                paused.AdditionalGain(true, 2, 0, false) == 0 &&
                paused.AdditionalGain(false, 2, 0, false, EnemySoundKind.Boss) == 0 &&
                paused.AdditionalGain(false, 2, 0, false, EnemySoundKind.Regular) == 0 &&
                paused.NativeFootstepExtraGain(6, true, 1) == 0,
                "Master-off leaked player, boss, regular-enemy or amplified-footstep feedback");
            check(config.Snapshot() == lighting, "The haptic master switch changed lighting");
            var reloaded = JsonSerializer.Deserialize<Configuration>(JsonSerializer.Serialize(config))!;
            check(!reloaded.HapticEnabled && !reloaded.HapticsSnapshot().NeedsAudio,
                "Reloading silently enabled paused haptics");
            reloaded.SetFeature(ControllerFeature.Haptics, FeatureSwitch.On);
            check(reloaded.HapticsSnapshot() == selected && JsonSerializer.Serialize(reloaded) == saved,
                "Master toggle or reload cleared category choices, levels, distance settings or unrelated preferences");

            config.HapticEnabled = true;
            config.SetFeature(ControllerFeature.CombatHaptics, FeatureSwitch.Off);
            var combatPaused = config.HapticsSnapshot();
            check(!combatPaused.CombatEnabled && combatPaused.FootstepAmplifier == selected.FootstepAmplifier &&
                combatPaused.ScreenEffects == selected.ScreenEffects && config.Snapshot() == lighting,
                "Combat-off disabled footsteps, screen effects or lighting");
            reloaded = JsonSerializer.Deserialize<Configuration>(JsonSerializer.Serialize(config))!;
            check(reloaded.HapticEnabled && !reloaded.CombatHaptics && reloaded.HapticsSnapshot() == combatPaused,
                "Reloading lost the independent combat pause");
            reloaded.SetFeature(ControllerFeature.CombatHaptics, FeatureSwitch.On);
            check(reloaded.HapticsSnapshot() == selected && JsonSerializer.Serialize(reloaded) == saved,
                "Combat pause/reload erased a category or changed a saved setting");

            // Existing configurations omitted the new combat group, and older ones also omitted the master.
            var oldJson = saved.Replace("\"CombatHaptics\":true,", "");
            check(!oldJson.Contains("\"CombatHaptics\"", StringComparison.Ordinal),
                "The legacy migration fixture still serialized the new combat switch");
            var old = JsonSerializer.Deserialize<Configuration>(oldJson)!;
            check(old.HapticEnabled && old.CombatHaptics && old.HapticsSnapshot() == selected,
                "Adding the combat switch changed an existing configuration's selected behavior");
            old = JsonSerializer.Deserialize<Configuration>(oldJson.Replace("\"HapticEnabled\":true,", ""))!;
            check(old.HapticEnabled && old.CombatHaptics && old.HapticsSnapshot() == selected,
                "A configuration predating both group switches lost its existing choices");
            old = JsonSerializer.Deserialize<Configuration>(oldJson.Replace("\"HapticEnabled\":true", "\"HapticEnabled\":false"))!;
            check(!old.HapticEnabled && old.CombatHaptics && !old.HapticsSnapshot().NeedsAudio,
                "The new combat default bypassed an existing disabled master");
        }

        var commands = new Configuration { HapticEnabled = false, CombatHaptics = false, CharacterHaptics = false };
        commands.SetFeature(ControllerFeature.PlayerSfx, FeatureSwitch.On);
        commands.SetFeature(ControllerFeature.Footsteps, FeatureSwitch.On);
        check(!commands.HapticEnabled && commands.CharacterHaptics && commands.FootstepAmplifier && !commands.HapticsSnapshot().NeedsAudio,
            "A category command bypassed or silently enabled the master switch");
        commands.SetFeature(ControllerFeature.CombatHaptics, FeatureSwitch.On);
        check(!commands.HapticEnabled && commands.CombatHaptics && !commands.HapticsSnapshot().NeedsAudio,
            "The combat command silently enabled the full haptic master");
        commands.SetFeature(ControllerFeature.Haptics, FeatureSwitch.On);
        check(commands.HapticsSnapshot() is { Enabled: true, FootstepAmplifier: true },
            "The master command failed to resume saved category commands");
        commands.SetFeature(ControllerFeature.CombatHaptics, FeatureSwitch.Off);
        check(commands.HapticEnabled && commands.CharacterHaptics &&
            commands.HapticsSnapshot() is { Enabled: false, FootstepAmplifier: true },
            "The combat command changed the master, saved player choice or independent footsteps");

        var properties = typeof(Configuration).GetProperties().Where(p => p.CanRead && p.CanWrite).ToArray();
        foreach (var feature in Enum.GetValues<ControllerFeature>())
        {
            var config = new Configuration();
            var before = properties.ToDictionary(p => p.Name, p => p.GetValue(config));
            config.SetFeature(feature, FeatureSwitch.Toggle);
            var changed = properties.Where(p => !Equals(before[p.Name], p.GetValue(config))).Select(p => p.Name).ToArray();
            var expectedProperty = feature switch
            {
                ControllerFeature.Lighting => nameof(Configuration.Enabled),
                ControllerFeature.Haptics => nameof(Configuration.HapticEnabled),
                ControllerFeature.CombatHaptics => nameof(Configuration.CombatHaptics),
                ControllerFeature.PlayerSfx => nameof(Configuration.CharacterHaptics),
                ControllerFeature.Footsteps => nameof(Configuration.FootstepAmplifier),
                ControllerFeature.SpatialHaptics => nameof(Configuration.SpatialHaptics),
                ControllerFeature.DistanceFade => nameof(Configuration.HapticDistanceFalloff),
                ControllerFeature.FollowImpact => nameof(Configuration.HapticFollowImpact),
                _ => throw new ArgumentOutOfRangeException(nameof(feature)),
            };
            check(changed.Length == 1 && changed[0] == expectedProperty &&
                config.IsFeatureEnabled(feature) == !(bool)before[expectedProperty]!,
                "A feature command changed the wrong setting or reported a different feature state");
            check(!config.SetFeature(feature, config.IsFeatureEnabled(feature) ? FeatureSwitch.On : FeatureSwitch.Off),
                "Reapplying the current feature state reported a change");
        }
        CheckLegacyPatternPreferences(check);
        CheckPvpPreferences(check);
        commands.HapticEnabled = false;
        commands.CombatHaptics = false;
        commands.Language = UiLanguage.Chinese;
        commands.Red = 17;
        commands.ResetHapticsToDefaults();
        check(commands.HapticEnabled && commands.CombatHaptics && commands.HapticsSnapshot() == new Configuration().HapticsSnapshot() &&
            commands.Language == UiLanguage.Chinese && commands.Red == 17,
            "Reset did not restore the master/category defaults or changed another tab/language");
        commands.HapticEnabled = false;
        commands.CombatHaptics = false;
        commands.ResetLightingToDefaults();
        check(!commands.HapticEnabled && !commands.CombatHaptics, "Resetting lighting changed a haptic group switch");
    }

    private static void CheckPvpPreferences(Action<bool, string> check)
    {
        var config = JsonSerializer.Deserialize<Configuration>("{}")!;
        config.FootstepAmplifier = config.HapticHitReactions = true;
        var pveHaptics = config.HapticsSnapshot();
        check(config.HapticsSnapshot(inPvp: true) == pveHaptics with
                { BossEnabled = false, HitReactions = false },
            "The usual profile did not allow only regular enemy haptics in PvP");

        var legacy = JsonSerializer.Deserialize<Configuration>("{\"PauseScreenEffectsInPvp\":true,\"FootstepAmplifier\":true}")!;
        check(legacy.MigratePvpHaptics() && legacy.UsePvpHaptics && !legacy.MigratePvpHaptics() &&
            legacy.HapticsSnapshot(inPvp: true) is { Enabled: true, ScreenEffects: false, FootstepAmplifier: true } &&
            legacy.HapticsSnapshot().ScreenEffects, "Migrating old pauses lost the PvP selection or changed PvE");

        var previousProfile = JsonSerializer.Deserialize<Configuration>(
            "{\"UsePvpHaptics\":true,\"HapticOutput\":2,\"PvpHaptics\":{\"PlayerSfx\":false,\"PlayerStrength\":0.55,\"ScreenEffects\":true,\"ScreenStrength\":0.4,\"FootstepAmplifier\":true,\"FootstepMultiplier\":2}}")!;
        check(previousProfile.MigratePvpHaptics() && !previousProfile.MigratePvpHaptics() &&
            previousProfile.HapticsSnapshot(inPvp: true) is { Enabled: false, Strength: 0.55f, ScreenStrength: 0.4f,
                FootstepAmplifier: true, FootstepMultiplier: 2, OutputMode: HapticOutputMode.XInput },
            "Migrating an older PvP profile lost its saved controls or inherited output choice");

        config.PvpHaptics = config.CreatePvpHaptics();
        config.PvpHaptics.HapticStrength = 0.55f;
        config.PvpHaptics.CharacterHaptics = false;
        config.PvpHaptics.HapticScreenStrength = 0.4f;
        config.PvpHaptics.FootstepMultiplier = 2;
        config.PvpHaptics.HapticOutput = HapticOutputMode.DualSense;
        config.PvpHaptics.SpatialHaptics = false;
        config.UsePvpHaptics = true;
        config = JsonSerializer.Deserialize<Configuration>(JsonSerializer.Serialize(config))!;
        var pvp = config.HapticsSnapshot(inPvp: true);
        check(pvp is { Enabled: false, Strength: 0.55f, ScreenEffects: true, ScreenStrength: 0.4f,
                FootstepAmplifier: true, FootstepMultiplier: 2, BossEnabled: false, RegularEnemyEnabled: true, HitReactions: false,
                OutputMode: HapticOutputMode.DualSense, Spatial: false } &&
            config.HapticsSnapshot() == pveHaptics, "The saved PvP profile did not apply independently of PvE");
        check(!config.HapticsSnapshot(requireSetup: true, inPvp: true).NeedsAudio,
            "The PvP profile bypassed setup consent");
        config.PvpHaptics!.HapticRegularEnemyEnabled = false;
        check(!config.HapticsSnapshot(inPvp: true).CombatEnabled && config.HapticsSnapshot().RegularEnemyEnabled,
            "Disabling NPC skill haptics in the PvP profile affected the ordinary profile or left combat active");
        config.PvpHaptics.HapticRegularEnemyEnabled = true;
        config.PvpHaptics.CombatHaptics = false;
        check(!config.HapticsSnapshot(inPvp: true).RegularEnemyEnabled,
            "The PvP combat switch did not disable NPC skill haptics");
        config.PvpHaptics.CombatHaptics = true;
        config.PvpHaptics.HapticEnabled = false;
        check(!config.HapticsSnapshot(inPvp: true).NeedsAudio && config.HapticsSnapshot().NeedsAudio,
            "The PvP master switch did not act independently of PvE");
        config.PvpHaptics.HapticEnabled = true;

        config.UsePvpHaptics = false;
        check(config.HapticsSnapshot(inPvp: true).ScreenStrength == pveHaptics.ScreenStrength,
            "Disabling the profile did not return PvP to the usual strength");
        config.UsePvpHaptics = true;
        check(config.HapticsSnapshot(inPvp: true) == pvp, "Re-enabling the PvP profile lost its preferences");
        check(config.SetFeature(ControllerFeature.PlayerSfx, FeatureSwitch.On, inPvp: true) &&
            config.SetFeature(ControllerFeature.Footsteps, FeatureSwitch.Off, inPvp: true) &&
            config.IsFeatureEnabled(ControllerFeature.PlayerSfx, inPvp: true) &&
            config.HapticsSnapshot(inPvp: true) is { Enabled: true, FootstepAmplifier: false } &&
            config.HapticsSnapshot() == pveHaptics, "Feature commands changed the wrong profile in PvP");
        config.ResetLightingToDefaults();
        check(config.UsePvpHaptics && config.PvpHaptics?.HapticScreenStrength == 0.4f, "Lighting reset changed the PvP haptics profile");
        config.ResetPvpHapticsToDefaults();
        check(config.UsePvpHaptics && config.HapticsSnapshot() == pveHaptics &&
            config.HapticsSnapshot(inPvp: true) == new Configuration().HapticsSnapshot(inPvp: true),
            "PvP reset changed ordinary haptics or hid the PvP tab");
        config.ResetHapticsToDefaults();
        check(config.UsePvpHaptics && config.PvpHaptics != null, "Resetting ordinary haptics hid the PvP tab");
    }

    private static void CheckLegacyPatternPreferences(Action<bool, string> check)
    {
        var old = JsonSerializer.Deserialize<Configuration>(
            "{\"HapticScreenPatternFade\":false,\"HapticScreenPatternMinimum\":0.5}")!;
        check(old.HapticsSnapshot() == new Configuration().HapticsSnapshot(),
            "Removed experimental filter settings changed current haptic configuration");
        var saved = JsonSerializer.Serialize(old);
        check(!saved.Contains("HapticScreenPattern", StringComparison.Ordinal),
            "Removed experimental filter settings remained in saved configuration");
    }
}
