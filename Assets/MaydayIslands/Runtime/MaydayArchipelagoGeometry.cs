using System.Collections.Generic;
using UnityEngine;

namespace Mayday
{
    // Authored geometry only. Trees, stone and driftwood remain scenery until the
    // gathering loop is introduced; this builder never creates inventory items.
    public static class MaydayArchipelagoGeometry
    {
        const int MainSegments = 72;
        const int IsletSegments = 48;

        public static void BuildMain(Transform mainRoot, int index)
        {
            var approved=MaydayEnvironmentCatalog.Place(MaydayRules.Islands[index].id,mainRoot);
            if(approved){approved.name=MaydayArchipelago.MainTerrainName;return;}
            var landscape = MaydayModels.Root(MaydayArchipelago.MainTerrainName, mainRoot).transform;
            Vector2 plateau = MaydayArchipelago.MainPlateau(index);
            Vector2 shore = MaydayArchipelago.MainShore(index);
            var green = MaydayModels.Mat("Island turf " + index, MaydayRules.Islands[index].color);
            var edge = MaydayModels.Mat("Coastal grass edge", new Color(.56f, .64f, .36f));
            var axes = new[] {plateau, plateau + new Vector2(10, 12), shore - new Vector2(4, 5),
                shore, shore + new Vector2(12, 14)};
            var heights = new[] {12f, 8.3f, 1.15f, -.15f, -4f};
            var surface = BuildTerrain(landscape, MaydayRules.Islands[index].id, axes, heights,
                new[] {0f, .008f, .014f, .018f, .020f}, 3.2f, index * .73f, MainSegments,
                new[] {green, edge, DrySand, WetSand, Seabed});

            var groves = SceneryGroup("Palm groves", landscape, 950);
            var rocks = SceneryGroup("Rock outcrops", landscape, 850);
            var random = new System.Random(1773 + index * 319);
            // Separate groves leave a readable route between the strip, stores
            // and shore. The fixed enemy spawn west of the hangar stays clear.
            var groveCenters = new[] {new Vector2(-86, 70), new Vector2(-80, 150),
                new Vector2(86, -25), new Vector2(95, -145)};
            for (int group = 0; group < groveCenters.Length; group++)
            {
                var grove = MaydayModels.Root("Palm grove " + (group + 1), groves).transform;
                int count = 4 + (index + group) % 3;
                for (int tree = 0; tree < count; tree++)
                {
                    float angle = tree * 2.399963f + group;
                    float radius = Range(random, 4, 14);
                    Vector2 point = groveCenters[group] + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
                    MaydayModels.Palm(grove, new Vector3(point.x, surface.Height(point), point.y),
                        Range(random, .86f, 1.30f), Range(random, 0, 360));
                }
            }
            var rockCenters = new[] {new Vector2(-96, 18), new Vector2(106, 163), new Vector2(106, -72)};
            for (int group = 0; group < rockCenters.Length; group++)
            {
                var outcrop = MaydayModels.Root("Stone outcrop " + (group + 1), rocks).transform;
                for (int stone = 0; stone < 3; stone++)
                {
                    Vector2 point = rockCenters[group] + new Vector2(Range(random, -4, 4), Range(random, -4, 4));
                    BuildRock(outcrop, new Vector3(point.x, surface.Height(point), point.y),
                        new Vector3(Range(random, 2.2f, 4.8f), Range(random, 1.6f, 3.8f), Range(random, 2, 4.2f)),
                        Range(random, 0, 360), index * 19 + group * 7 + stone);
                }
            }
            BuildClouds(landscape, index);
        }

        public static GameObject BuildAllIslets(Transform environment)
        {
            var group = MaydayModels.Root(MaydayArchipelago.IsletGroupName, environment);
            foreach (var definition in MaydayArchipelago.Islets) BuildIslet(group.transform, definition);
            return group;
        }

        public static GameObject BuildIslet(Transform isletParent, IsletDefinition definition)
        {
            var island = MaydayModels.Root(definition.id + " • " + definition.title, isletParent, definition.center);
            island.transform.localRotation = Quaternion.Euler(0, definition.rotation, 0);
            var approved=MaydayEnvironmentCatalog.Place(definition.modelCode,island.transform);
            if(approved)
            {
                approved.transform.localScale=Vector3.one*(definition.radius/40);
                return island;
            }
            var terrain = MaydayModels.Root("Low shore and walkable beach", island.transform).transform;
            float radius = definition.radius;
            float phase = definition.rotation * Mathf.Deg2Rad;
            Vector2 extent = new Vector2(radius, radius * .86f);
            var axes = new[] {extent * .50f, extent * .66f, extent * .82f, extent, extent * 1.17f};
            var heights = new[] {definition.height, definition.height * .64f, .50f, -.12f, -2.7f};
            var surface = BuildTerrain(terrain, definition.id, axes, heights,
                new[] {.035f, .055f, .075f, .085f, .085f}, 2.25f, phase, IsletSegments,
                new[] {IsletGrass, GrassSand, DrySand, WetSand, Seabed});

            int seed = 2417 + definition.homeIsland * 271 + Mathf.RoundToInt(definition.rotation * 13) +
                (definition.passage ? 4001 : 0);
            var random = new System.Random(seed);
            var palms = SceneryGroup("Palm groves", island.transform, 800);
            var rocks = SceneryGroup("Rock outcrops", island.transform, 750);
            int palmCount = definition.habitat == IsletHabitat.Grove ? 9 :
                definition.habitat == IsletHabitat.Driftwood ? 7 : 5;
            for (int tree = 0; tree < palmCount; tree++)
            {
                float angle = tree * Mathf.PI * 2 / palmCount + .17f;
                Vector2 point = new Vector2(Mathf.Cos(angle) * radius * Range(random, .28f, .41f),
                    Mathf.Sin(angle) * radius * Range(random, .23f, .34f));
                if (definition.habitat == IsletHabitat.Rest)
                {
                    // The southern approach and the supply clearing remain open.
                    if (point.y < radius * .08f && Mathf.Abs(point.x) < radius * .26f)
                        point.x = (point.x < 0 ? -1 : 1) * radius * .32f;
                    if (point.y > radius * .12f && Mathf.Abs(point.x) < 4.5f)
                        point.x = (tree % 2 == 0 ? -1 : 1) * 5.2f;
                }
                MaydayModels.Palm(palms, new Vector3(point.x, surface.Height(point), point.y),
                    Range(random, .80f, definition.habitat == IsletHabitat.Grove ? 1.25f : 1.05f),
                    Range(random, 0, 360));
            }
            int rockCount = definition.habitat == IsletHabitat.Stone ? 5 : 3;
            for (int stone = 0; stone < rockCount; stone++)
            {
                // Stone clusters sit along the back shore, away from the landing beach.
                float angle = Mathf.Lerp(.17f, .86f, (stone + .5f) / rockCount) * Mathf.PI;
                Vector2 point = new Vector2(Mathf.Cos(angle) * radius * .59f, Mathf.Sin(angle) * radius * .49f);
                float size = Range(random, 1.2f, definition.habitat == IsletHabitat.Stone ? 3.5f : 2.2f);
                BuildRock(rocks, new Vector3(point.x, surface.Height(point), point.y),
                    new Vector3(size, size * Range(random, .65f, 1.1f), size * .86f),
                    Range(random, 0, 360), seed + stone);
            }
            if (definition.habitat == IsletHabitat.Driftwood)
                BuildDriftwood(island.transform, radius, surface, random);
            if (definition.habitat == IsletHabitat.Rest)
                BuildRestClearing(island.transform, radius, definition.height);
            return island;
        }

        static Material DrySand => MaydayModels.Mat("Small island warm sand", new Color(.88f, .77f, .53f));
        static Material WetSand => MaydayModels.Mat("Small island wet sand", new Color(.65f, .64f, .42f), 0, .36f);
        static Material Seabed => MaydayModels.Mat("Shallow sand bed", new Color(.43f, .66f, .55f));
        static Material IsletGrass => MaydayModels.Mat("Small island grass", new Color(.40f, .64f, .35f));
        static Material GrassSand => MaydayModels.Mat("Grass and sand margin", new Color(.66f, .72f, .40f));

        static Transform SceneryGroup(string name, Transform parent, float distance)
        {
            var group = MaydayModels.Root(name, parent);
            group.AddComponent<MaydaySceneryGroup>().visibleDistance = distance;
            return group.transform;
        }

        static TerrainSurface BuildTerrain(Transform parent, string name, Vector2[] axes, float[] heights,
            float[] irregularity, float exponent, float phase, int segments, Material[] materials)
        {
            var surface = new TerrainSurface();
            surface.vertices.Add(new Vector3(0, heights[0], 0));
            for (int ring = 0; ring < axes.Length; ring++)
            {
                for (int side = 0; side < segments; side++)
                {
                    float angle = side * Mathf.PI * 2 / segments;
                    float variation = 1 + irregularity[ring] *
                        (.65f * Mathf.Sin(angle * 3 + phase) + .35f * Mathf.Cos(angle * 5 - phase));
                    float x = SignedPower(Mathf.Cos(angle), 2 / exponent) * axes[ring].x * variation;
                    float z = SignedPower(Mathf.Sin(angle), 2 / exponent) * axes[ring].y * variation;
                    surface.vertices.Add(new Vector3(x, heights[ring], z));
                }
            }
            for (int section = 0; section < axes.Length; section++)
            {
                var triangles = new List<int>();
                for (int side = 0; side < segments; side++)
                {
                    int next = (side + 1) % segments;
                    if (section == 0) AddUpTriangle(surface.vertices, triangles, 0, 1 + side, 1 + next);
                    else
                    {
                        int inner = 1 + (section - 1) * segments;
                        int outer = 1 + section * segments;
                        AddUpTriangle(surface.vertices, triangles, inner + side, inner + next, outer + next);
                        AddUpTriangle(surface.vertices, triangles, inner + side, outer + next, outer + side);
                    }
                }
                surface.triangles.AddRange(triangles);
                string sectionName = section == 0 ? "Walkable grassy core" : "Beach contour " + section;
                MaydayModels.MeshObject(sectionName, parent,
                    MaydayModels.FlatMesh(name + " shore " + section, surface.vertices, triangles), materials[section], true);
            }
            return surface;
        }

        static void AddUpTriangle(List<Vector3> vertices, List<int> triangles, int a, int b, int c)
        {
            // Render materials are double-sided, but walking and downward collider
            // rays require a real upward winding instead of back-face rendering.
            if (Vector3.Cross(vertices[b] - vertices[a], vertices[c] - vertices[a]).y < 0)
                (b, c) = (c, b);
            triangles.Add(a);
            triangles.Add(b);
            triangles.Add(c);
        }

        static void BuildRock(Transform parent, Vector3 position, Vector3 size, float yaw, int seed)
        {
            var random = new System.Random(seed);
            const int sides = 7;
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            for (int ring = 0; ring < 2; ring++)
                for (int side = 0; side < sides; side++)
                {
                    float angle = side * Mathf.PI * 2 / sides;
                    float radius = Range(random, .39f, .53f) * (ring == 0 ? 1 : .74f);
                    vertices.Add(new Vector3(Mathf.Cos(angle) * radius,
                        ring == 0 ? -.08f : Range(random, .53f, .72f), Mathf.Sin(angle) * radius));
                }
            vertices.Add(new Vector3(.04f, .91f, -.06f));
            vertices.Add(new Vector3(0, -.12f, 0));
            for (int side = 0; side < sides; side++)
            {
                int next = (side + 1) % sides;
                triangles.AddRange(new[] {side, side + sides, next + sides, side, next + sides, next,
                    side + sides, sides * 2, next + sides, side, next, sides * 2 + 1});
            }
            var material = MaydayModels.Mat("Warm coastal stone", new Color(.48f, .53f, .48f));
            var rock = MaydayModels.MeshObject("Coastal boulder", parent,
                MaydayModels.FlatMesh("Faceted shore stone " + seed, vertices, triangles), material, true);
            rock.transform.localPosition = position;
            rock.transform.localRotation = Quaternion.Euler(0, yaw, 0);
            rock.transform.localScale = size;
        }

        static void BuildDriftwood(Transform parent, float radius, TerrainSurface surface, System.Random random)
        {
            var group = SceneryGroup("Driftwood banks", parent, 700);
            var bark = MaydayModels.Mat("Sun bleached driftwood", new Color(.58f, .43f, .27f));
            for (int log = 0; log < 4; log++)
            {
                Vector2 point = new Vector2(-radius * .34f + log * 2.4f, -radius * .45f + log * .6f);
                float length = Range(random, 2.2f, 4.0f);
                var trunk = MaydayModels.Shape("Weathered driftwood", group, PrimitiveType.Cylinder,
                    new Vector3(point.x, surface.Height(point) + .24f, point.y),
                    new Vector3(.46f, length * .5f, .46f), bark, true,
                    new Vector3(0, Range(random, -25, 25), 90));
                MaydayModels.Shape("Broken branch", trunk.transform, PrimitiveType.Cylinder,
                    new Vector3(.38f, .18f, 0), new Vector3(.24f, .40f, .24f), bark, false,
                    new Vector3(0, 0, 60));
            }
        }

        static void BuildRestClearing(Transform parent, float radius, float height)
        {
            // The ground stays flat beneath SupplyPosition. Decorations deliberately
            // sit behind it and are not included in distance-culled foliage groups.
            var clearing = MaydayModels.Root("Open rest clearing", parent,
                new Vector3(0, height, radius * .23f)).transform;
            var cloth = MaydayModels.Mat("Shelter faded sailcloth", new Color(.88f, .80f, .61f));
            var wood = MaydayModels.Mat("Shelter light timber", new Color(.48f, .33f, .19f));
            for (int side = -1; side <= 1; side += 2)
                MaydayModels.Shape("Shelter post", clearing, PrimitiveType.Cylinder,
                    new Vector3(side * 1.65f, 1.15f, .5f), new Vector3(.12f, 1.15f, .12f), wood);
            var roofVertices = new List<Vector3> {new Vector3(-1.95f, 2.3f, -.85f),
                new Vector3(1.95f, 2.3f, -.85f), new Vector3(-1.95f, 2.1f, 1.65f),
                new Vector3(1.95f, 2.1f, 1.65f)};
            MaydayModels.MeshObject("Shade sail", clearing,
                MaydayModels.FlatMesh("Small resting sail", roofVertices, new List<int> {0, 2, 1, 1, 2, 3}), cloth, false);
            MaydayModels.Box("Driftwood bench", clearing, new Vector3(0, .4f, 1.10f),
                new Vector3(2.45f, .24f, .45f), wood);
            for (int side = -1; side <= 1; side += 2)
                MaydayModels.Box("Bench foot", clearing, new Vector3(side * .88f, .16f, 1.10f),
                    new Vector3(.18f, .32f, .40f), wood);
        }

        static void BuildClouds(Transform parent, int index)
        {
            var clouds = SceneryGroup("Trade wind clouds", parent, 2500);
            var material = MaydayModels.Mat("Cloud cream", new Color(.89f, .93f, .90f));
            var random = new System.Random(6301 + index * 71);
            for (int cloud = 0; cloud < 3; cloud++)
            {
                var root = MaydayModels.Root("Trade wind cloud", clouds,
                    new Vector3(Range(random, -230, 230), Range(random, 170, 245), Range(random, -270, 270))).transform;
                for (int lobe = 0; lobe < 3; lobe++)
                    MaydayModels.Shape("Cloud lobe", root, PrimitiveType.Sphere,
                        new Vector3(lobe * 10, lobe == 1 ? 2 : 0, 0),
                        new Vector3(29, lobe == 1 ? 15 : 10, 19), material, false);
            }
        }

        static float SignedPower(float value, float power) => Mathf.Sign(value) * Mathf.Pow(Mathf.Abs(value), power);
        static float Range(System.Random random, float min, float max) => (float)(min + random.NextDouble() * (max - min));

        sealed class TerrainSurface
        {
            public readonly List<Vector3> vertices = new();
            public readonly List<int> triangles = new();

            // Place scenery on the actual faceted triangles rather than an ideal
            // radius approximation, which would leave trunks floating at the beach.
            public float Height(Vector2 point)
            {
                for (int i = 0; i < triangles.Count; i += 3)
                {
                    Vector3 a = vertices[triangles[i]], b = vertices[triangles[i + 1]], c = vertices[triangles[i + 2]];
                    float denominator = (b.z - c.z) * (a.x - c.x) + (c.x - b.x) * (a.z - c.z);
                    if (Mathf.Abs(denominator) < .00001f) continue;
                    float u = ((b.z - c.z) * (point.x - c.x) + (c.x - b.x) * (point.y - c.z)) / denominator;
                    float v = ((c.z - a.z) * (point.x - c.x) + (a.x - c.x) * (point.y - c.z)) / denominator;
                    if (u < -.0001f || v < -.0001f || u + v > 1.0001f) continue;
                    return u * a.y + v * b.y + (1 - u - v) * c.y;
                }
                return MaydayRules.SeaLevel;
            }
        }
    }
}
