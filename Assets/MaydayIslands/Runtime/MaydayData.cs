using System;
using System.Collections.Generic;
using UnityEngine;

namespace Mayday
{
    public enum ItemKind { Metal, Electronics, Sealant, Fuel, Tool, Extinguisher, Ration, Water, FlareGun }
    public enum StationKind { Pilot, Door, Cargo, Repair, FuelPort, Supply, Service, Navigation, Checkpoint }
    public enum WeatherKind { Clear, Turbulence, Thunderstorm, Tornado, Fog, Gust }

    [Serializable]
    public class IslandDefinition
    {
        public string id, title, subtitle;
        public Vector3 center;
        public Color color;
        public bool experimental;
        public int[] links;
        public IslandDefinition(string id, string title, string subtitle, Vector3 center, Color color, bool experimental, params int[] links)
        { this.id = id; this.title = title; this.subtitle = subtitle; this.center = center; this.color = color; this.experimental = experimental; this.links = links; }
    }

    public static class MaydayRules
    {
        public const string Version = "mayday-prototype-0.1.0";
        public const float TankCapacity = 120, RefuelRate = 5, FuelCanCapacity = 20;
        public const float InitialAssist = 7, WalkSpeed = 4.5f, RunSpeed = 6.5f;
        public const float GroundHeight = 12f, GearHeight = 1.55f;
        // Seat the lower fuselage in the water, rather than balancing its wheels
        // on the surface. The authored cabin floor stays above the waterline.
        public const float SeaLevel = 0, WaterHeight = .45f;
        public static readonly string[] Systems = { "엔진", "연료", "전기", "항법", "동체" };
        public static readonly string[] Items = { "금속 부품", "전자 부품", "밀봉재", "연료통", "다목적 공구", "소화기", "비상 식량", "식수", "신호탄 발사기" };
        public static readonly float[] RepairSeconds = { 8, 6, 5, 7, 10 };
        public static readonly int[,] Costs = { { 2, 0, 0 }, { 0, 0, 1 }, { 0, 1, 0 }, { 0, 1, 0 }, { 1, 0, 1 } };
        public static readonly IslandDefinition[] Islands = {
            new("I01", "출발섬", "SUNRISE AIRFIELD", new(0,0,0), new(.34f,.65f,.42f), false, 1,2,4),
            new("I02", "정비섬", "COPPER WORKS", new(0,0,2100), new(.44f,.61f,.32f), false, 3,5),
            new("I03", "표류섬", "DRIFTWOOD BAY", new(-1800,0,1400), new(.56f,.62f,.34f), false, 1,3,6),
            new("I04", "등대섬", "THE LAST LIGHT", new(900,0,4400), new(.38f,.65f,.51f), false),
            new("I05", "산호섬", "CORAL REST / TEST", new(1700,0,1100), new(.38f,.73f,.48f), true, 1,7),
            new("I06", "풍차섬", "WINDWARD / TEST", new(-1200,0,3300), new(.55f,.70f,.40f), true, 3,8),
            new("I07", "채석섬", "QUARRY / TEST", new(-3200,0,2700), new(.53f,.59f,.44f), true, 5),
            new("I08", "관측섬", "SKYWATCH / TEST", new(2600,0,3000), new(.43f,.65f,.40f), true, 3),
            new("I09", "온실섬", "GREENHOUSE / TEST", new(-1600,0,5000), new(.35f,.64f,.36f), true, 3)
        };
        public static float FuelRate(float throttle, MaydayBalance b) => b.fuelBaseLitersPerSecond + b.fuelThrottleLitersPerSecond * throttle * throttle;
        public static float RepairResult(float current, bool airborne) => Mathf.Max(current, Mathf.Min(airborne ? 60 : 100, current + 25));
        public static float TransferFuel(ref float can, ref float tank, float seconds)
        {
            if (!float.IsFinite(can) || !float.IsFinite(tank) || seconds <= 0) return 0;
            float amount = Mathf.Max(0, Mathf.Min(can, TankCapacity - tank, RefuelRate * seconds));
            can -= amount; tank += amount; return amount;
        }
    }

    [Serializable]
    public class AircraftState
    {
        public Vector3 position = new(0, 13.55f, -110);
        public float heading, pitch, roll, speed, throttle, fuel, temperature = 25, assist = 7, directPilotTime;
        public float[] health = {35,55,70,70,45};
        public float[] damageRemainder = new float[5];
        public bool[] isolated = {true,false,false,false,false};
        public float fire;
        public bool leak, airborne, departed, failed, won;
        public bool afloat, engineFault, electricalFault;
        // Host-owned spring velocities survive checkpoints and LAN snapshots.
        public float waterVerticalSpeed, waterPitchSpeed, waterRollSpeed;
        // Saved by the host so loading or joining cannot reset an approaching fault.
        public float flightTime, incidentStress, incidentWarning, nextIncidentAt = 90;
        public int incidentSystem = -1, incidentCount, incidentSeed;
        public int pilot = -1, island, destination = 1, arrival = -1;
        public float parkedTime, countdown = -1;
        public bool ignition;
    }

    [Serializable]
    public class ItemState
    {
        public string id;
        public int kind;
        public float amount;
        public Vector3 position;
        public bool cabin;
        public int owner = -1, slot = -1, tray = -1, homeSlot = -1;
        public bool consumed;
    }

    [Serializable]
    public class ActorState
    {
        public int id;
        public string name;
        public Vector3 position;
        public float yaw, pitch, health = 100, hunger = 100, thirst = 100;
        public bool cabin, ready, down;
        public string held = "";
        public float[] materials = new float[3];
        public int[] repairKits = new int[5];
        public int repairingSystem = -1;
        public int repairSite = -1;
        public Vector3 repairPoint, repairNormal;
        public float fireExposure, protection;
    }

    [Serializable]
    public class EnemyState
    {
        public int id, island;
        public Vector3 position, home;
        public float health = 100, yaw, cooldown, stun;
    }

    [Serializable]
    public class WorldSnapshot
    {
        public string version = MaydayRules.Version;
        public int lootSeed;
        public int revision;
        public AircraftState aircraft = new();
        public List<ItemState> items = new();
        public List<ActorState> actors = new();
        public List<EnemyState> enemies = new();
        public List<int> visited = new() {0};
        public WeatherKind weather;
        public float weatherTime, weatherWarning, elapsed;
        public Vector3 weatherCenter;
        public float weatherExposure;
        public float[] repairProgress=new float[5];
        public int repairs, deliveries, extinguished;
    }

    [Serializable]
    public class PlayerCommand
    {
        public string action, target;
        public int sequence;
        public float value;
        public Vector3 point, direction;
    }

}
