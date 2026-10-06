using System.Collections.Generic;
using UnityEngine;

namespace Mayday
{
    public enum IsletHabitat { Grove, Stone, Driftwood, Rest }

    // Small shores are geography, not extra runway/destination indices.
    public sealed class IsletDefinition
    {
        public string id, title;
        public Vector3 center;
        public float radius, height, rotation;
        public int homeIsland;
        public bool passage;
        public IsletHabitat habitat;
    }

    public static class MaydayArchipelago
    {
        // Keep this existing hierarchy key: aircraft collision and culling use it.
        public const string EnvironmentName = "Archipelago • 9 islands";
        public const string MainTerrainName = "Compact island landscape";
        public const string IsletGroupName = "Small islands and passages";
        public const string LayoutVersion = "small-islands-2026-10-06";
        public static readonly IsletDefinition[] Islets = CreateIslets();

        public static Vector2 MainPlateau(int index) => new(120 + index % 3 * 3, 207 + index % 2 * 3);
        public static Vector2 MainShore(int index) => MainPlateau(index) + new Vector2(26, 30);

        static IsletDefinition[] CreateIslets()
        {
            var result = new List<IsletDefinition>();
            // Distinct bays on either side; the north/south runway approach stays open.
            var offsets = new[] {new Vector2(315, -110), new Vector2(425, 125),
                new Vector2(-310, 160), new Vector2(-420, -85), new Vector2(265, 330)};
            for (int hub = 0; hub < MaydayRules.Islands.Length; hub++)
                for (int n = 0; n < offsets.Length; n++)
                {
                    Vector2 offset=offsets[n];
                    offset.x += ((hub * 17 + n * 11) % 41) - 20;
                    offset.y += ((hub * 13 + n * 19) % 43) - 21;
                    var habitat = n == 0 ? IsletHabitat.Rest : (IsletHabitat)((hub + n) % 3);
                    Add(result, new IsletDefinition {id=$"C{hub+1:00}-{n+1:00}",
                        title=MaydayRules.Islands[hub].title+" "+HabitatName(habitat),
                        center=MaydayRules.Islands[hub].center+new Vector3(offset.x,0,offset.y),
                        radius=22+(hub*7+n*11)%19, height=2.3f+((hub+n)%3)*.65f,
                        rotation=(hub*31+n*67)%360, homeIsland=hub, habitat=habitat});
                }
            // Two optional shores per passage; no compulsory route gates.
            int[] next={1,3,0,7,0,1,2,4,5};
            for(int hub=0;hub<next.Length;hub++)
            {
                var a=MaydayRules.Islands[hub].center;var b=MaydayRules.Islands[next[hub]].center;
                Vector3 along=(b-a).normalized,side=new Vector3(along.z,0,-along.x);
                for(int n=0;n<2;n++)
                    Add(result,new IsletDefinition {id=$"P{hub+1:00}-{n+1:00}",
                        title=$"{MaydayRules.Islands[hub].title} 길목 {n+1}",
                        center=Vector3.Lerp(a,b,n==0?.38f:.68f)+side*(n==0?95:-125),
                        radius=n==0?38:27+(hub%4)*3,height=n==0?2.6f:3.5f,
                        rotation=(hub*47+n*53)%360,homeIsland=hub,passage=true,
                        habitat=n==0?IsletHabitat.Rest:(IsletHabitat)(hub%3)});
            }
            return result.ToArray();
        }

        static void Add(List<IsletDefinition> existing,IsletDefinition item)
        {
            // Deterministic spacing also keeps the displayed chart and authored scene identical.
            Vector3 original=item.center;
            for(int attempt=0;attempt<80;attempt++)
            {
                bool clear=true;
                foreach(var main in MaydayRules.Islands)
                {
                    Vector3 p=item.center-main.center;
                    if(Mathf.Abs(p.x)<185+item.radius&&Mathf.Abs(p.z)<280+item.radius)clear=false;
                    if(Mathf.Abs(p.x)<75+item.radius&&Mathf.Abs(p.z)<540+item.radius)clear=false;
                }
                foreach(var other in existing)
                    if((other.center-item.center).sqrMagnitude<Mathf.Pow(other.radius+item.radius+85,2))clear=false;
                if(clear){existing.Add(item);return;}
                float angle=(attempt*137.5f+item.homeIsland*29)*Mathf.Deg2Rad;
                float distance=70+attempt*9;
                item.center=original+new Vector3(Mathf.Cos(angle)*distance,0,Mathf.Sin(angle)*distance);
            }
            throw new System.InvalidOperationException("No open-water spacing found for "+item.id);
        }

        public static string HabitatName(IsletHabitat habitat) => habitat switch
        {
            IsletHabitat.Grove => "야자 군락", IsletHabitat.Stone => "바위 여울",
            IsletHabitat.Driftwood => "표류 해변", _ => "쉼터"
        };

        public static IsletDefinition SupplyShore(int hub,bool passage)
        {
            foreach(var island in Islets)
                if(island.homeIsland==hub && island.passage==passage && island.habitat==IsletHabitat.Rest)return island;
            return null;
        }
        public static Vector3 SupplyPosition(int hub,int supplyIndex)
        {
            bool passage=supplyIndex==6||supplyIndex==9;
            var shore=SupplyShore(hub,passage);
            if(shore==null)return MaydayRules.Islands[hub].center+new Vector3(-68+(supplyIndex%5)*1.55f,12.4f,-80+(supplyIndex/5)*3.5f);
            float side=supplyIndex==6||supplyIndex==7?-1.3f:1.3f;
            return shore.center+Quaternion.Euler(0,shore.rotation,0)*new Vector3(side,shore.height+.06f,-shore.radius*.13f);
        }
    }
}
