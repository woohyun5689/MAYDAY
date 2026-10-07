using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Mayday
{
    // Original low-poly assets. All dimensions are metres; +Z is aircraft forward.
    public static class MaydayModels
    {
        public static readonly Dictionary<string, Material> Materials = new();
        static Mesh palmLeaf;
        public static Material Mat(string name, Color color, float metallic = 0, float smooth = .25f)
        {
            if (Materials.TryGetValue(name, out var cached) && cached) return cached;
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) {name = name};
            m.SetColor("_BaseColor", color); m.SetFloat("_Metallic", metallic); m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Cull",0);
            m.enableInstancing=true;
            Materials[name] = m; return m;
        }
        public static Material Cream => Mat("Ivory enamel", new(.91f,.88f,.73f));
        public static Material Red => Mat("Coral orange", new(.83f,.23f,.12f));
        public static Material Teal => Mat("Deep teal", new(.04f,.24f,.25f));
        public static Material Glass => Mat("Smoky cockpit glass", new(.16f,.40f,.46f), .35f,.82f);
        public static Material Dark => Mat("Rubber charcoal", new(.07f,.12f,.14f));
        public static Material Wood => Mat("Warm cedar", new(.49f,.28f,.13f));
        public static Material Metal => Mat("Brushed aluminium", new(.52f,.59f,.57f),.65f);
        public static Material Gold => Mat("Signal yellow", new(1,.64f,.12f));
        public static GameObject Root(string name, Transform parent, Vector3 pos = default)
        { var g = new GameObject(name); g.transform.SetParent(parent,false); g.transform.localPosition = pos; return g; }
        public static GameObject Shape(string name, Transform parent, PrimitiveType type, Vector3 pos, Vector3 scale, Material mat, bool collision = true, Vector3 rotation = default)
        {
            var g = GameObject.CreatePrimitive(type); g.name = name; g.transform.SetParent(parent,false);
            g.transform.localPosition = pos; g.transform.localScale = scale; g.transform.localEulerAngles = rotation;
            g.GetComponent<Renderer>().sharedMaterial = mat;
            if (!collision) Object.DestroyImmediate(g.GetComponent<Collider>());
            return g;
        }
        public static GameObject Box(string n, Transform p, Vector3 at, Vector3 size, Material m, bool col=true, Vector3 rot=default) => Shape(n,p,PrimitiveType.Cube,at,size,m,col,rot);
        public static GameObject MeshObject(string name, Transform parent, Mesh mesh, Material material, bool collider)
        {
            var g=Root(name,parent); g.AddComponent<MeshFilter>().sharedMesh=mesh; g.AddComponent<MeshRenderer>().sharedMaterial=material;
            if(collider)g.AddComponent<MeshCollider>().sharedMesh=mesh; return g;
        }
        public static Mesh FlatMesh(string name, List<Vector3> vertices, List<int> triangles)
        {
            var v=new Vector3[triangles.Count]; var t=new int[v.Length]; var uv=new Vector2[v.Length];
            for(int i=0;i<v.Length;i++){v[i]=vertices[triangles[i]];t[i]=i;uv[i]=new(v[i].x*.03f,v[i].z*.03f);}
            var mesh=new Mesh{name=name,indexFormat=IndexFormat.UInt32}; mesh.vertices=v;mesh.triangles=t;mesh.uv=uv;mesh.RecalculateNormals();mesh.RecalculateBounds();return mesh;
        }
        public static Mesh Tapered(string name, float[] z, float[] widths, float[] heights, float centerY, int sides=12)
        {
            var v=new List<Vector3>();var t=new List<int>();
            for(int k=0;k<z.Length;k++)for(int i=0;i<sides;i++){float a=2*Mathf.PI*i/sides;v.Add(new(Mathf.Cos(a)*widths[k],centerY+Mathf.Sin(a)*heights[k],z[k]));}
            for(int k=0;k<z.Length-1;k++)for(int i=0;i<sides;i++){int a=k*sides+i,b=k*sides+(i+1)%sides,c=b+sides,d=a+sides;t.AddRange(new[]{a,b,c,a,c,d});}
            return FlatMesh(name,v,t);
        }
        public static Mesh Wing(string name, float span,float rootChord,float tipChord,float sweep)
        {
            if(name=="Palm leaf"&&palmLeaf)return palmLeaf;
            var v=new List<Vector3>{new(0,0,-rootChord/2),new(0,.18f,rootChord/2),new(span,.04f,sweep+tipChord/2),new(span,-.02f,sweep-tipChord/2),new(0,-.18f,0),new(span,-.09f,sweep)};
            var t=new List<int>{0,1,2,0,2,3,0,4,1,1,4,5,1,5,2,2,5,3,3,5,4,3,4,0};var mesh=FlatMesh(name,v,t);if(name=="Palm leaf")palmLeaf=mesh;return mesh;
        }
        public static void Label(Transform parent,string text,Vector3 pos,float size,Color color,Vector3 rot=default)
        {
            var g=Root("Sign "+text,parent,pos);g.transform.localEulerAngles=rot;
            var t=g.AddComponent<TextMesh>();t.text=text;t.fontSize=64;t.characterSize=size/8;t.anchor=TextAnchor.MiddleCenter;t.alignment=TextAlignment.Center;t.color=color;
        }
        public static WorldStation Station(Transform parent,string id,string title,StationKind kind,int index,Vector3 pos,Vector3 size)
        {
            var g=Root(id,parent,pos);var s=g.AddComponent<WorldStation>();s.id=id;s.title=title;s.kind=kind;s.index=index;
            g.AddComponent<BoxCollider>().size=size;return s;
        }
        public static GameObject Aircraft(Transform parent)
        {
            var plane=Root("MD-09 • Wayfarer",parent,new(0,13.55f,-110));var p=plane.transform;
            Box("Cabin floor",p,new(0,.04f,.2f),new(3.65f,.24f,12.4f),Wood);
            Box("Keel",p,new(0,-.3f,.3f),new(3.3f,.55f,12.2f),Cream);
            Box("Aisle carpet",p,new(0,.17f,.2f),new(1.5f,.025f,11.4f),Teal,false);
            for(int side=-1;side<=1;side+=2)
            {
                for(int i=0;i<6;i++)
                {
                    float z=-4.8f+i*1.95f;
                    if(!(side==-1&&i==0))Box("Cabin lower wall",p,new(side*1.87f,.57f,z),new(.18f,1.0f,1.95f),Cream);
                    Box("Window pillar",p,new(side*1.87f,1.82f,z-.88f),new(.18f,1.6f,.14f),Cream);
                    Box("Coral belt",p,new(side*1.974f,.71f,z),new(.025f,.25f,1.83f),Red,false);
                    Box("Window sill",p,new(side*1.87f,1.06f,z),new(.23f,.12f,1.82f),Teal);
                    Box("Window header",p,new(side*1.83f,2.4f,z),new(.29f,.32f,1.95f),Cream);
                }
                Box("Roof chamfer",p,new(side*1.47f,2.7f,.25f),new(.85f,.15f,12.4f),Cream,true,new(0,0,-side*25));
                var wing=MeshObject("Main wing "+side,p,Wing("MD09 main airfoil "+side,side*9.8f,3.3f,1.75f,-1.1f),Cream,false);
                wing.transform.localPosition=new(side*1.65f,2.8f,.8f);
                Box("Wing stripe",p,new(side*8.6f,2.87f,-.05f),new(.8f,.07f,1.6f),Red,false);
                Shape("Navigation lamp",p,PrimitiveType.Sphere,new(side*11.35f,2.83f,-.3f),new(.22f,.16f,.22f),side<0?Red:Gold,false);
                var engine=MeshObject("Nacelle "+side,p,Tapered("Nacelle mesh",new[]{-1.4f,-.9f,1f,1.6f},new[]{.15f,.63f,.63f,.4f},new[]{.15f,.61f,.61f,.4f},0),Teal,false);
                engine.transform.localPosition=new(side*4.25f,2.23f,1.65f);
                var prop=Root("Propeller "+side,p,new(side*4.25f,2.23f,3.38f));
                Shape("Spinner",prop.transform,PrimitiveType.Sphere,Vector3.zero,new(.5f,.5f,.6f),Gold,false);
                for(int blade=0;blade<3;blade++)Box("Propeller blade",prop.transform,new(0,0,-.08f),new(.18f,2.75f,.09f),Dark,false,new(0,0,blade*60));
                var tail=MeshObject("Tailplane "+side,p,Wing("Tail airfoil "+side,side*3.4f,2,1,-.5f),Cream,false);tail.transform.localPosition=new(0,1.95f,-7.8f);
                Shape("Main wheel",p,PrimitiveType.Cylinder,new(side*1.35f,-1.12f,-1.5f),new(.76f,.18f,.76f),Dark,false,new(0,0,90));
                Box("Landing strut",p,new(side*1.35f,-.63f,-1.5f),new(.15f,.9f,.16f),Metal,false);
            }
            Box("Ceiling",p,new(0,2.86f,.25f),new(3.5f,.20f,12.4f),Cream);
            for(int i=0;i<3;i++)
            {
                var lamp=Root("Cabin warm light",p,new(0,2.5f,-3+i*3.4f)).AddComponent<Light>();lamp.type=LightType.Point;lamp.color=new(1,.88f,.67f);lamp.intensity=.75f;lamp.range=3.8f;lamp.shadows=LightShadows.Soft;lamp.shadowStrength=.8f;lamp.shadowBias=.04f;lamp.shadowNormalBias=.2f;
                Box("Cabin ceiling lamp",p,new(0,2.72f,-3+i*3.4f),new(.4f,.06f,.6f),Gold,false);
            }
            var nose=MeshObject("Faceted round nose",p,Tapered("MD09 nose",new[]{6.35f,7.2f,8.3f,8.75f},new[]{1.78f,1.65f,.85f,.02f},new[]{.76f,.68f,.38f,.02f},.35f),Cream,false);
            var tailcone=MeshObject("Tail cone",p,Tapered("MD09 tail",new[]{-9.6f,-8,-6.1f},new[]{.05f,.62f,1.8f},new[]{.05f,.55f,1.15f},1),Cream,false);
            Box("Rear pressure bulkhead",p,new(0,1.3f,-5.94f),new(3.58f,2.5f,.12f),Teal);
            Box("Tail fin",p,new(0,2.85f,-8),new(.22f,3.2f,2.0f),Red,false,new(-17,0,0));
            Label(p,"MD • 09",new(0,3.6f,-8.5f),.85f,Color.white,new(0,90,0));
            Shape("Nose wheel",p,PrimitiveType.Cylinder,new(0,-1.14f,5.3f),new(.55f,.17f,.55f),Dark,false,new(0,0,90));
            Box("Nose strut",p,new(0,-.69f,5.3f),new(.14f,.9f,.14f),Metal,false);
            Box("Cockpit upper frame",p,new(0,2.44f,6.5f),new(3.5f,.16f,.18f),Cream);
            Box("Windscreen centre bar",p,new(0,1.86f,6.54f),new(.075f,1.2f,.1f),Teal);
            Box("Instrument console",p,new(0,.95f,5.93f),new(3.2f,.5f,.75f),Teal);
            for(int i=0;i<5;i++)
            {
                Shape("Round flight gauge",p,PrimitiveType.Cylinder,new(-1.1f+i*.54f,1.21f,5.74f),new(.36f,.024f,.36f),Dark,false,new(90,0,0));
                Box("Gauge needle",p,new(-1.1f+i*.54f,1.22f,5.71f),new(.025f,.22f,.015f),Gold,false,new(0,0,20+i*30));
            }
            Box("Pilot cushion",p,new(-.65f,.48f,4.65f),new(.8f,.22f,.9f),Red);
            Box("Pilot back",p,new(-.65f,.91f,4.24f),new(.8f,1.1f,.17f),Red);
            Box("Control column",p,new(-.65f,.87f,5.3f),new(.09f,.68f,.09f),Metal,false);
            Box("Yoke",p,new(-.65f,1.16f,5.3f),new(.55f,.065f,.09f),Dark,false);
            Station(p,"pilot","조종석",StationKind.Pilot,0,new(-.65f,1.1f,4.9f),new(.9f,1.5f,1.95f));
            Station(p,"board","기내 탑승",StationKind.Door,0,new(-2.7f,-.36f,-4.75f),new(1.1f,1.1f,1.6f));
            Station(p,"exit","기체에서 내리기",StationKind.Door,1,new(-1.73f,1.1f,-4.75f),new(.2f,2,1.5f));
            for(int i=0;i<4;i++)Box("Boarding step",p,new(-2.15f-i*.4f,-.12f-i*.34f,-4.75f),new(.5f,.16f,1.25f),Metal);
            for(int i=0;i<5;i++)
            {
                float z=-3.35f+i*1.53f;
                // Keep stable IDs for old checkpoints and a fire-extinguisher target.
                // Crafting/repair no longer needs physical panels or material trays.
                var station=Station(p,"repair-"+i,i==0?"엔진 화재 진압":MaydayRules.Systems[i],StationKind.Repair,i,new(1.47f,1.22f,z),new(.5f,1.0f,1.1f));
                station.GetComponent<Collider>().enabled=i==0;
            }
            for(int i=0;i<12;i++)
            {
                int row=i%6;float y=i<6?.53f:1.4f,z=-2.9f+row*1.05f;
                Box("Cargo shelf "+i,p,new(-1.35f,y-.33f,z),new(.74f,.09f,.94f),Metal);
                Station(p,"cargo-"+i,"화물 슬롯 "+(i+1),StationKind.Cargo,i,new(-1.37f,y,z),new(.76f,.69f,.96f));
                Label(p,(i+1).ToString("00"),new(-.972f,y-.24f,z),.17f,Gold.color,new(0,-90,0));
            }
            Label(p,"WAYFARER\nMAYDAY ISLANDS",new(0,2.03f,-5.85f),.4f,new(.94f,.83f,.56f),new(0,180,0));
            Station(p,"supply","엔진 연료 공급",StationKind.Supply,0,new(.95f,1.48f,5.42f),new(.45f,.45f,.32f));
            Box("Supply lever",p,new(.95f,1.36f,5.5f),new(.06f,.25f,.08f),Red,false,new(25,0,0));
            Station(p,"fuel-port","연료 주입구",StationKind.FuelPort,0,new(2.03f,.28f,-3.6f),new(.35f,.65f,.65f));
            Shape("Fuel cap",p,PrimitiveType.Cylinder,new(1.99f,.3f,-3.6f),new(.42f,.06f,.42f),Gold,false,new(0,0,90));
            Label(p,"FUEL · 120 L",new(2.04f,.75f,-3.6f),.22f,Teal.color,new(0,-90,0));
            Station(p,"nav","항로 지도",StationKind.Navigation,0,new(1.23f,1.32f,4.65f),new(.6f,.6f,.8f));
            Box("Navigation chart",p,new(1.22f,1.28f,4.65f),new(.65f,.12f,.8f),Gold,false);
            // Runtime damage is attached to the current aircraft's real repair surfaces.
            return plane;
        }
        public static GameObject Item(Transform parent, string id, ItemKind kind, float amount, Vector3 pos)
        {
            var g=Root(id,parent,pos);bool active=g.activeSelf;g.SetActive(false);
            // Assign kind before Awake: otherwise runtime-created items would
            // briefly instantiate the enum's default Metal visual.
            var item=g.AddComponent<WorldItem>();item.id=id;item.kind=kind;item.initialAmount=amount;
            var p=g.transform;
            if(!MaydayPropVisuals.Apply(item)) switch(kind)
            {
                case ItemKind.Fuel:
                    Box("Jerry can",p,new(0,.28f,0),new(.45f,.57f,.27f),Gold,false);
                    Box("Handle",p,new(0,.63f,0),new(.25f,.09f,.1f),Dark,false);
                    Shape("Fuel lid",p,PrimitiveType.Cylinder,new(.17f,.58f,0),new(.12f,.04f,.12f),Red,false);break;
                case ItemKind.Tool:
                    Box("Wrench grip",p,new(0,.15f,0),new(.12f,.35f,.09f),Red,false);
                    Shape("Wrench head",p,PrimitiveType.Cylinder,new(0,.39f,0),new(.25f,.055f,.25f),Metal,false,new(90,0,0));break;
                case ItemKind.Extinguisher:
                    Shape("Fire cylinder",p,PrimitiveType.Cylinder,new(0,.3f,0),new(.24f,.27f,.24f),Red,false);
                    Box("Valve",p,new(0,.63f,0),new(.24f,.08f,.12f),Dark,false);
                    Box("Hose",p,new(.16f,.32f,0),new(.06f,.45f,.06f),Dark,false);break;
                case ItemKind.FlareGun:
                    Box("Flare barrel",p,new(0,.28f,.08f),new(.14f,.17f,.44f),Red,false);
                    Box("Flare grip",p,new(0,.1f,-.1f),new(.13f,.3f,.14f),Dark,false,new(-20,0,0));break;
                case ItemKind.Water:
                    Shape("Water bottle",p,PrimitiveType.Cylinder,new(0,.22f,0),new(.21f,.22f,.21f),Glass,false);
                    Shape("Bottle cap",p,PrimitiveType.Cylinder,new(0,.47f,0),new(.13f,.03f,.13f),Cream,false);break;
                default:
                    Material m=kind==ItemKind.Metal?Teal:kind==ItemKind.Electronics?Red:kind==ItemKind.Ration?Gold:Cream;
                    Box("Resource case",p,new(0,.23f,0),new(.6f,.46f,.48f),m,false);
                    Box("Strap A",p,new(-.2f,.24f,0),new(.055f,.49f,.51f),Metal,false);
                    Box("Strap B",p,new(.2f,.24f,0),new(.055f,.49f,.51f),Metal,false);break;
            }
            if(!g.GetComponent<BoxCollider>())g.AddComponent<BoxCollider>();
            item.FitCollider();g.SetActive(active);
            return g;
        }
        public static GameObject Character(Transform parent,int index)
        {
            var g=Root("Crew "+index,parent);var p=g.transform;var outfit=Mat("Crew jacket "+index,new[]{new Color(.83f,.3f,.18f),new(.18f,.52f,.53f),new(.91f,.68f,.19f),new(.48f,.42f,.63f)}[index%4]);
            Shape("Jacket",p,PrimitiveType.Capsule,new(0,.98f,0),new(.56f,.48f,.38f),outfit,false);
            Shape("Head",p,PrimitiveType.Sphere,new(0,1.63f,0),new(.42f,.43f,.4f),Mat("Skin",new(.84f,.62f,.42f)),false);
            Shape("Cap",p,PrimitiveType.Sphere,new(0,1.83f,0),new(.47f,.17f,.44f),outfit,false);
            Box("Cap visor",p,new(0,1.79f,.22f),new(.44f,.055f,.22f),outfit,false);
            Box("Backpack",p,new(0,1.05f,-.24f),new(.43f,.54f,.22f),Wood,false);
            for(int s=-1;s<=1;s+=2)
            {
                Box("Leg "+s,p,new(s*.14f,.41f,0),new(.21f,.74f,.22f),Teal,false);
                Box("Boot "+s,p,new(s*.14f,.08f,.07f),new(.23f,.17f,.36f),Dark,false);
                Shape("Arm "+s,p,PrimitiveType.Capsule,new(s*.34f,1.02f,0),new(.19f,.36f,.19f),outfit,false);
                Shape("Eye "+s,p,PrimitiveType.Sphere,new(s*.09f,1.64f,.188f),new(.04f,.045f,.025f),Dark,false);
            }
            return g;
        }
        public static void Palm(Transform parent,Vector3 pos,float size,float angle)
        {
            var g=Root("Palm",parent,pos);g.transform.localScale=Vector3.one*size;g.transform.localEulerAngles=new(0,angle,0);
            Shape("Trunk",g.transform,PrimitiveType.Cylinder,new(0,2.7f,0),new(.47f,2.7f,.47f),Wood,true,new(0,0,7));
            for(int j=0;j<7;j++)
            {
                var leaf=MeshObject("Palm frond",g.transform,Wing("Palm leaf",3.5f,.8f,.08f,.35f),Mat("Palm jade",new(.19f,.43f,.23f)),false);
                leaf.transform.localPosition=new(-.6f,5.5f,0);leaf.transform.localEulerAngles=new(0,j*360f/7,-12);
            }
        }
    }
}
