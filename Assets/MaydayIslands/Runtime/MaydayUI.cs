using System;
using System.Linq;
using UnityEngine;

namespace Mayday
{
    public class MaydayUI : MonoBehaviour
    {
        MaydaySession s;Font font;
        GUIStyle label,title,small,button;
        readonly Color ink=new(.035f,.095f,.115f,.94f),cream=new(.95f,.93f,.85f),muted=new(.61f,.73f,.73f),orange=new(1,.52f,.23f),green=new(.42f,.82f,.64f);
        string address="127.0.0.1";
        bool settings;
        public MaydayCraftingUI CraftingUI {get;} = new();
        void Start(){s=GetComponent<MaydaySession>();font=Font.CreateDynamicFontFromOSFont(new[]{"Malgun Gothic","Segoe UI"},20);}
        void Init()
        {
            if(label!=null)return;
            label=new GUIStyle(GUI.skin.label){font=font,fontSize=21,wordWrap=true,richText=false};label.normal.textColor=cream;
            small=new GUIStyle(label){fontSize=16};small.normal.textColor=muted;
            title=new GUIStyle(label){fontSize=70,fontStyle=FontStyle.Bold,wordWrap=false};
            button=new GUIStyle(GUI.skin.button){font=font,fontSize=20,alignment=TextAnchor.MiddleLeft,padding=new RectOffset(22,18,10,10)};
            button.normal.background=Texture2D.whiteTexture;button.normal.textColor=cream;
            button.hover.background=Texture2D.whiteTexture;button.hover.textColor=Color.white;
            button.active.background=Texture2D.whiteTexture;button.active.textColor=Color.white;
        }
        void OnGUI()
        {
            if(!s||s.LocalActor==null)return;Init();
            float scale=Mathf.Min(Screen.width/1920f,Screen.height/1080f);float ox=(Screen.width-1920*scale)/2,oy=(Screen.height-1080*scale)/2;
            GUI.matrix=Matrix4x4.TRS(new(ox,oy,0),Quaternion.identity,Vector3.one*scale);
            // Help can cover the title/pause menu without starting or resuming a game.
            if(s.HelpOpen)Help();
            else if(s.MenuOpen||!s.Started)Menu();
            else if(s.CraftingOpen)CraftingUI.Draw(s,font);
            else if(s.MapOpen)Map();
            else Hud();
            if(s.State.aircraft.failed)Result();
        }
        void Rect(float x,float y,float w,float h,Color color){GUI.color=color;GUI.DrawTexture(new Rect(x,y,w,h),Texture2D.whiteTexture);GUI.color=Color.white;}
        void Text(float x,float y,float w,float h,string text,int size=21,Color? color=null,bool bold=false)
        {var style=new GUIStyle(label){fontSize=size,fontStyle=bold?FontStyle.Bold:FontStyle.Normal};style.normal.textColor=color??cream;GUI.Label(new Rect(x,y,w,h),text,style);}
        bool Button(float x,float y,float w,float h,string text,bool primary=false)
        {GUI.backgroundColor=primary?new Color(.82f,.33f,.14f):new Color(.10f,.21f,.23f);bool result=GUI.Button(new Rect(x,y,w,h),text,button);GUI.backgroundColor=Color.white;return result;}
        void Menu()
        {
            Rect(0,0,690,1080,ink);Rect(76,89,52,5,orange);
            Text(76,118,560,34,"A SHARED JOURNEY THROUGH THE ISLANDS",16,muted);
            Text(70,167,610,112,"MAYDAY",74,cream,true);
            Text(70,267,610,112,"ISLANDS",74,cream,true);
            Text(78,390,550,78,"어디로 날아갈지는 우리가 정합니다.\n고장과 비상착수를 넘어, 다시 하늘로.",25);
            if(settings)
            {
                Text(78,500,510,40,"시야각  "+s.player.FieldOfView.ToString("0"));s.player.FieldOfView=GUI.HorizontalSlider(new Rect(80,552,480,24),s.player.FieldOfView,60,100);
                Text(78,590,510,40,"마우스 감도  "+s.player.Sensitivity.ToString("F2"));s.player.Sensitivity=GUI.HorizontalSlider(new Rect(80,638,480,24),s.player.Sensitivity,.035f,.22f);
                if(Button(78,696,520,56,s.player.FollowRoll?"기체 기울기 시점 추종: 켜짐":"기체 기울기 시점 추종: 꺼짐"))s.player.FollowRoll=!s.player.FollowRoll;
                if(Button(78,776,520,56,"← 돌아가기"))settings=false;
            }
            else
            {
                if(Button(78,500,520,64,s.Started?"계속하기   →":"1인 자유 비행 시작   →",true)){if(!s.Started)s.BeginSolo();else s.MenuOpen=false;}
                if(Button(78,580,253,56,"LAN 방 만들기"))s.Network.Host();
                if(Button(345,580,253,56,"저장 이어하기"))s.LoadCheckpoint();
                Text(78,652,180,26,"호스트 IPv4 주소",16,muted);
                var field=new GUIStyle(GUI.skin.textField){font=font,fontSize=21,padding=new RectOffset(12,8,10,8)};
                address=GUI.TextField(new Rect(78,688,330,48),address,64,field);
                if(Button(422,686,176,52,"LAN 참가"))s.Network.Join(address.Trim());
                if(Button(78,766,253,54,"조작 안내"))s.HelpOpen=true;
                if(Button(345,766,253,54,"화면 설정"))settings=true;
                Text(78,847,530,55,s.Network.Status,17,muted);
            }
            Text(78,969,520,70,"개발 시험판 0.1  ·  9개 섬 / 원본 로우폴리 모델\n추가 섬·전투·생존 및 연료 소비는 조정 가능한 시험안",15,muted);
            Text(1478,965,365,70,"MD—09  WAYFARER\nSUNRISE AIRFIELD / I01",17,cream);
        }
        void Hud()
        {
            var a=s.State.aircraft;var actor=s.LocalActor;bool pilot=a.pilot==actor.id,repairing=s.IsRepairing(actor);
            Rect(38,34,355,81,ink);Rect(38,34,4,81,orange);
            Text(57,43,320,34,"MAYDAY / "+(a.airborne?"자유 비행":a.afloat?"해상 착수":MaydayRules.Islands[a.island].title),23,cream,true);
            Text(57,80,318,25,(s.Solo?"1인 비행":"CREW "+s.State.actors.Count+" / 4")+"   ·   "+(a.airborne?"IN FLIGHT":a.afloat?"ON THE WATER":"ON THE GROUND"),15,muted);
            Rect(38,137,355,126,ink);
            Text(57,149,320,29,"참고 지점 / "+MaydayRules.Islands[a.destination].title,19,green,true);
            float distance=Vector3.Distance(a.position,MaydayRules.Islands[a.destination].center);
            Text(57,183,320,31,(distance/1000).ToString("F1")+" km    ·    탱크 "+a.fuel.ToString("F1")+" / 120 L",21);
            Text(57,225,320,26,"TAB 제작     M 지도     F1 도움말",15,muted);
            Rect(38,283,355,193,ink);Text(57,296,320,28,a.airborne?"비행 안내":a.afloat?"해상 정비":"지금 할 일",18,orange,true);
            Text(57,333,316,131,Tutorial(),19);
            float heading=a.pilot==actor.id?a.heading:actor.yaw+(actor.cabin?a.heading:0);
            Rect(727,35,466,53,ink);Text(748,45,425,32,"N    ·    NE    ·    E    ·    SE    ·    S",19,muted);
            Text(912,91,160,32,Mathf.Repeat(heading,360).ToString("000")+"°",20,cream,true);
            for(int i=0;i<5;i++)
            {
                float y=790+i*39;Rect(38,y,310,32,ink);Text(51,y+2,73,27,MaydayRules.Systems[i],16);
                Rect(128,y+12,142,7,new(.16f,.24f,.25f));Rect(128,y+12,142*a.health[i]/100,7,a.health[i]<40?orange:green);
                Text(281,y+1,57,29,a.health[i].ToString("0")+(a.isolated[i]?" ×":(i==0&&a.engineFault)||(i==2&&a.electricalFault)?" !":""),16);
            }
            Bar(1540,880,"체력",actor.health,green);Bar(1540,917,"허기",actor.hunger,orange);Bar(1540,954,"갈증",actor.thirst,new(.37f,.75f,.9f));
            if(pilot)
            {
                Rect(1508,34,374,379,ink);Text(1530,51,330,29,"FLIGHT INSTRUMENTS",18,muted,true);
                Text(1528,93,190,68,a.speed.ToString("00.0"),52,cream,true);Text(1730,113,100,32,"m/s",20,muted);
                Text(1530,174,325,32,"해발 고도   "+Mathf.Max(0,a.position.y-MaydayRules.SeaLevel).ToString("0")+" m",23);
                Text(1530,215,325,32,"출력   "+(a.throttle*100).ToString("0")+"%     온도 "+a.temperature.ToString("0")+"°",21,a.temperature>70?orange:cream);
                Text(1530,252,325,30,"수직   "+s.aircraft.VerticalSpeed.ToString("+0.0;-0.0;0.0")+" m/s",21);
                bool leaking=a.leak&&!a.isolated[1];
                Text(1530,287,325,30,"연료   "+(s.aircraft.CurrentFuelLitersPerSecond*60).ToString("F1")+" L/min"+(leaking?" · 누출":""),20,leaking?orange:cream);
                Text(1530,335,325,64,a.countdown>=0?"출항 점검 · 시동까지 "+Mathf.CeilToInt(a.countdown):a.speed<14&&a.airborne?"저속 경고 · 기수를 낮춰 속도 확보":!a.ignition?"SHIFT · 점검·자동시동 / 가속":a.afloat?"SHIFT 가속 · SPACE 브레이크\n20 m/s 이상에서 S로 이수":"SPACE 유지 · 감속\nW 하강·가속 / S 상승·감속",18,a.speed<14&&a.airborne?orange:muted);
                if(!a.departed){Rect(527,732,866,101,ink);Text(548,745,824,77,s.DepartureProblems().Length==0?"출항 준비 완료 · SHIFT를 누르면 점검 후 자동 시동합니다. 계속 누르면 가속합니다.":s.DepartureProblems(),19,orange);}
                if(a.airborne&&a.position.y<45){Rect(688,660,544,69,ink);Text(711,673,505,55,"SPACE 감속 · 12–24 m/s · 날개 수평\nCTRL 출력 감소 · 하강률 3 m/s 이하 권장",18,orange);}
            }
            bool faultWarning=a.incidentWarning>0&&a.incidentSystem>=0&&a.incidentSystem<MaydayRules.Systems.Length;
            bool powerless=a.airborne&&(!a.ignition||a.fuel<=0||a.engineFault||a.health[0]<=0||a.health[1]<=0||a.isolated[0]||a.isolated[1]);
            if(a.fire>0||faultWarning||a.engineFault||a.leak||powerless||a.temperature>70||s.State.weatherWarning>0||s.State.weather!=WeatherKind.Clear)
            {
                Rect(672,143,576,61,new(.50f,.20f,.10f,.94f));
                string warning=a.fire>0?"엔진 화재 · 후방 소화기를 사용하세요":faultWarning?MaydayRules.Systems[a.incidentSystem]+" 이상 · "+Mathf.CeilToInt(a.incidentWarning)+"초 · 출력 감소 / 착수 대비":powerless?"추력 상실 · 속도를 유지하며 비상착수 준비":a.engineFault?"엔진 고장 · 엔진 부위에서 키트로 수리":a.leak?"연료 누출 · 공급 차단 / 연료 부위 수리":s.State.weatherWarning>0?"기상 예고 · "+Mathf.CeilToInt(s.State.weatherWarning)+"초":a.temperature>70?"엔진 과열 · 출력을 낮추세요":"기상 구역 / "+s.State.weather;
                Text(698,156,540,40,warning,20);
            }
            if(!repairing&&!string.IsNullOrEmpty(s.player.TargetText))
            {Rect(487,882,946,57,ink);Text(510,895,910,41,s.player.TargetText,20);}
            if(!repairing&&s.player.TargetStation&&s.player.TargetStation.kind==StationKind.Repair)
            {
                float progress=s.RepairProgress(s.player.TargetStation.index);if(progress>0){Rect(710,849,500,9,ink);Rect(710,849,500*progress,9,green);}
            }
            var held=s.Item(actor.held);
            if(held!=null&&!repairing){Rect(662,956,596,43,ink);Text(682,963,560,33,"손  /  "+MaydayRules.Items[held.kind]+"  "+held.amount.ToString("0.#")+"    G 내려놓기",18);}
            if(repairing)RepairHud();else if(!pilot&&!actor.down)RepairGuide();
            Rect(0,1024,1920,56,ink);Text(39,1037,1650,31,repairing?"수리 중 · 부위에 시점 맞춤   이동/물품 사용 대기   V 지상 시점   R 수리 취소   TAB 가방 / 정비   M 지도   ESC 메뉴":pilot?"SHIFT 시동·가속   CTRL 출력 감소   SPACE 감속   W/S 기수   A/D 선회   F 좌석 이탈   V 시점   TAB 제작   M 지도":"WASD 이동   마우스 시점   SHIFT 달리기   SPACE 점프   V 지상 시점   E 사용/수집/수리   G 내려놓기   TAB 제작   M 지도   ESC 메뉴",17,muted);
            Text(1718,1037,160,31,"TEST  /  0.1",15,muted);
            if(Time.unscaledTime<s.NoticeUntil){Rect(501,215,918,64,ink);Text(524,229,873,43,s.Notice,20);}
            if(!pilot&&!repairing){Rect(957,537,6,6,cream);}
            if(actor.down){Rect(611,430,698,180,ink);Text(648,462,630,70,"행동 불능 · 동료의 구조를 기다리세요",28,orange,true);}
        }
        void RepairHud()
        {
            int system=s.LocalActor.repairingSystem;
            float progress=Mathf.Clamp01(s.RepairProgress(system));
            int remaining=Mathf.CeilToInt((1-progress)*MaydaySession.KitRepairDuration(system));
            Rect(610,300,700,170,ink);Rect(610,300,4,170,orange);
            var site=s.RepairSites.Find(x=>x.id==s.LocalActor.repairSite);
            Text(635,313,468,36,(site!=null?site.title:MaydayRules.Systems[system])+" 수리 중",22,cream,true);
            Text(1121,316,166,32,"남은 "+remaining+"초",21,green);
            Rect(637,364,644,10,new(.16f,.24f,.25f));Rect(637,364,644*progress,10,green);
            Text(635,386,644,31,"진행 "+Mathf.RoundToInt(progress*100)+"%   ·   완료 시 키트 1개 사용",18,muted);
            Text(635,429,644,29,"R 수리 취소 · 키트 유지       TAB 가방 / 정비",18,cream);
        }
        void RepairGuide()
        {
            int system=s.RepairSelection;
            if(system<0||system>=5||!s.TryFindRepairSite(s.LocalActor,system,out var site,false))return;
            bool reachable=s.TryFindRepairSite(s.LocalActor,system,out var reachedSite);
            if(reachable)site=reachedSite;
            Vector3 point=s.RepairSiteWorld(site);
            float distance=Vector3.Distance(s.ActorWorld(s.LocalActor),point);
            string destination=site.title+"  ·  "+distance.ToString("F1")+" m";
            string issue=reachable?s.RepairIssue(system):"";
            string guidance=reachable?(string.IsNullOrEmpty(issue)?"손상된 부위를 바라보고 E · 키트로 수리":issue):s.RepairLocationHint(system);
            // Keep guidance on the HUD; damage is visible on the aircraft itself.
            Rect(580,751,760,102,ink);
            Text(601,760,718,29,"기체 점검 / "+destination,18,cream,true);
            Text(601,796,718,49,guidance,17,muted);
        }
        void Bar(float x,float y,string name,float value,Color color)
        {Rect(x,y,342,30,ink);Text(x+13,y+1,62,27,name,16);Rect(x+80,y+12,198,6,new(.18f,.27f,.27f));Rect(x+80,y+12,198*value/100,6,color);Text(x+291,y+1,50,27,value.ToString("0"),16);}
        string Tutorial()
        {
            var a=s.State.aircraft;
            if(s.IsRepairing(s.LocalActor))return "망치질은 자동으로 이어집니다. TAB으로 가방을 열어도 계속 수리합니다. R로 중단합니다.";
            if(a.afloat)
            {
                if(!s.IsParked)return "SPACE를 눌러 완전히 멈춘 뒤 해상 정비하세요. 재출발은 SHIFT로 시동·가속하고 20 m/s부터 S로 상승합니다.";
                if(!s.LocalActor.cabin)return "TAB에서 키트를 만들고 기체의 균열과 파손을 살펴 수리하세요. 출발 전 탑승하고 공급을 재개하세요.";
                return "조종석에서 F로 일어나 출입문에서 E로 나갑니다. 수리 후 SHIFT로 시동·가속하고 20 m/s부터 S로 다시 이륙하세요.";
            }
            if(a.airborne)
            {
                if(a.incidentWarning>0)return "출력 60% 이하로 낮추고 악천후를 벗어나세요. 부품 상태가 좋으면 고장을 피할 수 있습니다. 안전한 착수 지점도 확인하세요.";
                if(a.fire>0||a.engineFault||a.leak||a.fuel<3||a.health[0]<25)return "가까운 활주로나 바다에 비상착륙할 수 있습니다. 속도가 높으면 SPACE로 감속하고 날개를 수평으로 맞춰 부드럽게 착수하세요.";
                return "정해진 도착 순서는 없습니다. M 지도에서 참고 지점을 고르거나 원하는 방향으로 비행하세요. 고장과 연료 상태를 살피세요.";
            }
            if(a.pilot==s.LocalActor.id)
            {
                if(a.departed)return "SHIFT로 시동·가속하고 18 m/s부터 S로 상승하세요. SPACE를 누르는 동안 감속합니다. 높은 출력은 연료 소모를 늘립니다.";
                if(s.DepartureProblems().Length==0)return "SHIFT를 누르면 점검 후 자동 시동합니다. 계속 눌러 가속하고 18 m/s부터 S로 상승하세요. SPACE는 감속입니다.";
            }
            if(a.health[0]<40)
            {
                if(s.RepairKitCount(0)>0)return "기체 밖 엔진 옆 발판에 올라 균열과 파손을 살펴보세요. 손상된 엔진 부위를 바라보고 E로 수리합니다.";
                if(s.CraftingAmount(0)>=2)return "TAB으로 엔진 수리 키트를 만드세요. 기체 정비 탭에서 부위 안내를 확인하고 손상된 엔진을 살펴보세요.";
                return "금속 상자를 E로 수집하세요. TAB 제작대에서 금속 2개로 엔진 수리 키트를 만드세요.";
            }
            if(a.fuel<5)return "TAB → 기체 정비에서 엔진 공급 차단. 연료통을 들고 오른쪽 주입구에서 E를 유지하세요. 지도에서 예상 소모량을 참고하세요.";
            if(!s.LocalActor.cabin)return "연료와 정비가 준비되었습니다. 기내에 탑승하여 남은 화물을 슬롯에 적재하세요.";
            return "TAB에서 공급 재개 후 조종석에서 E. SHIFT로 자동 시동·가속하고 18 m/s부터 S로 상승하세요. SPACE는 감속입니다.";
        }
        void Map()
        {
            Rect(142,74,1636,928,ink);Text(186,107,1150,57,"자유 비행 지도  /  ISLAND LOG",38,cream,true);
            Text(188,176,1240,32,"작은 섬은 주변 바다에 착수한 뒤 해안으로 접근하세요. 섬 방문 순서는 자유입니다.",18,muted);
            if(Button(1523,106,211,51,"M 닫기"))s.MapOpen=false;
            var plane=s.State.aircraft;
            float minX=plane.position.x-100,maxX=plane.position.x+100;
            float minZ=plane.position.z-100,maxZ=plane.position.z+100;
            void Include(Vector3 center,float xRadius,float zRadius)
            {
                minX=Mathf.Min(minX,center.x-xRadius);maxX=Mathf.Max(maxX,center.x+xRadius);
                minZ=Mathf.Min(minZ,center.z-zRadius);maxZ=Mathf.Max(maxZ,center.z+zRadius);
            }
            for(int i=0;i<MaydayRules.Islands.Length;i++)
            {
                var shore=MaydayArchipelago.MainShore(i);
                Include(MaydayRules.Islands[i].center,shore.x,shore.y);
            }
            foreach(var islet in MaydayArchipelago.Islets)Include(islet.center,islet.radius,islet.radius);
            // The bounds include every shore; leave extra chart space for the nine airfield labels.
            float mapScale=Mathf.Min(880/(maxX-minX),555/(maxZ-minZ));
            float left=230+(880-(maxX-minX)*mapScale)*.5f;
            float bottom=867-(555-(maxZ-minZ)*mapScale)*.5f;
            Vector2 MapPoint(Vector3 c)=>new(left+(c.x-minX)*mapScale,bottom-(c.z-minZ)*mapScale);
            Color HabitatColor(IsletHabitat habitat)=>habitat switch
            {
                IsletHabitat.Grove=>new(.42f,.76f,.49f),
                IsletHabitat.Stone=>new(.63f,.72f,.81f),
                IsletHabitat.Driftwood=>new(.78f,.60f,.39f),
                _=>new(.98f,.81f,.46f)
            };
            int passageCount=MaydayArchipelago.Islets.Count(x=>x.passage);
            Rect(214,237,14,14,muted);Text(239,228,170,35,"활주로섬 "+Enumerable.Range(0,MaydayRules.Islands.Length).Count(MaydayArchipelago.HasRunway),19,cream);
            Rect(433,241,6,6,green);Text(452,228,165,35,"작은섬 "+(MaydayArchipelago.Islets.Length-passageCount),19,cream);
            Rect(634,238,11,11,new(.98f,.81f,.46f));Rect(637,241,5,5,ink);
            Text(659,228,220,35,"길목 작은섬 "+passageCount,19,cream);
            Text(214,266,1045,31,"작은 점에 마우스를 올려 섬 이름과 해안 정보를 확인하세요. 흰 점은 내 비행기입니다.",16,muted);
            const string isletTooltip="mayday-islet:";
            foreach(var islet in MaydayArchipelago.Islets)
            {
                var p=MapPoint(islet.center);Color c=HabitatColor(islet.habitat);
                float dot=islet.passage?9:6;
                Rect(p.x-dot*.5f,p.y-dot*.5f,dot,dot,c);
                if(islet.passage)Rect(p.x-1.5f,p.y-1.5f,3,3,ink);
                // IMGUI handles this hit area in the same scaled coordinates as the chart.
                GUI.Label(new Rect(p.x-7,p.y-7,14,14),new GUIContent("",isletTooltip+islet.id),GUIStyle.none);
            }
            for(int i=0;i<MaydayRules.Islands.Length;i++)
            {
                var d=MaydayRules.Islands[i];var p=MapPoint(d.center);Color c=i==s.State.aircraft.destination?orange:s.State.visited.Contains(i)?green:muted;
                Rect(p.x-7,p.y-7,14,14,c);Text(p.x+13,p.y-12,156,35,d.id+" "+d.title+(MaydayArchipelago.HasRunway(i)?" ▰":""),17,c,true);
            }
            var aircraft=MapPoint(s.State.aircraft.position);Rect(aircraft.x-5,aircraft.y-5,10,10,Color.white);
            Text(212,890,1060,29,(plane.afloat?"해상 착수 중":plane.airborne?"비행 중":"지상 정차 / 활주")+"   ·   위치 X "+plane.position.x.ToString("0")+" m  /  Z "+plane.position.z.ToString("0")+" m",17,muted);
            Rect(1300,234,432,683,new(.07f,.15f,.17f));Text(1325,251,380,36,"큰 섬 · 참고 지점 선택",23,cream,true);
            for(int dest=0;dest<MaydayRules.Islands.Length;dest++)
            {
                float y=301+dest*53;
                if(Button(1325,y,380,45,MaydayRules.Islands[dest].id+"  "+MaydayRules.Islands[dest].title+(MaydayArchipelago.HasRunway(dest)?" · 활주로":" · 해안"),dest==plane.destination))s.Submit(new PlayerCommand{action="route",value=dest});
            }
            var hovered=MaydayArchipelago.Islets.FirstOrDefault(x=>GUI.tooltip==isletTooltip+x.id);
            if(hovered!=null)
            {
                float distance=Vector2.Distance(new(plane.position.x,plane.position.z),new(hovered.center.x,hovered.center.z));
                Text(1325,784,375,32,hovered.title,21,HabitatColor(hovered.habitat),true);
                Text(1325,821,375,30,MaydayArchipelago.HabitatName(hovered.habitat)+"  ·  "+(distance/1000).ToString("F1")+" km",17,cream);
                Text(1325,856,375,54,"활주로가 없는 작은 섬입니다. 잔잔한 바다에 정차하고 해안으로 이동하세요.",16,muted);
            }
            else
            {
                float cost=s.aircraft.EstimateFuel(plane.destination);
                Text(1325,792,375,35,"선택 지점까지 예상 연료 "+cost.ToString("F1")+" L",18,green);
                Text(1325,834,375,68,"주황은 선택한 섬, 녹색은 방문한 섬입니다. 활주로는 I01·I06·I09에 있습니다. 나머지는 착수 후 해안으로 이동하세요.",17,muted);
            }
            Text(190,941,1080,37,"기체 상태와 자원은 유지됩니다. 온라인에서는 지도를 열어도 세계가 진행됩니다.",17,muted);
        }
        void Help()
        {
            Rect(246,105,1428,870,ink);Text(292,145,1260,65,"비행 전 브리핑",45,cream,true);
            Text(292,239,592,400,"지상 / 객실\n\nWASD 이동 · 마우스 시점\nSHIFT 달리기 · SPACE 점프 · V 지상 시점\nE 수집 / 탑승 / 부위 수리 · G 내려놓기\nTAB 제작대 / 가방 / 손상 부위 안내\nR 수리 취소 · 완료 전에는 키트 유지\n왼쪽 클릭 유지: 소화기\n왼쪽 클릭: 식량 / 식수 / 신호탄\nH 유지: 가까운 동료 구조",23);
            Text(979,239,590,400,"비행 / 공통\n\nSHIFT 점검·자동시동 / 유지하면 가속\nSPACE 유지: 감속·브레이크\nCTRL 출력 감소\nW 하강·가속 · S 상승·감속\nA / D 왼쪽 / 오른쪽으로 선회\nF 조종석 이탈 · V 시점 전환\nM 자유 비행 지도 · T 준비 · F5 저장\n연료 소비: 출력·고도·상승/하강 반영",23);
            Text(292,672,1280,176,"자유 비행: M에서 고른 섬은 참고 지점입니다. 정해진 순서나 최종 목적지 없이 원하는 방향으로 비행하세요.\n착륙·착수: SPACE로 감속하고 CTRL로 출력을 조절하세요. 12–24 m/s, 하강률 3 m/s 이하, 날개 수평을 권장합니다.\n해상 정비: SPACE로 완전히 멈춘 뒤 출입문에서 E로 나가 TAB 키트로 실제 부위를 수리합니다. R로 수리를 취소합니다.\n재출발: 탑승·공급 재개 → SHIFT 점검·자동시동·가속 → S 상승. 지상 18 m/s, 수상 20 m/s부터 이륙할 수 있습니다.",20,muted);
            if(Button(292,867,1260,61,"이해했습니다   →",true))s.HelpOpen=false;
        }
        void Result()
        {
            Cursor.lockState=CursorLockMode.None;Cursor.visible=true;
            Rect(470,273,980,543,ink);
            Text(515,316,900,65,"다시, 하늘로",48,orange,true);
            Text(519,411,884,83,s.LastError,25);
            Text(519,527,888,102,"방문한 섬 "+s.State.visited.Count+"   ·   수리 "+s.State.repairs+"   ·   운반 "+s.State.deliveries+"   ·   소화 "+s.State.extinguished+"\n비행 기록 "+TimeSpan.FromSeconds(s.State.elapsed).ToString(@"hh\:mm\:ss"),23,muted);
            if(Button(519,683,530,66,"마지막 안전 체크포인트 불러오기",true))s.LoadCheckpoint();
            if(Button(1066,683,333,66,"새 여정 시작"))s.NewJourney();
        }
    }
}
