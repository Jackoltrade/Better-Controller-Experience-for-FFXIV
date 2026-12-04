// SPDX-License-Identifier: GPL-3.0-only
#nullable enable
using System;
using Dalamud.Configuration;
using DualSenseLighting.Core;
using DualSenseLighting.Ui;

namespace DualSenseLighting;

public sealed class Configuration : HapticPreferences, IPluginConfiguration
{
    public int Version { get; set; } = 1;
    public UiLanguage Language { get; set; } = UiLanguage.English;
    public bool HasSeenGeneralInfo { get; set; }
    public bool HasCompletedSetup { get; set; }
#if BCEF_DIAGNOSTICS
    public bool HasAcknowledgedRecording { get; set; }
#endif
    public bool Enabled { get; set; } = true;
    public LightingEffect Effect { get; set; }
    public byte Red { get; set; } = 119;
    public byte Green { get; set; } = 255;
    public byte Blue { get; set; }
    public byte SecondaryRed { get; set; }
    public byte SecondaryGreen { get; set; } = 160;
    public byte SecondaryBlue { get; set; } = 255;
    public float Brightness { get; set; } = 1;
    public float CycleSeconds { get; set; } = 8;
    public byte PlayerLights { get; set; }
    public PlayerIndicatorMode PlayerMode { get; set; } = PlayerIndicatorMode.Animation;
    public PlayerIndicatorAnimation PlayerAnimation { get; set; } = PlayerIndicatorAnimation.Steady;
    public float PlayerCycleSeconds { get; set; } = 2;
    public float SfxSensitivity { get; set; } = 8;
    public float SfxNoiseGate { get; set; } = 0.002f;
    public float SfxReleaseSeconds { get; set; } = 0.18f;
    public bool SfxAutomaticGate { get; set; } = true;
    public SfxSource AudioSource { get; set; } = SfxSource.PlayerOnly;
    public bool UsePvpHaptics { get; set; }
    public PvpHapticProfile? PvpHaptics { get; set; }
    // Read the pause preferences saved by the earlier development build.
    public bool PausePlayerSfxInPvp { get; set; }
    public bool PauseScreenEffectsInPvp { get; set; }
    public bool PauseFootstepAmplificationInPvp { get; set; }

    internal HapticPreferences HapticsFor(bool inPvp) =>
        inPvp && UsePvpHaptics && PvpHaptics is { } profile ? profile : this;

    internal bool AnyHapticsEnabled => HapticEnabled || (UsePvpHaptics && PvpHaptics?.HapticEnabled == true);

    public bool IsFeatureEnabled(ControllerFeature feature, bool inPvp = false) =>
        feature == ControllerFeature.Lighting ? Enabled : HapticsFor(inPvp).GetFeature(feature);

    public bool SetFeature(ControllerFeature feature, FeatureSwitch operation, bool inPvp = false)
    {
        var current = IsFeatureEnabled(feature, inPvp);
        var enabled = operation switch
        {
            FeatureSwitch.On => true,
            FeatureSwitch.Off => false,
            FeatureSwitch.Toggle => !current,
            _ => throw new ArgumentOutOfRangeException(nameof(operation)),
        };
        if (enabled == current) return false;
        if (feature == ControllerFeature.Lighting) Enabled = enabled;
        else HapticsFor(inPvp).SetHapticFeature(feature, enabled);
        return true;
    }

    public void ResetHapticsToDefaults() => new HapticPreferences().CopyTo(this);

    internal void ResetPvpHapticsToDefaults() => PvpHaptics = new();

    public void ResetLightingToDefaults()
    {
        var defaults = new Configuration();
        Enabled = defaults.Enabled;
        Effect = defaults.Effect;
        Red = defaults.Red;
        Green = defaults.Green;
        Blue = defaults.Blue;
        SecondaryRed = defaults.SecondaryRed;
        SecondaryGreen = defaults.SecondaryGreen;
        SecondaryBlue = defaults.SecondaryBlue;
        Brightness = defaults.Brightness;
        CycleSeconds = defaults.CycleSeconds;
        PlayerLights = defaults.PlayerLights;
        PlayerMode = defaults.PlayerMode;
        PlayerAnimation = defaults.PlayerAnimation;
        PlayerCycleSeconds = defaults.PlayerCycleSeconds;
        SfxSensitivity = defaults.SfxSensitivity;
        SfxNoiseGate = defaults.SfxNoiseGate;
        SfxReleaseSeconds = defaults.SfxReleaseSeconds;
        SfxAutomaticGate = defaults.SfxAutomaticGate;
        AudioSource = defaults.AudioSource;
    }

    public void CompleteSetup(bool lighting, bool haptics)
    {
        Enabled = lighting;
        HapticEnabled = haptics;
        HasCompletedSetup = HasSeenGeneralInfo = true;
    }

#if BCEF_DIAGNOSTICS
    public bool CanRecordDiagnostics() => HasCompletedSetup && HasAcknowledgedRecording;
#endif

    internal PvpHapticProfile CreatePvpHaptics()
    {
        var profile = new PvpHapticProfile();
        CopyTo(profile);
        return profile;
    }

    internal bool MigratePvpHaptics()
    {
        var changed = false;
        if (PvpHaptics is { } previous &&
            (previous.PlayerSfx.HasValue || previous.PlayerStrength.HasValue ||
             previous.ScreenEffects.HasValue || previous.ScreenStrength.HasValue))
        {
            // Previous profiles stored only the three effect choices and strengths.
            var profile = CreatePvpHaptics();
            profile.CharacterHaptics = previous.PlayerSfx ?? profile.CharacterHaptics;
            profile.CombatHaptics |= profile.CharacterHaptics;
            profile.HapticStrength = previous.PlayerStrength ?? profile.HapticStrength;
            profile.HapticScreenEffects = previous.ScreenEffects ?? profile.HapticScreenEffects;
            profile.HapticScreenStrength = previous.ScreenStrength ?? profile.HapticScreenStrength;
            profile.FootstepAmplifier = previous.FootstepAmplifier;
            profile.FootstepMultiplier = previous.FootstepMultiplier;
            PvpHaptics = profile;
            changed = true;
        }
        if (!PausePlayerSfxInPvp && !PauseScreenEffectsInPvp && !PauseFootstepAmplificationInPvp)
        {
            if (!UsePvpHaptics || PvpHaptics != null) return changed;
            PvpHaptics = CreatePvpHaptics();
            return true;
        }
        if (PvpHaptics == null)
        {
            var profile = CreatePvpHaptics();
            profile.CharacterHaptics &= !PausePlayerSfxInPvp;
            profile.HapticScreenEffects &= !PauseScreenEffectsInPvp;
            profile.FootstepAmplifier &= !PauseFootstepAmplificationInPvp;
            PvpHaptics = profile;
            UsePvpHaptics = true;
        }
        PausePlayerSfxInPvp = PauseScreenEffectsInPvp = PauseFootstepAmplificationInPvp = false;
        return true;
    }

    public HapticSettings HapticsSnapshot(bool requireSetup = false, bool inPvp = false) =>
        HapticsFor(inPvp).CreateSnapshot(!requireSetup || HasCompletedSetup, inPvp);

    public LightingSettings Snapshot(bool requireSetup = false) => new LightingSettings(Enabled && (!requireSetup || HasCompletedSetup), Effect, Red, Green, Blue,
        Brightness, CycleSeconds, PlayerLights, PlayerAnimation, PlayerCycleSeconds,
        SecondaryRed, SecondaryGreen, SecondaryBlue, SfxSensitivity, SfxNoiseGate, SfxReleaseSeconds, SfxAutomaticGate, AudioSource, PlayerMode).Normalize();
}

public class HapticPreferences
{
    public HapticOutputMode HapticOutput { get; set; } = HapticOutputMode.Automatic;
    // -1 selects the first connected XInput slot; 0–3 select a specific controller.
    public int RumbleController { get; set; } = -1;
    public float RumbleStrength { get; set; } = 0.5f;
    public int RumblePulseMilliseconds { get; set; } = RumblePulse.DefaultMilliseconds;
    public float BluetoothMotorBalance { get; set; } = HapticSettings.DefaultBluetoothMotorBalance;
    public bool HapticEnabled { get; set; } = true;
    public bool CombatHaptics { get; set; } = true;
    public bool CharacterHaptics { get; set; } = true;
    public float HapticStrength { get; set; } = 0.25f;
    public bool HapticBossEnabled { get; set; } = true;
    public bool HapticRegularEnemyEnabled { get; set; } = true;
    public float HapticEnemyStrength { get; set; } = 1;
    public bool HapticHitReactions { get; set; }
    public bool HapticScreenEffects { get; set; } = true;
    public float HapticScreenStrength { get; set; } = 0.25f;
    public bool SpatialHaptics { get; set; } = true;
    public bool HapticDistanceFalloff { get; set; } = true;
    public HapticDistanceOrigin HapticDistanceSource { get; set; } = HapticDistanceOrigin.Character;
    public bool HapticAutomaticDistance { get; set; } = true;
    // Keep previous camera limits for the Camera option; character limits are independent.
    public float HapticNearDistance { get; set; } = HapticSettings.RecommendedNearDistance;
    public float HapticFarDistance { get; set; } = HapticSettings.RecommendedFarDistance;
    public float HapticCharacterNearDistance { get; set; } = HapticSettings.RecommendedNearDistance;
    public float HapticCharacterFarDistance { get; set; } = HapticSettings.RecommendedFarDistance;
    public bool HapticFollowImpact { get; set; } = true;
    public float HapticImpactBias { get; set; } = 1;
    public bool FootstepAmplifier { get; set; }
    public float FootstepMultiplier { get; set; } = 6;

    internal bool GetFeature(ControllerFeature feature) => feature switch
    {
        ControllerFeature.Haptics => HapticEnabled,
        ControllerFeature.CombatHaptics => CombatHaptics,
        ControllerFeature.PlayerSfx => CharacterHaptics,
        ControllerFeature.Footsteps => FootstepAmplifier,
        ControllerFeature.SpatialHaptics => SpatialHaptics,
        ControllerFeature.DistanceFade => HapticDistanceFalloff,
        ControllerFeature.FollowImpact => HapticFollowImpact,
        _ => throw new ArgumentOutOfRangeException(nameof(feature)),
    };

    internal void SetHapticFeature(ControllerFeature feature, bool enabled)
    {
        switch (feature)
        {
            case ControllerFeature.Haptics: HapticEnabled = enabled; break;
            case ControllerFeature.CombatHaptics: CombatHaptics = enabled; break;
            case ControllerFeature.PlayerSfx: CharacterHaptics = enabled; break;
            case ControllerFeature.Footsteps: FootstepAmplifier = enabled; break;
            case ControllerFeature.SpatialHaptics: SpatialHaptics = enabled; break;
            case ControllerFeature.DistanceFade: HapticDistanceFalloff = enabled; break;
            case ControllerFeature.FollowImpact: HapticFollowImpact = enabled; break;
            default: throw new ArgumentOutOfRangeException(nameof(feature));
        }
    }

    internal void CopyTo(HapticPreferences target)
    {
        target.HapticOutput = HapticOutput;
        target.RumbleController = RumbleController;
        target.RumbleStrength = RumbleStrength;
        target.RumblePulseMilliseconds = RumblePulseMilliseconds;
        target.BluetoothMotorBalance = BluetoothMotorBalance;
        target.HapticEnabled = HapticEnabled;
        target.CombatHaptics = CombatHaptics;
        target.CharacterHaptics = CharacterHaptics;
        target.HapticStrength = HapticStrength;
        target.HapticBossEnabled = HapticBossEnabled;
        target.HapticRegularEnemyEnabled = HapticRegularEnemyEnabled;
        target.HapticEnemyStrength = HapticEnemyStrength;
        target.HapticHitReactions = HapticHitReactions;
        target.HapticScreenEffects = HapticScreenEffects;
        target.HapticScreenStrength = HapticScreenStrength;
        target.SpatialHaptics = SpatialHaptics;
        target.HapticDistanceFalloff = HapticDistanceFalloff;
        target.HapticDistanceSource = HapticDistanceSource;
        target.HapticAutomaticDistance = HapticAutomaticDistance;
        target.HapticNearDistance = HapticNearDistance;
        target.HapticFarDistance = HapticFarDistance;
        target.HapticCharacterNearDistance = HapticCharacterNearDistance;
        target.HapticCharacterFarDistance = HapticCharacterFarDistance;
        target.HapticFollowImpact = HapticFollowImpact;
        target.HapticImpactBias = HapticImpactBias;
        target.FootstepAmplifier = FootstepAmplifier;
        target.FootstepMultiplier = FootstepMultiplier;
    }

    internal HapticSettings CreateSnapshot(bool setupAllowed = true, bool inPvp = false)
    {
        var master = HapticEnabled && setupAllowed;
        var combat = master && CombatHaptics;
        var camera = HapticDistanceSource == HapticDistanceOrigin.Camera;
        return new HapticSettings(
            Enabled: combat && CharacterHaptics, Strength: HapticStrength,
            BossEnabled: combat && !inPvp && HapticBossEnabled, RegularEnemyEnabled: combat && HapticRegularEnemyEnabled,
            HitReactions: combat && !inPvp && HapticHitReactions, EnemyStrength: HapticEnemyStrength,
            Spatial: SpatialHaptics, DistanceFalloff: HapticDistanceFalloff,
            NearDistance: camera ? HapticNearDistance : HapticCharacterNearDistance,
            FarDistance: camera ? HapticFarDistance : HapticCharacterFarDistance,
            AutomaticDistance: HapticAutomaticDistance, DistanceOrigin: HapticDistanceSource,
            FollowImpact: HapticFollowImpact, ImpactBias: HapticImpactBias,
            FootstepAmplifier: master && FootstepAmplifier, FootstepMultiplier: FootstepMultiplier,
            ScreenEffects: master && HapticScreenEffects, ScreenStrength: HapticScreenStrength,
            OutputMode: HapticOutput, RumbleController: RumbleController,
            RumbleStrength: RumbleStrength, RumblePulseMilliseconds: RumblePulseMilliseconds,
            BluetoothMotorBalance: BluetoothMotorBalance).Normalize();
    }
}

public sealed class PvpHapticProfile : HapticPreferences
{
    // Read the previous, smaller PvP profile before migrating it on load.
    public bool? PlayerSfx { get; set; }
    public float? PlayerStrength { get; set; }
    public bool? ScreenEffects { get; set; }
    public float? ScreenStrength { get; set; }
}
