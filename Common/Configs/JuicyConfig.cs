using System.Collections.Generic;
using System.ComponentModel;
using Terraria;
using Terraria.ModLoader;
using Terraria.ModLoader.Config;

namespace JuicyMod.Common.Configs
{
	public class JuicyConfig : ModConfig
	{
		public override ConfigScope Mode => ConfigScope.ClientSide;

		public static JuicyConfig Instance => ModContent.GetInstance<JuicyConfig>();

		[Header("General")]
		[DefaultValue(true)]
		public bool Enabled;

		[DefaultValue(1f)]
		[Range(0f, 2f)]
		[Increment(0.05f)]
		[Slider]
		public float Intensity;

		[Header("Enemies")]
		[DefaultValue(true)]
		public bool HitFlash;

		[DefaultValue(0.1f)]
		[Range(0.02f, 0.4f)]
		[Increment(0.01f)]
		[Slider]
		public float HitFlashFade;

		[DefaultValue(true)]
		public bool KillFlash;

		[DefaultValue(true)]
		public bool HitFreeze;

		[DefaultValue(true)]
		public bool HitStop;

		[DefaultValue(true)]
		public bool HitSquash;

		[DefaultValue(true)]
		public bool KnockbackTilt;

		[DefaultValue(true)]
		public bool DamageNumbers;

		[DefaultValue(true)]
		public bool Blood;

		[DefaultValue(true)]
		public bool BloodStains;

		[DefaultValue(true)]
		public bool Gibs;

		[DefaultValue(360)]
		[Range(0, 1200)]
		[Increment(10)]
		[Slider]
		public int GibLimit;

		[DefaultValue(true)]
		public bool ImpactSparks;

		[DefaultValue(true)]
		public bool SoundVariety;

		[Header("Interface")]
		[DefaultValue(true)]
		public bool SlotHover;

		[DefaultValue(true)]
		public bool ItemPickup;

		[DefaultValue(true)]
		public bool CursorItem;

		[DefaultValue(true)]
		public bool HotbarFrame;

		[DefaultValue(true)]
		public bool SlotAppear;

		[DefaultValue(true)]
		public bool TooltipFade;

		[DefaultValue(true)]
		public bool StackPulse;

		[DefaultValue(true)]
		public bool HeartShake;

		[DefaultValue(true)]
		public bool HealthBarTrail;

		[DefaultValue(true)]
		public bool BrightHealthBars;

		[Header("World")]
		[DefaultValue(true)]
		public bool DoorAnimation;

		[DefaultValue(true)]
		public bool ChestAnimation;

		[DefaultValue(true)]
		public bool BlockPlaceAnimation;

		[DefaultValue(true)]
		public bool FurniturePlaceAnimation;

		[DefaultValue(true)]
		public bool BlockHitAnimation;

		[DefaultValue(true)]
		public bool TreeChop;

		[DefaultValue(true)]
		public bool BlockShards;

		[DefaultValue(true)]
		public bool TorchFlicker;

		[DefaultValue(true)]
		public bool WaterSplash;

		[DefaultValue(true)]
		public bool GrassSway;

		[DefaultValue(true)]
		public bool DigPitch;

		[Header("Player")]
		[DefaultValue(true)]
		public bool PotionDrink;

		[DefaultValue(true)]
		public bool WeaponSwing;

		[DefaultValue(true)]
		public bool ToolSwing;

		[DefaultValue(true)]
		public bool RaiseItems;

		[DefaultValue(true)]
		public bool RangedRecoil;

		[DefaultValue(true)]
		public bool Shells;

		[DefaultValue(true)]
		public bool HeldWeapon;

		[DefaultValue(true)]
		public bool HeldItems;

		[DefaultValue(true)]
		public bool SpearThrust;

		[DefaultValue(true)]
		public bool RunCycle;

		[DefaultValue(true)]
		public bool IdleBreath;

		[DefaultValue(true)]
		public bool TurnSquash;

		[DefaultValue(true)]
		public bool JumpSquash;

		[DefaultValue(true)]
		public bool AirTilt;

		[DefaultValue(true)]
		public bool DashMotion;

		[DefaultValue(true)]
		public bool CloakMotion;

		[DefaultValue(true)]
		public bool LandingDust;

		[DefaultValue(true)]
		public bool DamageVignette;

		[DefaultValue(true)]
		public bool HeadLook;

		[Header("Camera")]
		[DefaultValue(true)]
		public bool SoftCamera;

		[DefaultValue(0.5f)]
		[Range(0f, 1f)]
		[Increment(0.05f)]
		[Slider]
		public float SoftCameraStrength;

		[Header("Light")]
		[DefaultValue(true)]
		public bool WorldRays;

		[Expand(false)]
		public WorldLightTuning WorldLightTuning = new();

		[DefaultValue(true)]
		public bool WorldGlow;

		[Range(0f, 2f)]
		[Increment(0.05f)]
		[DefaultValue(1.05f)]
		public float WorldGlowStrength;

		[Header("Items")]
		[DefaultValue(true)]
		public bool ModdedItems;

		public List<ItemDefinition> ExcludedItems = new();

		readonly HashSet<int> excluded = new();

		public override void OnChanged()
		{
			excluded.Clear();
			if (ExcludedItems != null)
				foreach (var d in ExcludedItems)
					if (d != null && !d.IsUnloaded)
						excluded.Add(d.Type);
		}

		public static bool Animates(Item item)
		{
			var cfg = Instance;
			if (item == null || cfg == null)
				return true;
			if (item.ModItem != null && !cfg.ModdedItems)
				return false;
			return !cfg.excluded.Contains(item.type);
		}

		public static bool On => Instance?.Enabled ?? true;

		public static float Strength => On ? Instance?.Intensity ?? 1f : 0f;
	}

	public enum WorldLightQuality { High, Low }

	public class WorldLightTuning
	{
		[DefaultValue(WorldLightQuality.High)]
		public WorldLightQuality Quality = WorldLightQuality.High;

		[Range(0f, 2f)]
		[Increment(0.05f)]
		[DefaultValue(1.25f)]
		public float RayStrength = 1.25f;

		[Range(0f, 2f)]
		[Increment(0.05f)]
		[DefaultValue(1.8f)]
		public float Haze = 1.8f;

		[Range(0f, 2f)]
		[Increment(0.05f)]
		[DefaultValue(1.75f)]
		public float Bloom = 1.75f;

		[Range(0f, 1f)]
		[Increment(0.05f)]
		[DefaultValue(0.5f)]
		public float Vignette = 0.5f;

		[Range(0f, 1f)]
		[Increment(0.05f)]
		[DefaultValue(1f)]
		public float TimeTint = 1f;

		public override bool Equals(object obj) => obj is WorldLightTuning o && o.Quality == Quality && o.RayStrength == RayStrength
			&& o.Haze == Haze && o.Bloom == Bloom && o.Vignette == Vignette && o.TimeTint == TimeTint;

		public override int GetHashCode() => System.HashCode.Combine(Quality, RayStrength, Haze, Bloom, Vignette, TimeTint);
	}
}
