# Piercing Projectile

A code mod that adds a **piercing** mechanic to projectiles. Weapons with the `PiercingRate` component continue through targets along their trajectory, dealing progressively reduced damage to each entity in their path until the projectile exits the map or runs out of damage.

## How It Works

### On Hit
The projectile strikes the original target at full damage, then continues along the same ray. Everything behind the target takes damage with a cumulative multiplier that decreases per entity hit.

### On Miss
A deviated trajectory is calculated per the normal rules (Gaussian spread). Everything along the new path takes damage -- the first entity hit and everything behind it, with the same reduction applied per entity.

### Damage Application
Damage is applied **sequentially** as the projectile visually passes each entity. For straight projectiles (bullets), this is timed to the projectile's flight. For line projectiles (lasers), damage events are timed along the beam's length.

Each pierced target goes through the full vanilla damage pipeline: distance falloff, species modifier, locational damage, shield checks, resistance calculation, armor reduction, suppression, stun, and bleeding wounds.

---

## Damage Reduction Formula

```
effectiveRate = PiercingRate + (1 - PiercingRate) * (ArmourPenetration / AP_SCALING_FACTOR)
multiplier[n] = effectiveRate ^ n
```

Where:
- `PiercingRate` is the per-weapon damage retention rate (from the weapon template). Higher = more pierce.
- `ArmourPenetration` is the combined weapon + ammo AP value
- `AP_SCALING_FACTOR` is a global tuning constant (default `100`)
- `n` is the pierce index (`0` = primary target at full damage, `1`+ = secondary targets)

### Example: Ballistic Sniper (PiercingRate=0.50, AP=0)

| Target | Multiplier | 60 dmg |
|--------|-----------|--------|
| Primary (n=0) | 100% | 60 |
| 1st pierce (n=1) | 50% | 30 |
| 2nd pierce (n=2) | 25% | 15 |
| 3rd pierce (n=3) | 13% | 8 |

### Example: Same Sniper with AP Ammo (PiercingRate=0.50, AP=25)

```
effectiveRate = 0.50 + (1 - 0.50) * (25/100) = 0.625
```

| Target | Multiplier | 60 dmg |
|--------|-----------|--------|
| Primary (n=0) | 100% | 60 |
| 1st pierce (n=1) | 63% | 38 |
| 2nd pierce (n=2) | 39% | 23 |
| 3rd pierce (n=3) | 24% | 15 |

AP ammo boosts the retention rate, allowing more damage to pass through each entity.

Piercing stops when `baseDamage * multiplier` falls below the minimum damage threshold (default `5`).

---

## Adding Piercing to a Weapon

A weapon **without** a `PiercingRate` component does not pierce. To enable piercing, add the component to the weapon's Ground Combat template.

### Template Format

In your weapon's GC template JSON (e.g. `template/groundcombat/item/weapon/my_weapon.json`), add the `PiercingRate` component to the `_components` array:

```json
{
    "_min": 0.0,
    "_val": 0.65,
    "_max": 1.0,
    "$type": "TinyBit.PiercingProjectile.Components.PiercingRate"
}
```

- `_val` is the damage retention rate per entity pierced (higher = more pierce)
- `1.0` = full damage passes through every target (maximum pierce)
- `0.0` = no damage passes through (effectively no piercing)
- Typical values: `0.50` (modest piercing) to `0.80` (pierces well)

### Interaction with ArmourPenetration

The weapon's (and ammo's) `ArmourPenetration` value boosts the effective piercing rate toward 1.0. AP ammo naturally improves piercing without any special configuration:

```
effectiveRate = PiercingRate + (1 - PiercingRate) * (totalAP / 100)
```

A weapon with `PiercingRate=0.50` and ammo with `ArmourPenetration=25`:
```
effectiveRate = 0.50 + (1 - 0.50) * (25/100) = 0.625
```

---

## Global Tuning

The following constants can be changed in `src/PiercingConfig.cs`:

| Constant | Default | Purpose |
|----------|---------|---------|
| `ApScalingFactor` | `100` | How much AP reduces the piercing rate. Higher = less AP effect. |
| `MinimumDamageThreshold` | `5` | Stop piercing when remaining damage falls below this. |
| `MaxPiercedTargets` | `5` | Maximum secondary targets per projectile (performance cap). |

---

## Supported Projectile Types

| Type | Supported | Notes |
|------|-----------|-------|
| Straight (bullets) | Yes | Projectile flies through targets to board edge |
| Line (lasers) | Yes | Laser beam damages along its length |
| Arc (grenades) | No | Grenades explode on impact, piercing doesn't apply |
| Instant | No | No visual flight path to time against |

---

## Gameplay Notes

- **Friendly fire**: Piercing projectiles hit friendlies behind the target. Position accordingly.
- **Cover**: Impenetrable cover in the path stops piercing.
- **Burst fire**: Each projectile in a burst independently calculates piercing. A 3-round burst at a line of enemies can be devastating.
- **Overwatch**: Overwatch shots pierce normally.
- **Shields**: Each pierced target's shield is checked individually through the normal damage pipeline.

---

## Building

Requires the X2 Unity project compiled (for `Assembly-CSharp.dll` references).

```bash
# Set Unity Editor path if not using the default in Directory.Build.props
export UNITY_EDITOR_PATH=/path/to/Unity/Hub/Editor/2022.3.62f2

# Build
cd mods/piercing_projectile
dotnet build
```

The DLL is output to `assembly/common/PiercingProjectile.dll`, which is where the game's mod loader expects it.
