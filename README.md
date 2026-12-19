# Harun al-Rashid — Custom Xebec for Sailwind

<img width="2560" height="1395" alt="image" src="https://github.com/user-attachments/assets/f4eb7870-f331-454e-b40e-233b79ecb968" />

A custom three-masted Mediterranean **xebec** mod for Sailwind built with **BepInEx 5** and **HarmonyX**. Designed for speed, sharp windward performance, and deep shipyard customization.

---

## Historical Note

The **xebec** (also *chebec* or *jabega*) emerged in the Mediterranean between the 16th and 19th centuries. Famous for its use by Barbary corsairs—and later adopted by European navies such as Spain and France—it featured a long, narrow hull, a graceful overhanging beakhead, and a shallow draft built for fast coastal raids and nimble maneuvering.

Originally rigged with **three lateen masts**, xebecs excelled at sailing close to the wind. Over time, many evolved into the **polacca-xebec**, replacing the lower fore and/or main lateen sails with square sails, topmasts, and a bowsprit carrying jibs and staysails for better downwind speed while keeping a lateen mizzen for agility. Mediterranean lateen vessels also famously simplified or cleared their leeward shrouds so the massive lateen yards could swing freely without fouling the standing rigging—the inspiration behind this ship's per-mast shroud options.

---

## Key Features

- **Smart Shipyard Filter:** Automatically skips incompatible stays/topmasts and resets dependent options when you swap masts or remove the bowsprit.
- **Interactive Fittings & Details:**
  - Opening **gunport lids** (5 per side) with the Gunports Hull
  - Stowable **anchor on the beakhead** with custom look-text hint
  - Animated **Helm Wheel** with rudder ropes (or classic **Tiller**)
  - 5 paintable color slots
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
| **Hull & Steering** | Clean Hull, Tiller |
| **Interior** | Captain's Hammock, Empty Hold, No Bilge Pump |

---

## Shipyard Customization Options

<img width="2560" height="1397" alt="image2" src="https://github.com/user-attachments/assets/56584289-40c5-4b62-ae36-387379e218e6" />

### Masts & Standing Rigging
| Slot | Options |
|---|---|
| **Foremast** | Foremast (Lateen) · Foremast (Polacca) |
| **Fore Topmast** | (No Fore Topmast) · Fore Topmast *(requires Fore Polacca)* |
| **Mainmast** | Mainmast (Lateen) · Mainmast (Polacca) |
| **Main Topmast** | (No Main Topmast) · Main Topmast *(requires Main Polacca)* |
| **Mizzen** | Mizzen (Lateen) · Mizzen (Polacca) |
| **Mizzen Topmast** | (No Mizzen Topmast) · Mizzen Topmast *(requires Mizzen Polacca)* |
| **Bowsprit** | (No Bowsprit) · Bowsprit |
| **Outer Forestay** | None · Outer Forestay (Lateen) · Forestay (No Bowsprit) · Outer Forestay (Polacca Topmast) |
| **Inner Forestay** | None · Inner Forestay (Lateen) · Inner Forestay (Polacca) |
| **Main–Fore Lower Stay** | None · Main Top – Fore Polacca · Main Top – Fore Lateen |
| **Main–Fore Top Stay** | None · Main Top – Fore Top *(can combine with Fore Polacca stay)* |
| **Main–Mizzen Stay** | None · Main Top – Mizzen Top · Main Top – Mizzen Lateen |
| **Mizzen–Main Stay** | None · Mizzen Top – Main Polacca *(can combine with Main Top–Mizzen Top)* |
| **Fore / Main / Mizzen Shrouds** | Both Sides · Port Only *(each mast configurable independently)* |

### Hull, Steering & Interior
| Slot | Options |
|---|---|
| **Steering** | Tiller · Helm Wheel *(adds wheel stand & rudder ropes)* |
| **Hull** | Clean Hull · Gunports Hull *(10 opening gunport lids)* |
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
> - **Walk cols offset:** **`(-850, 0, -200)`** (`WALK HARUN` under `walk cols`, layer `8`, tag `WalkColBoat`).
>
> Check for conflicts if you run other custom ship mods.
