using System.Collections.Generic;
using UnityEngine;

namespace Mayday
{
    public enum IsletHabitat { Grove, Stone, Driftwood, Rest }

    // Small shores are geography, not extra runway/destination indices.
    public sealed class IsletDefinition
    {
        public string id, title, modelCode;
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
        public const string LayoutVersion = "expanded-islets-180-2026-10-07";
        public static IsletDefinition[] Islets {get;private set;} = CreateIslets();
        public static void ReloadLayout() => Islets=CreateIslets();

        public static Vector2 MainPlateau(int index) => new(120 + index % 3 * 3, 207 + index % 2 * 3);
        // Fixed abandoned strips: departure, one intermediate stop, final listed island.
        public static bool HasRunway(int index) => index==0 || index==5 || index==MaydayRules.Islands.Length-1;
        public static Vector2 MainShore(int index)
        {
            var model=MaydayEnvironmentCatalog.Model(MaydayRules.Islands[index].id);
            return model==null?MainPlateau(index)+new Vector2(26,30):new(model.halfWidth,model.halfLength);
        }
        public static Vector3 MainSupplyAnchor(int index)
        {
            if(HasRunway(index))return new(-68,12,-80);
            return MaydayEnvironmentCatalog.Model(MaydayRules.Islands[index].id)?.supply??new Vector3(-68,12,-80);
        }
        public static Vector3 CrewSpawn(int index,int actor=0) => MaydayRules.Islands[index].center+
            (HasRunway(index)?new Vector3(-8-actor*1.1f,12.3f,-112):MainSupplyAnchor(index)+new Vector3(-2-actor*.6f,.3f,-3));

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
            // Append after the original 63 shores so their positions, model assignments
            // and supply sites remain stable. Extra islets form loose outer clusters.
            var outerOffsets=new[] {new Vector2(-540,275),new Vector2(480,-350),new Vector2(-280,-480)};
            for(int hub=0;hub<MaydayRules.Islands.Length;hub++)
            {
                for(int n=0;n<outerOffsets.Length;n++)
                {
                    Vector2 offset=outerOffsets[n]+new Vector2((hub*23+n*17)%71-35,(hub*19+n*29)%67-33);
                    var habitat=(IsletHabitat)((hub+n+1)%3);
                    Add(result,new IsletDefinition {id=$"C{hub+1:00}-{n+6:00}",
                        title=MaydayRules.Islands[hub].title+" 바깥 "+HabitatName(habitat),
                        center=MaydayRules.Islands[hub].center+new Vector3(offset.x,0,offset.y),
                        radius=16+(hub*5+n*7)%14,height=2.3f,
                        rotation=(hub*43+n*101+23)%360,homeIsland=hub,habitat=habitat});
                }
                var a=MaydayRules.Islands[hub].center;var b=MaydayRules.Islands[next[hub]].center;
                Vector3 along=(b-a).normalized,side=new Vector3(along.z,0,-along.x);
                for(int n=0;n<2;n++)
                    Add(result,new IsletDefinition {id=$"P{hub+1:00}-{n+3:00}",
                        title=$"{MaydayRules.Islands[hub].title} 길목 작은섬 {n+3}",
                        center=Vector3.Lerp(a,b,n==0?.22f:.84f)+side*(n==0?220:-250),
                        radius=15+(hub*3+n*7)%12,height=2.3f,
                        rotation=(hub*71+n*113+41)%360,homeIsland=hub,passage=true,
                        habitat=(IsletHabitat)((hub+n+2)%3)});
            }
            // Append another 72 shores without changing the first 108 model assignments.
            // Uneven outer groups and offset passage shores leave open water between them.
            var expandedOffsets=new[] {new Vector2(660,210),new Vector2(-690,-230),
                new Vector2(410,640),new Vector2(-510,610),new Vector2(510,-640)};
            float[] passageFractions={.31f,.53f,.76f};
            float[] passageSides={-365,340,-390};
            for(int hub=0;hub<MaydayRules.Islands.Length;hub++)
            {
                for(int n=0;n<expandedOffsets.Length;n++)
                {
                    Vector2 offset=expandedOffsets[n]+new Vector2((hub*37+n*43)%131-65,(hub*53+n*31)%113-56);
                    var habitat=(IsletHabitat)((hub+n+2)%3);
                    Add(result,new IsletDefinition {id=$"C{hub+1:00}-{n+9:00}",
                        title=MaydayRules.Islands[hub].title+" 외곽 "+HabitatName(habitat),
                        center=MaydayRules.Islands[hub].center+new Vector3(offset.x,0,offset.y),
                        radius=17+(hub*7+n*11)%19,height=2.3f,
                        rotation=(hub*61+n*137+17)%360,homeIsland=hub,habitat=habitat});
                }
                var a=MaydayRules.Islands[hub].center;var b=MaydayRules.Islands[next[hub]].center;
                Vector3 along=(b-a).normalized,side=new Vector3(along.z,0,-along.x);
                for(int n=0;n<passageFractions.Length;n++)
                    Add(result,new IsletDefinition {id=$"P{hub+1:00}-{n+5:00}",
                        title=$"{MaydayRules.Islands[hub].title} 길목 작은섬 {n+5}",
                        center=Vector3.Lerp(a,b,passageFractions[n])+side*(passageSides[n]+(hub*29+n*17)%91-45),
                        radius=15+(hub*11+n*7)%17,height=2.3f,
                        rotation=(hub*83+n*127+59)%360,homeIsland=hub,passage=true,
                        habitat=(IsletHabitat)((hub+n)%3)});
            }
            var codes=new List<string>();
            for(int i=1;i<=54;i++)if(i!=22&&i!=27&&i!=28&&i!=31&&i!=47)codes.Add($"S{i:00}");
            for(int i=0;i<result.Count;i++)
            {
                result[i].modelCode=codes[i%codes.Count];
                result[i].title+=" · "+result[i].modelCode;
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
                for(int mainIndex=0;mainIndex<MaydayRules.Islands.Length;mainIndex++)
                {
                    var main=MaydayRules.Islands[mainIndex];
                    Vector3 p=item.center-main.center;
                    var extent=MainShore(mainIndex);
                    if(Mathf.Abs(p.x)<extent.x+35+item.radius&&Mathf.Abs(p.z)<extent.y+35+item.radius)clear=false;
                    if(HasRunway(mainIndex)&&Mathf.Abs(p.x)<75+item.radius&&Mathf.Abs(p.z)<540+item.radius)clear=false;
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
            IsletHabitat.Grove => "해안 숲", IsletHabitat.Stone => "바위 여울",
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
            var model=MaydayEnvironmentCatalog.Model(shore.modelCode);
            if(model!=null)
            {
                Vector3 point=model.supply+new Vector3(side,.08f,0);
                point*=shore.radius/40;
                return shore.center+Quaternion.Euler(0,shore.rotation,0)*point;
            }
            return shore.center+Quaternion.Euler(0,shore.rotation,0)*new Vector3(side,shore.height+.06f,-shore.radius*.13f);
        }
    }
}
