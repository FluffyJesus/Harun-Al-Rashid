# Harun al-Rashid — Custom Xebec for Sailwind

<img width="2560" height="1395" alt="image" src="https://github.com/user-attachments/assets/f4eb7870-f331-454e-b40e-233b79ecb968" />

A custom three-masted Mediterranean **xebec** mod for Sailwind built with **BepInEx 5** and **HarmonyX**. Designed for speed, sharp windward performance, deep shipyard customization, and optional artillery mod integration.

---

## Historical Note

The **xebec** (also *chebec* or *jabega*) emerged in the Mediterranean between the 16th and 19th centuries. Famous for its use by Barbary corsairs—and later adopted by European navies such as Spain and France—it featured a long, narrow hull, a graceful overhanging beakhead, and a shallow draft built for fast coastal raids and nimble maneuvering.

Originally rigged with **three lateen masts**, xebecs excelled at sailing close to the wind. Over time, many evolved into the **polacca-xebec**, replacing the lower fore and/or main lateen sails with square sails, topmasts, topgallants, and a bowsprit carrying jibs and staysails for better downwind speed while keeping a lateen mizzen for agility. Mediterranean lateen vessels also famously simplified or cleared their leeward shrouds so the massive lateen yards could swing freely without fouling the standing rigging—the inspiration behind this ship's per-mast shroud options.

---

## Key Features

- **Smart Shipyard Filter:** Automatically skips incompatible stays/topmasts/topgallants and resets dependent options when you swap masts, hull variants, or remove the bowsprit.
- **3-Tier Polacca Rigging:** Full support for lower masts, topmasts, and **topgallant masts** (1 square sail max each) with reinforced mast caps/crosstrees, unified wooden shroud blocks across all tiers, and shared 3-tier brace winches.
- **Custom 8-Color Paint Palette:** Dedicated 8-color palette across all 5 paintable slots when *Harun al-Rashid* is docked at a shipyard (Ottoman Emerald, Maghrebi Turquoise, Venetian Crimson, Terracotta, Sultan's Ochre, Ivory, Tar Pitch Black, Lebanon Cedar). Vanilla ships are untouched, and the ship's original weathered texture scheme stays default. High-contrast desaturated bases and runtime normal maps keep wood grain and plank seams visible under every paint color.
- **Interactive Fittings & Details:**
  - Opening **gunport lids** (5 per side) with **20 forged iron ringbolts** aligned to each port's sheer line when **Gunports Hull** is selected
  - Dedicated hull dirt mask for **Gunports Hull** (no flickering inside open ports)
  - Optional **Gun Platforms** with **90° curved quarterdeck stairs** clearing aft ports and a balanced, forward-shifted windlass
  - Stowable **anchor on the beakhead** with custom look-text hint
  - Animated **Helm Wheel** with animated 3D steering ropes descending into the wheel box (or classic **Tiller**)
- **Optional Artillery Mod Support** *(soft reflection integration, no hard dependency)*:
  - **Dangerous Waters:** All 10 gunports function as snapping gun stations with **procedural 3D breeching ropes** tied to the ringbolts, routed through carriage rings, and wrapped around the cascabel neck.
    - With **Gun Platforms**: snaps **4-pdr Falcon**; 12-pdr Chaser is blocked.
    - Without platforms: snaps **12-pdr Chaser** directly on the main deck.
  - **Swan-class Sloop-of-War:** **6-pdr guns** snap onto Harun's **Gun Platforms** with native 6-pdr ballistics, ammo, save/load, and DW crew support, using Harun's ringbolt breeching ropes (12-pdr carronade remains manual).
  - **Straight-Back Stowing :** Guns stow straight back along their recoil axis instead of rotating 90°, tensioning the breeching rope, and roll straight back out when toggled.
- **Towable Boats Support:** Includes a `towing set` with cleats compatible with the *Towable Boats* mod.

---

## Default New-Game Setup

| Setting | Default |
|---|---|
| **Price** | 160 gold lions (configurable) |
| **Spawn Location** | near Gold Rock City (Al'Ankh), anchored |
| **Masts & Sails** | Fore / Main / Mizzen Lateen (3 lateen sails installed) |
| **Bowsprit & Stays** | No Bowsprit, Lateen Forestay (No Bowsprit), No Inner Forestay |
| **Shrouds** | Port Only (Fore, Main, Mizzen) |
| **Hull & Steering** | Clean Hull, No Gun Platforms, Tiller |
| **Interior** | Captain's Hammock, Empty Hold, No Bilge Pump |

---

## Shipyard Customization Options

<img width="2560" height="1397" alt="image2" src="https://github.com/user-attachments/assets/56584289-40c5-4b62-ae36-387379e218e6" />

### Masts & Standing Rigging
| Slot | Options |
|---|---|
| **Foremast** | Foremast (Lateen) · Foremast (Polacca) |
| **Fore Topmast** | (No Fore Topmast) · Fore Topmast *(requires Fore Polacca)* |
| **Fore Topgallant** | (No Fore Topgallant) · Fore Topgallant *(requires Fore Topmast; max 1 square sail)* |
| **Mainmast** | Mainmast (Lateen) · Mainmast (Polacca) |
| **Main Topmast** | (No Main Topmast) · Main Topmast *(requires Main Polacca)* |
| **Main Topgallant** | (No Main Topgallant) · Main Topgallant *(requires Main Topmast; max 1 square sail)* |
| **Mizzen** | Mizzen (Lateen) · Mizzen (Polacca) |
| **Mizzen Topmast** | (No Mizzen Topmast) · Mizzen Topmast *(requires Mizzen Polacca)* |
| **Mizzen Topgallant** | (No Mizzen Topgallant) · Mizzen Topgallant *(requires Mizzen Topmast; max 1 square sail)* |
| **Bowsprit** | (No Bowsprit) · Bowsprit |
| **Outer Forestay** | None · Outer Forestay (Lateen) · Forestay (No Bowsprit) · Outer Forestay (Polacca Topmast) |
| **Inner Forestay** | None · Inner Forestay (Lateen) · Inner Forestay (Polacca) |
| **Bowsprit–Fore Topgallant Stay** | None · Stay *(requires Bowsprit & Fore Topgallant; max 1 staysail)* |
| **Main–Fore Lower Stay** | None · Main Top – Fore Polacca · Main Top – Fore Lateen |
| **Main–Fore Top Stay** | None · Main Top – Fore Top *(can combine with Fore Polacca stay)* |
| **Main–Fore Topgallant Stay** | None · Stay *(requires Main & Fore Topgallants; max 1 staysail)* |
| **Main–Mizzen Stay** | None · Main Top – Mizzen Top · Main Top – Mizzen Lateen |
| **Mizzen–Main Stay** | None · Mizzen Top – Main Polacca *(can combine with Main Top–Mizzen Top)* |
| **Mizzen–Main Topgallant Stay** | None · Mizzen Topgallant – Main Topmast *(max 1 staysail)* |
| **Fore / Main / Mizzen Shrouds** | Both Sides · Port Only |

### Hull, Artillery, Steering & Interior

<img width="2560" height="1384" alt="image" src="https://github.com/user-attachments/assets/0afb4009-097d-454f-9070-109741450b0f" />

| Slot | Options |
|---|---|
| **Steering** | Tiller · Helm Wheel *(±360°, wheel box & animated 3D steering ropes)* |
| **Hull** | Clean Hull · Gunports Hull *(10 opening gunport lids & forged ringbolts)* |
| **Gun Platforms** | (No Gun Platforms) · Gun Platforms *(requires Gunports Hull; swaps in 90° curved quarterdeck stairs; fits DW 4-pdr Falcon & Swan 6-pdr)* |
| **Captain's Berth** | (No Captain's Berth) · Captain's Hammock · Captain's Luxury Bed |
| **Hold Layout** | Empty Hold · Hold Cabin *(bulkhead & door)* |
| **Bilge Pump** | (No Bilge Pump) · Bilge Pump |

---

## Installation & Configuration

1. Install **BepInEx 5** for Sailwind.
2. Extract the mod files into your `BepInEx/plugins/` folder.
3. Launch the game. A config file is generated at `BepInEx/config/harun.ship.cfg`:

| Key | Default | Description |
|---|---|---|
| `Enabled` | `true` | Enable/disable the mod |
| `SceneIndex` | `280` | Save slot (mooring ropes use `+1..+4`, anchor `+5`) |
| `Price` | `200` | Purchase price in gold lions |
| `SpawnIsland` | `WORLD` | Island node under `_shifting world`, or `WORLD` for direct coordinates |
| `SpawnLocal` | `(-43650, -0.425, -44280)` | Default spawn coordinates (`31.08N, 4.85W`) |
| `SpawnHeading` | `0` | Spawn heading in degrees |
| `SpawnRootY` | `-1.6` | Boat root height above sea level (when using an island node) |
| `MoorFront` / `MoorBack` | `""` | Optional dock bollard paths under `_shifting world` |

> **Compatibility:**
> - **Save slots:** **`280–285`** (`280` boat, `281–284` mooring ropes, `285` anchor; `SaveLoadManager.currentObjects` is expanded automatically to at least `300`).
> - **Existing saves:** All new masts, stays, and shipyard options are appended to the end of their lists so existing saves stay compatible.
> - **Optional mods:** Soft integration with *Dangerous Waters* and *Swan-class Sloop-of-War* (neither is required to run this mod).
> - **Walk cols offset:** **`(-850, 0, -200)`** (`WALK HARUN` under `walk cols`, layer `8`, tag `WalkColBoat`).
>
> Check for conflicts if you run other custom ship mods.
>
## Credits
- Huge thanks to [Regnion](<https://github.com/Regnion>) for his help with making gun stations work on Harun Al-Rashid! Make sure to check out his [Swan Sloop-of-War](<https://github.com/Regnion/Swan-class_Sloop-of-War>)
