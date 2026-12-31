# TerraVoxel Add-ons

Five independent, unofficial tModLoader add-ons for [3D Terraria (TerraVoxel)](https://steamcommunity.com/sharedfiles/filedetails/?id=3856027527). Install any combination. They apply changes in memory and leave the original mod package untouched.

**Compatibility** — All five add-ons support **TerraVoxel 0.1.149** on tModLoader 2026.10.3.1. Visible Spawns, Housing and Pickup Stacking (v1.0.1) also support 0.1.146. Smart Crosshair and Amethyst Homing (both v1.0.0) require 0.1.149. Each add-on skips its changes on unverified versions.

| Add-on | Download | Source |
| --- | --- | --- |
| Visible Spawns | [VoxelVisibleSpawns.tmod](https://github.com/andrewleeog/TerraVoxel-Addons/raw/refs/heads/main/downloads/VoxelVisibleSpawns.tmod) | [C#](VoxelVisibleSpawns/) |
| Housing | [VoxelHousing.tmod](https://github.com/andrewleeog/TerraVoxel-Addons/raw/refs/heads/main/downloads/VoxelHousing.tmod) | [C#](VoxelHousing/) |
| Pickup Stacking | [VoxelPickupStacking.tmod](https://github.com/andrewleeog/TerraVoxel-Addons/raw/refs/heads/main/downloads/VoxelPickupStacking.tmod) | [C#](VoxelPickupStacking/) |
| Smart Crosshair | [VoxelSmartCrosshair.tmod](https://github.com/andrewleeog/TerraVoxel-Addons/raw/refs/heads/main/downloads/VoxelSmartCrosshair.tmod) | [C#](VoxelSmartCrosshair/) |
| Amethyst Homing | [VoxelAmethystHoming.tmod](https://github.com/andrewleeog/TerraVoxel-Addons/raw/refs/heads/main/downloads/VoxelAmethystHoming.tmod) | [C#](VoxelAmethystHoming/) |

## Install

1. Install TerraVoxel separately and check its version.
2. In tModLoader, open **Workshop → Manage Mods → Open Mods Folder**.
3. Close tModLoader. Copy the desired `.tmod` files into that folder, replacing older copies. Restart tModLoader, enable TerraVoxel and the add-ons, then reload mods.

To undo the changes, disable the add-ons and reload mods.

## Visible Spawns

Allows visible spawn locations at least **30 blocks** from the player, measured in 3D from the player's feet to the spawn point. Closer locations keep the original visibility checks. Spawn rates, population caps, terrain checks and biome rules still apply. Some critters use the same placement routines.

## Housing

Prevents untouched furnished rooms, including Dungeon rooms, from qualifying as NPC housing. To convert a room, move a table or chair to a new spot or add another qualifying piece of furniture. The usual housing requirements still apply.

TerraVoxel does not record who placed each furnishing. This add-on compares furniture positions and kinds with the layout generated from the world seed. Replacing identical furniture in the same spot can still count as natural. Changing only walls or lighting will not claim the room.

## Pickup Stacking

Matching items share one running count for the full **1.85 seconds** that a pickup label stays active. Each match restarts the timer. Item type, prefix and rarity must match.

In **Below Buffs**, **Beside Hotbar** and **Bottom Left**, pickups merge regardless of where they appeared on screen. **At Item** keeps the original distance check so separate pickup locations retain their own labels. This affects the display only.

## Smart Crosshair

Shows a hollow white circle while Smart Cursor is active and the usual cross when it is off. The ring follows the shoulder camera and respects the Crosshair setting. Both hold and toggle controls work. This add-on runs on the client.

## Amethyst Homing

Friendly Amethyst Bolts turn toward the nearest visible enemy within **31.25 blocks**. The add-on adapts vanilla Terraria's steering and acceleration to three dimensions. TerraVoxel handles visibility, collisions and damage. Other gem staves keep their usual behavior.

For multiplayer, install the add-on on the server and all clients.

## Build from source

Copy the desired add-on folder into tModLoader's `ModSources` directory, keeping the folder name unchanged. With TerraVoxel installed, use **Develop Mods → Build + Reload**. The base mod is distributed separately.
