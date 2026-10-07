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
            var environment=MaydayModels.Root(MaydayArchipelago.EnvironmentName,root.transform);
            var sea=MaydayModels.Box("Open sea",environment.transform,new(-200,0,2300),new(16000,.18f,16000),MaydayModels.Mat("Turquoise ocean",new(.05f,.48f,.58f),.3f,.78f),false);
            var waterShader=Shader.Find("Mayday/Ocean");if(waterShader){var water=new Material(waterShader){name="Living turquoise sea"};sea.GetComponent<Renderer>().sharedMaterial=water;}
            var sun=MaydayModels.Root("Golden afternoon sun",root.transform,new(0,500,0));sun.transform.rotation=Quaternion.Euler(42,-32,0);
            var light=sun.AddComponent<Light>();light.type=LightType.Directional;light.color=new(1,.97f,.94f);light.intensity=1.3f;light.shadows=LightShadows.Soft;light.shadowStrength=.90f;
            RenderSettings.sun=light;RenderSettings.ambientMode=AmbientMode.Trilight;
            RenderSettings.ambientSkyColor=new(.55f,.62f,.68f);RenderSettings.ambientEquatorColor=new(.43f,.48f,.42f);RenderSettings.ambientGroundColor=new(.23f,.23f,.19f);
            RenderSettings.fog=true;RenderSettings.fogMode=FogMode.ExponentialSquared;RenderSettings.fogColor=new(.60f,.68f,.70f);RenderSettings.fogDensity=.00014f;
            var sky=new Material(Shader.Find("Skybox/Procedural")){name="Island afternoon sky"};sky.SetFloat("_SunSize",.025f);sky.SetColor("_SkyTint",new(.48f,.55f,.62f));sky.SetColor("_GroundColor",new(.28f,.32f,.31f));sky.SetFloat("_AtmosphereThickness",1.05f);sky.SetFloat("_Exposure",1);RenderSettings.skybox=sky;
            var post=MaydayModels.Root("Atmosphere",root.transform).AddComponent<Volume>();post.isGlobal=true;
            post.sharedProfile=ScriptableObject.CreateInstance<VolumeProfile>();post.sharedProfile.name="Mayday atmosphere";
            var tonemap=post.sharedProfile.Add<Tonemapping>();tonemap.mode.Override(TonemappingMode.ACES);
            var bloom=post.sharedProfile.Add<Bloom>();bloom.intensity.Override(.015f);bloom.threshold.Override(1.8f);bloom.scatter.Override(.28f);bloom.clamp.Override(3);
            var color=post.sharedProfile.Add<ColorAdjustments>();color.postExposure.Override(0);color.saturation.Override(-3);color.contrast.Override(1);
            for(int i=0;i<MaydayRules.Islands.Length;i++)BuildIsland(environment.transform,i);
            MaydayArchipelagoGeometry.BuildAllIslets(environment.transform);
            var aircraft=MaydayModels.Aircraft(root.transform);session.aircraft=aircraft.AddComponent<AircraftController>();
            session.aircraft.smokeShader=Shader.Find("Mayday/Smoke");
            var p=aircraft.transform;
            for(int i=0;i<2;i++)
            {
                MaydayModels.Item(p,"tool-"+i,ItemKind.Tool,1,new(-.7f+i*.48f,.3f,-5.45f));
                MaydayModels.Item(p,"extinguisher-"+i,ItemKind.Extinguisher,100,AircraftController.ExtinguisherHome(i));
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
        public static void BuildIsland(Transform parent,int index)
        {
            var d=MaydayRules.Islands[index];var island=MaydayModels.Root(d.id+" • "+d.title,parent,d.center);var p=island.transform;
            MaydayArchipelagoGeometry.BuildMain(p,index);
            if(MaydayArchipelago.HasRunway(index))BuildAbandonedRunway(p,index);
            Vector3 supply=MaydayArchipelago.MainSupplyAnchor(index);
            var kinds=new[]{ItemKind.Metal,ItemKind.Metal,ItemKind.Electronics,ItemKind.Sealant,ItemKind.Fuel,ItemKind.Fuel,ItemKind.Fuel,ItemKind.Ration,ItemKind.Water,ItemKind.FlareGun};
            for(int j=0;j<kinds.Length;j++)
            {
                float amount=kinds[j]==ItemKind.Fuel?20:kinds[j]==ItemKind.FlareGun?8:kinds[j]<=ItemKind.Sealant?4:1;
                Vector3 position=j>=6?p.InverseTransformPoint(MaydayArchipelago.SupplyPosition(index,j)):
                    supply+new Vector3((j%3-1)*1.65f,.08f,(j/3)*2);
                var item=MaydayModels.Item(p,d.id+"-supply-"+j,kinds[j],amount,position);
                if(j>=6)item.transform.rotation=Quaternion.Euler(0,MaydayArchipelago.SupplyShore(index,j==6||j==9).rotation,0);
            }
            // Loose salvage around an abandoned camp; stable IDs retain inventory semantics.
            for(int j=0;j<3;j++)MaydayModels.Box("Washed-up broken crate",p,supply+new Vector3(3+j*.85f,.25f,3),new(.7f,.5f,.9f),MaydayModels.Wood,true,new(0,13+j*29,0));
            var service=supply+new Vector3(-4,0,1);
            var log=supply+new Vector3(3,0,-3);
            MaydayModels.Station(p,d.id+"-service","남겨진 정비 상자 · 소화기 충전",StationKind.Service,index,service+Vector3.up,new(2,2,1));
            MaydayModels.Box("Abandoned service chest",p,service+Vector3.up*.5f,new(1.8f,1,.8f),MaydayModels.Red);
            MaydayModels.Station(p,d.id+"-save","남겨진 항해 기록 · 체크포인트",StationKind.Checkpoint,index,log+Vector3.up,new(1.2f,1.8f,1));
            MaydayModels.Box("Weathered log case",p,log+Vector3.up*.45f,new(.8f,.9f,.5f),MaydayModels.Wood);
            if(index==0)
            {
                MaydayModels.Box("Tutorial work table",p,new(-10,12.35f,-103),new(4,.7f,1.1f),MaydayModels.Wood);
                MaydayModels.Item(p,"tutorial-metal",ItemKind.Metal,4,new(-11,12.72f,-103));
                MaydayModels.Item(p,"tutorial-fuel",ItemKind.Fuel,20,new(-9,12.72f,-103));
                MaydayModels.Label(p,"01  SUPPLIES",new(-10,14,-102.8f),.45f,MaydayModels.Teal.color);
            }
        }
        static void BuildAbandonedRunway(Transform p,int index)
        {
            var g=MaydayModels.Root("Abandoned runway 36 / 18",p).transform;
            var road=MaydayModels.Mat("Weathered runway asphalt",new(.28f,.30f,.26f));
            var faded=MaydayModels.Mat("Faded airfield markings",new(.64f,.62f,.48f));
            MaydayModels.Box("Runway 36 / 18",g,new(0,12.1f,0),new(24,.2f,380),road);
            void Paint(string name,Vector3 position,Vector3 size,Material material,Vector3 rotation=default)
            {
                var mark=MaydayModels.Box(name,g,position,size,material,false,rotation);
                mark.GetComponent<Renderer>().shadowCastingMode=ShadowCastingMode.Off;
            }
            // Continuous collision surface; weathering and cracks are visual only.
            for(int j=-8;j<=8;j++)
            {
                if((j+index)%5!=0)Paint("Faded centre dash",new(0,12.203f,j*20),new(.48f,.002f,6+(j+9)%3),faded);
                Paint("Pavement crack",new((j%3)*3,12.207f,j*21+5),new(7,.002f,.12f),MaydayModels.Dark,new(0,13+(j%4)*12,0));
            }
            for(int side=-1;side<=1;side+=2)
            {
                for(int j=-8;j<=8;j+=2)Paint("Worn runway edge",new(side*10.8f,12.203f,j*20),new(.2f,.002f,22),faded);
                for(int j=0;j<4;j++)foreach(int end in new[]{-1,1})
                    Paint("Weathered threshold",new(side*(2+j*2.1f),12.203f,end*170),new(1,.002f,9),faded);
            }
            MaydayModels.Box("Old apron",g,new(-36,12.05f,-107),new(50,.1f,65),road);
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
