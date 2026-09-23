using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Mayday
{
    public static class MaydayWorldBuilder
    {
        public static GameObject Build(MaydayBalance balance)
        {
            var root=new GameObject("MAYDAY ISLANDS");
            var session=root.AddComponent<MaydaySession>();session.balance=balance;
            var environment=MaydayModels.Root("Archipelago • 9 islands",root.transform);
            var sea=MaydayModels.Box("Open sea",environment.transform,new(-200,0,2300),new(16000,.18f,16000),MaydayModels.Mat("Turquoise ocean",new(.05f,.48f,.58f),.3f,.78f),false);
            var waterShader=Shader.Find("Mayday/Ocean");if(waterShader){var water=new Material(waterShader){name="Living turquoise sea"};sea.GetComponent<Renderer>().sharedMaterial=water;}
            var sun=MaydayModels.Root("Golden afternoon sun",root.transform);sun.transform.rotation=Quaternion.Euler(42,-32,0);
            var light=sun.AddComponent<Light>();light.type=LightType.Directional;light.color=new(1,.91f,.76f);light.intensity=2;light.shadows=LightShadows.Soft;
            RenderSettings.sun=light;RenderSettings.ambientMode=AmbientMode.Trilight;
            RenderSettings.ambientSkyColor=new(.52f,.76f,.86f);RenderSettings.ambientEquatorColor=new(.41f,.57f,.59f);RenderSettings.ambientGroundColor=new(.26f,.29f,.23f);
            RenderSettings.fog=true;RenderSettings.fogMode=FogMode.ExponentialSquared;RenderSettings.fogColor=new(.56f,.79f,.84f);RenderSettings.fogDensity=.00014f;
            var sky=new Material(Shader.Find("Skybox/Procedural")){name="Island afternoon sky"};sky.SetFloat("_SunSize",.025f);sky.SetColor("_SkyTint",new(.4f,.64f,.77f));sky.SetColor("_GroundColor",new(.35f,.58f,.65f));sky.SetFloat("_AtmosphereThickness",.75f);RenderSettings.skybox=sky;
            var post=MaydayModels.Root("Atmosphere",root.transform).AddComponent<Volume>();post.isGlobal=true;
            post.sharedProfile=ScriptableObject.CreateInstance<VolumeProfile>();post.sharedProfile.name="Mayday atmosphere";
            var tonemap=post.sharedProfile.Add<Tonemapping>();tonemap.mode.Override(TonemappingMode.ACES);
            var bloom=post.sharedProfile.Add<Bloom>();bloom.intensity.Override(.18f);bloom.threshold.Override(1.2f);
            var color=post.sharedProfile.Add<ColorAdjustments>();color.postExposure.Override(.15f);color.saturation.Override(8);
            for(int i=0;i<MaydayRules.Islands.Length;i++)BuildIsland(environment.transform,i);
            var aircraft=MaydayModels.Aircraft(root.transform);session.aircraft=aircraft.AddComponent<AircraftController>();
            session.aircraft.smokeShader=Shader.Find("Mayday/Smoke");
            var p=aircraft.transform;
            for(int i=0;i<2;i++)
            {
                MaydayModels.Item(p,"tool-"+i,ItemKind.Tool,1,new(-.7f+i*.48f,.3f,-5.45f));
                MaydayModels.Item(p,"extinguisher-"+i,ItemKind.Extinguisher,100,new(.35f+i*.5f,.2f,-5.45f));
            }
            MaydayModels.Label(p,"TOOLS / FIRE",new(0,1.07f,-5.82f),.24f,Color.white,new(0,180,0));
            var player=MaydayModels.Root("Local explorer",root.transform,new(-8,12.4f,-112));
            var motor=player.AddComponent<MaydayPlayer>();session.player=motor;
            var cc=player.AddComponent<CharacterController>();cc.height=1.8f;cc.radius=.29f;cc.center=new(0,.9f,0);cc.stepOffset=.35f;cc.slopeLimit=48;
            var cam=MaydayModels.Root("First person camera",player.transform,new(0,1.62f,0));cam.tag="MainCamera";
            motor.view=cam.AddComponent<Camera>();motor.view.fieldOfView=78;motor.view.nearClipPlane=.055f;motor.view.farClipPlane=10000;
            cam.AddComponent<AudioListener>();var cameraData=cam.AddComponent<UniversalAdditionalCameraData>();cameraData.renderPostProcessing=true;
            root.AddComponent<MaydayUI>();root.AddComponent<MaydayNetwork>();root.AddComponent<MaydayAudio>();root.AddComponent<MaydaySmokeTest>();
            return root;
        }
        static void BuildIsland(Transform parent,int index)
        {
            var d=MaydayRules.Islands[index];var island=MaydayModels.Root(d.id+" • "+d.title,parent,d.center);var p=island.transform;
            var rng=new System.Random(1773+index*319);
            float Rand(float a,float b)=>(float)(a+rng.NextDouble()*(b-a));
            var v=new List<Vector3>();var t=new List<int>();const int segments=64;
            float[] radii={0,170,214,264,320,358};float[] heights={12,12,11.6f,6.7f,.6f,-5};
            for(int ring=0;ring<radii.Length;ring++)for(int s=0;s<segments;s++)
            {
                float a=s*2*Mathf.PI/segments;float variation=ring<2?1:1+.065f*Mathf.Sin(a*5+index)+.035f*Mathf.Cos(a*9);
                v.Add(new(Mathf.Cos(a)*radii[ring]*variation,heights[ring],Mathf.Sin(a)*radii[ring]*variation));
            }
            var sand=MaydayModels.Mat("Golden sand",new(.81f,.70f,.45f));
            for(int ring=0;ring<radii.Length-1;ring++)
            {
                t.Clear();for(int s=0;s<segments;s++){int a=ring*segments+s,b=ring*segments+(s+1)%segments,c=b+segments,e=a+segments;t.AddRange(new[]{a,b,c,a,c,e});}
                MaydayModels.MeshObject("Island ring "+ring,p,MaydayModels.FlatMesh(d.id+" terrain "+ring,v,t),ring<2?MaydayModels.Mat("Island turf "+index,d.color):sand,true);
            }
            var road=MaydayModels.Mat("Runway asphalt",new(.15f,.23f,.24f));
            MaydayModels.Box("Runway 36 / 18",p,new(0,12.13f,0),new(24,.2f,380),road);
            MaydayModels.Box("Apron",p,new(-36,12.12f,-107),new(50,.16f,72),road);
            for(int j=-8;j<=8;j++)MaydayModels.Box("Runway centre dash",p,new(0,12.245f,j*20),new(.55f,.025f,9),MaydayModels.Cream,false);
            for(int s=-1;s<=1;s+=2)
            {
                MaydayModels.Box("Runway edge",p,new(s*10.8f,12.245f,0),new(.22f,.025f,376),MaydayModels.Cream,false);
                for(int j=-9;j<=9;j++)MaydayModels.Shape("Runway edge light",p,PrimitiveType.Sphere,new(s*12.5f,12.35f,j*20),new(.32f,.25f,.32f),MaydayModels.Gold,false);
                for(int j=0;j<4;j++)MaydayModels.Box("Threshold keys",p,new(s*(2+j*2.1f),12.26f,-170),new(1.2f,.025f,12),MaydayModels.Cream,false);
            }
            MaydayModels.Label(p,"36",new(0,12.27f,-142),8,Color.white,new(90,0,0));
            BuildHangar(p,new(-73,12,-83),index);
            MaydayModels.Box("Footpath to supplies",p,new(-46,12.09f,-85),new(65,.08f,5),sand,false);
            var sign=MaydayModels.Root("Airfield sign",p,new(-32,12,-137));
            MaydayModels.Box("Post A",sign.transform,new(-2,1.7f,0),new(.2f,3.4f,.2f),MaydayModels.Wood);
            MaydayModels.Box("Post B",sign.transform,new(2,1.7f,0),new(.2f,3.4f,.2f),MaydayModels.Wood);
            MaydayModels.Box("Board",sign.transform,new(0,2.8f,0),new(6.5f,1.45f,.14f),MaydayModels.Teal);
            MaydayModels.Label(sign.transform,d.id+" / "+d.subtitle,new(0,2.85f,-.085f),.32f,Color.white);
            // Fixed supply IDs survive visits and checkpoint restoration.
            var kinds=new[]{ItemKind.Metal,ItemKind.Metal,ItemKind.Electronics,ItemKind.Sealant,ItemKind.Fuel,ItemKind.Fuel,ItemKind.Fuel,ItemKind.Ration,ItemKind.Water,ItemKind.FlareGun};
            for(int j=0;j<kinds.Length;j++)
            {
                float amount=kinds[j]==ItemKind.Fuel?20:kinds[j]==ItemKind.FlareGun?8:kinds[j]<=ItemKind.Sealant?4:1;
                MaydayModels.Item(p,d.id+"-supply-"+j,kinds[j],amount,new(-68+(j%5)*1.55f,12.4f,-80+(j/5)*3.5f));
            }
            // Tutorial supplies are visible beside the apron, before the longer warehouse trip.
            if(index==0)
            {
                MaydayModels.Box("Tutorial work table",p,new(-10,12.35f,-103),new(4,.7f,1.1f),MaydayModels.Wood);
                MaydayModels.Item(p,"tutorial-metal",ItemKind.Metal,4,new(-11,12.72f,-103));
                MaydayModels.Item(p,"tutorial-fuel",ItemKind.Fuel,20,new(-9,12.72f,-103));
                MaydayModels.Label(p,"01  SUPPLIES",new(-10,14,-102.8f),.45f,MaydayModels.Teal.color);
            }
            MaydayModels.Station(p,d.id+"-service","지상 서비스 · 소화기 충전",StationKind.Service,index,new(-79,13,-88),new(2,2,1));
            MaydayModels.Box("Service chest",p,new(-79,12.5f,-88),new(1.8f,1,.8f),MaydayModels.Red);
            MaydayModels.Station(p,d.id+"-save","안전 착륙 체크포인트",StationKind.Checkpoint,index,new(-32,13,-105),new(1.2f,1.8f,1));
            MaydayModels.Box("Flight log kiosk",p,new(-32,12.8f,-105),new(.8f,1.6f,.5f),MaydayModels.Teal);
            MaydayModels.Label(p,"FLIGHT LOG",new(-32,14,-105),.3f,MaydayModels.Teal.color);
            for(int j=0;j<55;j++)
            {
                float angle=Rand(0,Mathf.PI*2),radius=Rand(95,225);Vector3 pos=new(Mathf.Cos(angle)*radius,12,Mathf.Sin(angle)*radius);
                if(Mathf.Abs(pos.x)<32||Vector3.Distance(pos,new(-73,12,-83))<29)continue;
                if(radius>210)pos.y=10;
                if(j%4!=0)MaydayModels.Palm(p,pos,Rand(.8f,1.5f),Rand(0,360));
                else MaydayModels.Shape("Coastal boulder",p,PrimitiveType.Sphere,pos+Vector3.up*1.8f,new(Rand(4,9),Rand(3,7),Rand(4,9)),MaydayModels.Mat("Coastal stone",new(.42f,.48f,.43f)),true);
            }
            for(int j=0;j<10;j++)
            {
                var cloud=MaydayModels.Root("Trade wind cloud",p,new(Rand(-600,600),Rand(175,310),Rand(-650,650)));
                for(int k=0;k<3;k++)MaydayModels.Shape("Cloud lobe",cloud.transform,PrimitiveType.Sphere,new(k*19,0,0),new(57,18+9*k,34),MaydayModels.Mat("Cloud cream",new(.89f,.93f,.90f)),false);
            }
            // Landmark families distinguish the experimental islands without making them required stops.
            if(index==3)BuildLighthouse(p,new(67,12,100));
            else if(index==2)BuildShipwreck(p,new(95,7,228));
            else if(index==5)BuildWindmill(p,new(78,12,115));
            else if(index==7)BuildTower(p,new(68,12,70),true);
            else if(index==8)BuildGreenhouse(p,new(60,12,74));
            else BuildTower(p,new(39,12,-95),false);
            var windsock=MaydayModels.Root("Windsock",p,new(22,12,-155));
            MaydayModels.Shape("Mast",windsock.transform,PrimitiveType.Cylinder,new(0,3,0),new(.12f,3,.12f),MaydayModels.Cream);
            for(int j=0;j<5;j++)MaydayModels.Shape("Sock stripe",windsock.transform,PrimitiveType.Cylinder,new(.2f+j*.38f,5.7f-j*.05f,0),new(.46f-j*.065f,.2f,.46f-j*.065f),j%2==0?MaydayModels.Red:MaydayModels.Cream,false,new(0,0,85));
        }
        static void BuildHangar(Transform p,Vector3 at,int i)
        {
            var g=MaydayModels.Root("Supply hangar",p,at).transform;
            MaydayModels.Box("Concrete pad",g,new(0,.13f,0),new(19,.3f,20),MaydayModels.Cream);
            MaydayModels.Box("Rear wall",g,new(0,3,9.5f),new(19,6,.25f),MaydayModels.Teal);
            MaydayModels.Box("Side wall",g,new(-9.4f,3,0),new(.25f,6,19),MaydayModels.Teal);
            for(int s=-1;s<=1;s+=2)MaydayModels.Box("Roof slope",g,new(s*4.6f,6.8f,0),new(10,.25f,21),MaydayModels.Red,true,new(0,0,s*-12));
            for(int s=-1;s<=1;s+=2)MaydayModels.Box("Front post",g,new(s*9.2f,3,-9.5f),new(.3f,6,.3f),MaydayModels.Metal);
            MaydayModels.Label(g,"SUPPLIES / "+MaydayRules.Islands[i].id,new(0,5,-9.7f),.95f,Color.white);
            MaydayModels.Box("Supply bench",g,new(7,.25f,5),new(9,.4f,6),MaydayModels.Wood);
            for(int k=0;k<5;k++)MaydayModels.Box("Storage crate",g,new(-6+(k%2)*2.2f,.6f,3+k*1.1f),new(1.6f,1.2f,1.4f),MaydayModels.Wood);
        }
        static void BuildTower(Transform p,Vector3 at,bool radar)
        {
            var g=MaydayModels.Root(radar?"Weather observatory":"Control tower",p,at).transform;
            MaydayModels.Box("Tower",g,new(0,5,0),new(5,10,5),MaydayModels.Cream);
            MaydayModels.Box("Observation deck",g,new(0,10.7f,0),new(8,2.5f,7),MaydayModels.Glass);
            MaydayModels.Box("Tower roof",g,new(0,12.2f,0),new(9,.4f,8),MaydayModels.Red);
            if(radar)MaydayModels.Shape("Radar dish",g,PrimitiveType.Sphere,new(0,15,0),new(8,8,2),MaydayModels.Cream,false,new(-35,0,0));
            else MaydayModels.Shape("Aerial",g,PrimitiveType.Cylinder,new(0,14,0),new(.12f,2,.12f),MaydayModels.Metal);
        }
        static void BuildLighthouse(Transform p,Vector3 at)
        {
            var g=MaydayModels.Root("Last light",p,at).transform;
            for(int i=0;i<7;i++)MaydayModels.Shape("Lighthouse stripe",g,PrimitiveType.Cylinder,new(0,2+i*4,0),new(8-i*.45f,2,8-i*.45f),i%2==0?MaydayModels.Cream:MaydayModels.Red);
            MaydayModels.Shape("Lantern",g,PrimitiveType.Cylinder,new(0,29,0),new(6,1.8f,6),MaydayModels.Glass);
            MaydayModels.Shape("Lantern roof",g,PrimitiveType.Sphere,new(0,31,0),new(8,2,8),MaydayModels.Red);
            var lamp=MaydayModels.Root("Beacon",g,new(0,29,0)).AddComponent<Light>();lamp.type=LightType.Point;lamp.color=new(1,.73f,.3f);lamp.intensity=18;lamp.range=90;
        }
        static void BuildWindmill(Transform p,Vector3 at)
        {
            var g=MaydayModels.Root("Windmill",p,at).transform;MaydayModels.Shape("Tower",g,PrimitiveType.Cylinder,new(0,7,0),new(4,7,4),MaydayModels.Cream);
            for(int i=0;i<4;i++)MaydayModels.Box("Sail",g,new(0,13,-2.5f),new(1,18,.16f),MaydayModels.Wood,false,new(0,0,i*45));
        }
        static void BuildShipwreck(Transform p,Vector3 at)
        {
            var g=MaydayModels.Root("Driftwood wreck",p,at).transform;g.localEulerAngles=new(0,35,12);
            MaydayModels.Shape("Wreck hull",g,PrimitiveType.Capsule,new(0,0,0),new(11,5,30),MaydayModels.Wood);
            MaydayModels.Box("Wreck cabin",g,new(0,4,2),new(7,5,7),MaydayModels.Cream);
            MaydayModels.Box("Broken mast",g,new(0,10,0),new(.5f,15,.5f),MaydayModels.Wood,false,new(0,0,-15));
        }
        static void BuildGreenhouse(Transform p,Vector3 at)
        {
            var g=MaydayModels.Root("Greenhouse",p,at).transform;
            for(int i=0;i<5;i++){MaydayModels.Box("Frame",g,new(i*3,3,0),new(.15f,6,12),MaydayModels.Cream);MaydayModels.Box("Raised planter",g,new(i*3,.8f,0),new(2,1.4f,10),MaydayModels.Wood);}
            MaydayModels.Box("Glass roof",g,new(6,6,0),new(16,.2f,13),MaydayModels.Glass);
        }
    }
}
