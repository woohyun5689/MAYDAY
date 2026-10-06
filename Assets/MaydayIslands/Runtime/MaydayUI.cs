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
            if(s.MenuOpen||!s.Started)Menu();
            else if(s.MapOpen)Map();
            else if(s.HelpOpen)Help();
            else Hud();
            if(s.State.aircraft.failed||s.State.aircraft.won)Result();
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
            Text(78,390,550,78,"섬에서 모으고, 하늘에서 고치며.\n우리의 비행기를 다음 섬까지.",25);
            if(settings)
            {
                Text(78,500,510,40,"시야각  "+s.player.FieldOfView.ToString("0"));s.player.FieldOfView=GUI.HorizontalSlider(new Rect(80,552,480,24),s.player.FieldOfView,60,100);
                Text(78,590,510,40,"마우스 감도  "+s.player.Sensitivity.ToString("F2"));s.player.Sensitivity=GUI.HorizontalSlider(new Rect(80,638,480,24),s.player.Sensitivity,.035f,.22f);
                if(Button(78,696,520,56,s.player.FollowRoll?"기체 기울기 시점 추종: 켜짐":"기체 기울기 시점 추종: 꺼짐"))s.player.FollowRoll=!s.player.FollowRoll;
                if(Button(78,776,520,56,"← 돌아가기"))settings=false;
            }
            else
            {
                if(Button(78,500,520,64,s.Started?"계속하기   →":"1인 시험 비행 시작   →",true)){if(!s.Started)s.BeginSolo();else s.MenuOpen=false;}
                if(Button(78,580,253,56,"LAN 방 만들기"))s.Network.Host();
                if(Button(345,580,253,56,"저장 이어하기"))s.LoadCheckpoint();
                Text(78,652,180,26,"호스트 IPv4 주소",16,muted);
                var field=new GUIStyle(GUI.skin.textField){font=font,fontSize=21,padding=new RectOffset(12,8,10,8)};
                address=GUI.TextField(new Rect(78,688,330,48),address,64,field);
                if(Button(422,686,176,52,"LAN 참가"))s.Network.Join(address.Trim());
                if(Button(78,766,253,54,"조작 안내")){s.HelpOpen=true;s.MenuOpen=false;if(!s.Started)s.Started=true;}
                if(Button(345,766,253,54,"화면 설정"))settings=true;
                Text(78,847,530,55,s.Network.Status,17,muted);
            }
            Text(78,969,520,70,"개발 시험판 0.1  ·  9개 섬 / 원본 로우폴리 모델\n추가 섬·전투·생존 및 연료 소비는 조정 가능한 시험안",15,muted);
            Text(1478,965,365,70,"MD—09  WAYFARER\nSUNRISE AIRFIELD / I01",17,cream);
        }
        void Hud()
        {
            var a=s.State.aircraft;var actor=s.LocalActor;bool pilot=a.pilot==actor.id;
            Rect(38,34,355,81,ink);Rect(38,34,4,81,orange);
            Text(57,43,320,34,"MAYDAY / "+MaydayRules.Islands[a.island].title,23,cream,true);
            Text(57,80,318,25,(s.Solo?"1인 시험":"CREW "+s.State.actors.Count+" / 4")+"   ·   "+(a.airborne?"IN FLIGHT":"ON THE GROUND"),15,muted);
            Rect(38,137,355,126,ink);
            Text(57,149,320,29,"NEXT  /  "+MaydayRules.Islands[a.destination].title,19,green,true);
            float distance=Vector3.Distance(a.position,MaydayRules.Islands[a.destination].center);
            Text(57,183,320,31,(distance/1000).ToString("F1")+" km    ·    탱크 "+a.fuel.ToString("F1")+" / 120 L",21);
            Text(57,225,320,26,"TAB 항로 지도     F1 조작 안내",15,muted);
            if(!pilot)
            {
                Rect(38,283,355,160,ink);Text(57,296,320,28,"지금 할 일",18,orange,true);
                Text(57,333,316,105,Tutorial(),19);
            }
            float heading=a.pilot==actor.id?a.heading:actor.yaw+(actor.cabin?a.heading:0);
            Rect(727,35,466,53,ink);Text(748,45,425,32,"N    ·    NE    ·    E    ·    SE    ·    S",19,muted);
            Text(912,91,160,32,Mathf.Repeat(heading,360).ToString("000")+"°",20,cream,true);
            for(int i=0;i<5;i++)
            {
                float y=790+i*39;Rect(38,y,310,32,ink);Text(51,y+2,73,27,MaydayRules.Systems[i],16);
                Rect(128,y+12,142,7,new(.16f,.24f,.25f));Rect(128,y+12,142*a.health[i]/100,7,a.health[i]<40?orange:green);
                Text(281,y+1,57,29,a.health[i].ToString("0")+(a.isolated[i]?" ×":""),16);
            }
            Bar(1540,880,"체력",actor.health,green);Bar(1540,917,"허기",actor.hunger,orange);Bar(1540,954,"갈증",actor.thirst,new(.37f,.75f,.9f));
            if(pilot)
            {
                Rect(1508,34,374,309,ink);Text(1530,51,330,29,"FLIGHT INSTRUMENTS",18,muted,true);
                Text(1528,93,190,68,a.speed.ToString("00.0"),52,cream,true);Text(1730,113,100,32,"m/s",20,muted);
                Text(1530,174,325,32,"고도   "+Mathf.Max(0,a.position.y-12).ToString("0")+" m",23);
                Text(1530,215,325,32,"출력   "+(a.throttle*100).ToString("0")+"%     온도 "+a.temperature.ToString("0")+"°",21,a.temperature>70?orange:cream);
                Text(1530,264,325,58,a.countdown>=0?"시동까지 "+Mathf.CeilToInt(a.countdown):!a.departed?"SPACE · 출항 점검 / 시동":a.speed<14&&a.airborne?"저속 경고 · 출력을 높이세요":"W 하강 / S 상승 · A/D 선회",18,a.speed<14&&a.airborne?orange:muted);
                if(!a.departed){Rect(527,732,866,101,ink);Text(548,745,824,77,s.DepartureProblems().Length==0?"출항 준비 완료 · SPACE로 시동 후 SHIFT를 눌러 가속하세요.":s.DepartureProblems(),19,orange);}
                if(a.arrival>=0){Rect(688,660,544,69,ink);Text(711,673,505,55,"접근 승인 · 12–24 m/s / 완만한 하강\nCTRL 감속 · 활주로 중앙 유지",18,green);}
            }
            if(a.fire>0||a.temperature>70||s.State.weatherWarning>0||s.State.weather!=WeatherKind.Clear)
            {
                Rect(672,143,576,61,new(.50f,.20f,.10f,.94f));
                string warning=a.fire>0?"엔진 화재 · 후방 소화기를 사용하세요":s.State.weatherWarning>0?"기상 예고 · "+Mathf.CeilToInt(s.State.weatherWarning)+"초":a.temperature>70?"엔진 과열 · 출력을 낮추세요":"기상 구역 / "+s.State.weather;
                Text(698,156,540,40,warning,22);
            }
            if(!string.IsNullOrEmpty(s.player.TargetText))
            {Rect(487,882,946,57,ink);Text(510,895,910,41,s.player.TargetText,20);}
            if(s.player.TargetStation&&s.player.TargetStation.kind==StationKind.Repair)
            {
                float progress=s.RepairProgress(s.player.TargetStation.index);if(progress>0){Rect(710,849,500,9,ink);Rect(710,849,500*progress,9,green);}
            }
            var held=s.Item(actor.held);
            if(held!=null){Rect(662,956,596,43,ink);Text(682,963,560,33,"손  /  "+MaydayRules.Items[held.kind]+"  "+held.amount.ToString("0.#")+"    G 내려놓기",18);}
            Rect(0,1024,1920,56,ink);Text(39,1037,1570,31,pilot?"SHIFT 출력 증가   CTRL 출력 감소   W 하강   S 상승   A/D 선회   F 좌석 이탈   V 시점":"WASD 이동   마우스 시점   SHIFT 달리기   SPACE 점프   V 지상 시점   E 사용/줍기   G 내려놓기   TAB 지도   ESC 메뉴",17,muted);
            Text(1718,1037,160,31,"TEST  /  0.1",15,muted);
            if(Time.unscaledTime<s.NoticeUntil){Rect(501,215,918,64,ink);Text(524,229,873,43,s.Notice,20);}
            if(!pilot){Rect(957,537,6,6,cream);}
            if(actor.down){Rect(611,430,698,180,ink);Text(648,462,630,70,"행동 불능 · 동료의 구조를 기다리세요",28,orange,true);}
        }
        void Bar(float x,float y,string name,float value,Color color)
        {Rect(x,y,342,30,ink);Text(x+13,y+1,62,27,name,16);Rect(x+80,y+12,198,6,new(.18f,.27f,.27f));Rect(x+80,y+12,198*value/100,6,color);Text(x+291,y+1,50,27,value.ToString("0"),16);}
        string Tutorial()
        {
            var a=s.State.aircraft;var held=s.Item(s.LocalActor.held);
            if(a.health[0]<40)
            {
                if(held?.kind==0)return "금속 상자를 기내 엔진 패널에 E로 놓으세요. 후방 공구를 들고 왼쪽 클릭을 8초 유지합니다.";
                if(held?.kind==4)return "엔진 패널 받침대에 금속 2개 필요. R로 차단하고 패널을 향해 왼쪽 클릭을 8초 유지하세요.";
                return "가까운 금속 상자를 E로 들고 출입문에서 E로 탑승하세요. 엔진 패널에 재료를 놓고 공구로 정비합니다.";
            }
            if(a.fuel<aircraftFuel())return "주유 전 엔진 패널에서 R로 공급 차단. 연료통을 들고 기체 오른쪽 주입구에서 E를 유지하세요.";
            if(!s.LocalActor.cabin)return "연료와 정비가 준비되었습니다. 기내에 탑승하여 남은 화물을 슬롯에 적재하세요.";
            return "공급을 재개하고 조종석에서 E. SPACE로 시동, SHIFT로 가속, 18 m/s부터 S로 상승하세요.";
        }
        float aircraftFuel()=>s.aircraft.EstimateFuel(s.State.aircraft.destination)*1.2f;
        void Map()
        {
            Rect(142,74,1636,928,ink);Text(186,107,1150,57,"항로 지도  /  ISLAND LOG",38,cream,true);
            Text(188,176,1100,32,"주황: 선택 목적지   녹색: 방문 완료   점선 대신 실제 접근 게이트를 통과해야 도착합니다.",18,muted);
            if(Button(1523,106,211,51,"TAB 닫기"))s.MapOpen=false;
            Vector2 MapPoint(Vector3 c)=>new(774+c.x*.115f,829-c.z*.105f);
            for(int i=0;i<MaydayRules.Islands.Length;i++)foreach(int next in MaydayRules.Islands[i].links)Line(MapPoint(MaydayRules.Islands[i].center),MapPoint(MaydayRules.Islands[next].center),new(.21f,.37f,.38f),2);
            for(int i=0;i<MaydayRules.Islands.Length;i++)
            {
                var d=MaydayRules.Islands[i];var p=MapPoint(d.center);Color c=i==s.State.aircraft.destination?orange:s.State.visited.Contains(i)?green:muted;
                Rect(p.x-7,p.y-7,14,14,c);Text(p.x+14,p.y-12,210,38,d.id+" "+d.title,19,c,true);
                if(d.experimental)Text(p.x+14,p.y+19,140,28,"시험용 추가 섬",13,muted);
            }
            var aircraft=MapPoint(s.State.aircraft.position);Rect(aircraft.x-5,aircraft.y-5,10,10,Color.white);
            Rect(1300,234,432,657,new(.07f,.15f,.17f));Text(1325,257,380,45,"현재 연결된 항로",23,cream,true);
            int row=0;foreach(int dest in MaydayRules.Islands[s.State.aircraft.island].links)
            {
                float y=319+row*105;float cost=s.aircraft.EstimateFuel(dest);
                if(Button(1325,y,380,52,MaydayRules.Islands[dest].id+"  "+MaydayRules.Islands[dest].title,dest==s.State.aircraft.destination))s.Submit(new PlayerCommand{action="route",value=dest});
                Text(1334,y+58,368,34,"예상 "+cost.ToString("F1")+" L  /  출항 "+(cost*1.2f).ToString("F1")+" L",16,muted);row++;
            }
            Text(1325,737,375,113,"모든 섬을 방문할 필요는 없습니다. 최종 목표는 I04 등대섬입니다.\n선택 후 활주로 남쪽에서 북쪽으로 접근하세요.",18,muted);
            Text(190,941,1080,37,"기체 상태와 자원은 계속 유지됩니다. 온라인에서는 지도·메뉴를 열어도 세계가 진행됩니다.",17,muted);
        }
        void Line(Vector2 a,Vector2 b,Color color,float width)
        {var old=GUI.matrix;GUIUtility.RotateAroundPivot(Mathf.Atan2(b.y-a.y,b.x-a.x)*Mathf.Rad2Deg,a);Rect(a.x,a.y,(b-a).magnitude,width,color);GUI.matrix=old;}
        void Help()
        {
            Rect(246,105,1428,870,ink);Text(292,145,1260,65,"비행 전 브리핑",45,cream,true);
            Text(292,239,592,400,"지상 / 객실\n\nWASD 이동 · 마우스 시점\nSHIFT 달리기 · SPACE 점프 · V 지상 시점\nE 줍기 / 탑승 / 사용 · G 내려놓기\nR 정비 차단 / 공급 재개\n왼쪽 클릭 유지: 공구 / 소화기\n왼쪽 클릭: 식량 / 식수 / 신호탄\nH 유지: 가까운 동료 구조",23);
            Text(979,239,590,400,"비행 / 공통\n\nSPACE 출항 점검 / 엔진 시동·정지\nSHIFT 스로틀 증가 · CTRL 감소\nW 하강 · S 상승\nA 왼쪽으로 기울이며 선회\nD 오른쪽으로 기울이며 선회\nF 조종석 이탈 · V 시점 전환\nTAB 지도 · T 준비 · F5 저장",23);
            Text(292,682,1280,153,"첫 출항: 금속 상자 → 기내 엔진 받침대 → 후방 공구 → 8초 수리 → 공급 차단 → 오른쪽 주입구에서 주유 → 남은 화물 슬롯 적재 → 공급 재개 → 조종석.\n안전 착륙: 남쪽 접근, 속도 12–24 m/s, 낮은 하강률, 수평 날개. CTRL로 정차 후 저장합니다.",22,muted);
            if(Button(292,867,1260,61,"이해했습니다   →",true)){s.HelpOpen=false;s.MenuOpen=false;}
        }
        void Result()
        {
            Cursor.lockState=CursorLockMode.None;Cursor.visible=true;
            Rect(470,273,980,543,ink);bool win=s.State.aircraft.won;
            Text(515,316,900,65,win?"MAYDAY RECEIVED":"다시, 하늘로",48,win?green:orange,true);
            Text(519,411,884,83,win?"동료와 비행기가 등대섬에 도착했습니다.\n우리의 여정은 함께 만든 기록으로 남습니다.":s.LastError,25);
            Text(519,527,888,102,"방문한 섬 "+s.State.visited.Count+"   ·   수리 "+s.State.repairs+"   ·   운반 "+s.State.deliveries+"   ·   소화 "+s.State.extinguished+"\n비행 기록 "+TimeSpan.FromSeconds(s.State.elapsed).ToString(@"mm\:ss"),23,muted);
            if(Button(519,683,530,66,"마지막 안전 체크포인트 불러오기",true))s.LoadCheckpoint();
            if(Button(1066,683,333,66,"새 여정 시작"))s.NewJourney();
        }
    }
}
