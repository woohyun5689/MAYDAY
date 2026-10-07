using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Mayday
{
    public static class MaydayLootDistribution
    {
        public const float SmallIslandShare=.6f;
        public static bool IsWorldSupply(string id) => !string.IsNullOrEmpty(id)&&id.Contains("-supply-");

        static void Shuffle<T>(IList<T> values,System.Random random)
        {
            for(int i=values.Count-1;i>0;i--){int j=random.Next(i+1);(values[i],values[j])=(values[j],values[i]);}
        }

        // Only called for a fresh journey or explicit scene authoring, never on load,
        // network updates, island visits, pickups or drops. No extra items are minted.
        public static int Scatter(WorldSnapshot snapshot,MaydayLootLayout layout,int seed)
        {
            if(layout==null||layout.regions==null)throw new InvalidOperationException("Author the island loot layout before starting a new journey.");
            var pool=snapshot.items.Where(i=>IsWorldSupply(i.id)&&!i.cabin&&!i.consumed&&i.owner<0&&i.slot<0&&i.tray<0).OrderBy(i=>i.id,StringComparer.Ordinal).ToList();
            if(pool.Count==0)return 0;
            var random=new System.Random(seed);Shuffle(pool,random);
            var main=layout.regions.Where(r=>!r.small&&r.points!=null&&r.points.Length>=4).OrderBy(r=>r.homeIsland).ToList();
            var small=layout.regions.Where(r=>r.small&&r.points!=null&&r.points.Length>=2).ToList();
            int smallCount=Mathf.RoundToInt(pool.Count*SmallIslandShare),mainCount=pool.Count-smallCount;
            if(main.Count!=MaydayRules.Islands.Length||small.Count<Mathf.CeilToInt(smallCount/2f))
                throw new InvalidOperationException("The island layout needs more clear loot positions.");
            var mainPoints=main.ToDictionary(r=>r.islandId,r=>r.points.ToList());
            foreach(var points in mainPoints.Values)Shuffle(points,random);
            // Four separate starting-island sites guarantee access to basic repair
            // materials and fuel; their locations still change each new journey.
            var start=main.First(r=>r.homeIsland==0);
            var destinations=new List<(ItemState item,Vector3 point)>();
            int startCount=Math.Min(4,mainCount);
            var essentials=new[]{ItemKind.Metal,ItemKind.Electronics,ItemKind.Sealant,ItemKind.Fuel};
            for(int n=0;n<startCount;n++)
            {
                int pick=pool.FindIndex(i=>i.kind==(int)essentials[n]);if(pick<0)pick=0;
                var item=pool[pick];pool.RemoveAt(pick);
                destinations.Add((item,mainPoints[start.islandId][0]));mainPoints[start.islandId].RemoveAt(0);
            }
            var others=main.Where(r=>r.homeIsland!=0).ToList();Shuffle(others,random);
            for(int n=0;n<mainCount-startCount;n++)
            {
                var region=others[n%others.Count];var points=mainPoints[region.islandId];
                if(points.Count==0)throw new InvalidOperationException("Not enough distinct loot positions on "+region.islandId);
                destinations.Add((pool[0],points[0]));pool.RemoveAt(0);points.RemoveAt(0);
            }
            // Spread the small-island portion over many different islands, with one
            // or two distant finds per chosen island. Empty islands remain possible.
            Shuffle(small,random);
            int occupied=Math.Min(small.Count,Mathf.CeilToInt(smallCount*2f/3f));
            var chosen=small.Take(occupied).ToList();
            var shorePoints=chosen.ToDictionary(r=>r.islandId,r=>r.points.ToList());
            foreach(var points in shorePoints.Values)Shuffle(points,random);
            for(int n=0;n<smallCount;n++)
            {
                var region=chosen[n%chosen.Count];var points=shorePoints[region.islandId];
                destinations.Add((pool[0],points[0]));pool.RemoveAt(0);points.RemoveAt(0);
            }
            // Commit only once every item has a valid destination.
            foreach(var destination in destinations)destination.item.position=destination.point;
            snapshot.lootSeed=seed;return destinations.Count;
        }
    }
}
