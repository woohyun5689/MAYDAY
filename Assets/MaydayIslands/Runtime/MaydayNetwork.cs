using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using UnityEngine;

namespace Mayday
{
    // Self-contained LAN prototype transport. No Relay / account / external service dependency.
    // Unity state is touched only on the main thread; the host owns simulation and transactions.
    public class MaydayNetwork : MonoBehaviour
    {
        [Serializable] public class Message
        {
            public string type,version,text;
            public int actor;
            public PlayerCommand command;
            public ActorState pose;
            public WorldSnapshot snapshot;
        }
        sealed class Peer
        {
            public TcpClient socket;public NetworkStream stream;public int actor=-1,generation;public float lastPose;
            public bool authenticated;public readonly object writeLock=new();
        }
        struct Received {public Peer peer;public Message message;public bool internalEvent;public int generation;}
        readonly ConcurrentQueue<Received> incoming=new();
        readonly List<Peer> peers=new();
        readonly HashSet<int> teleports=new();
        TcpListener listener;
        Peer server;
        volatile bool stopping;
        bool connecting;
        int connectionGeneration;
        MaydaySession session;
        int nextActor=1;
        float nextSnapshot,nextPose,welcomeDeadline;
        public bool IsClient {get;private set;}
        public bool Connected {get;private set;}
        public string Status="오프라인 · 1인 시험 가능";
        public string Address="127.0.0.1";
        public int Port=7777;
        void Start(){session=GetComponent<MaydaySession>();}
        public bool Host()
        {
            if(Connected||connecting)return false;
            try
            {
                int generation=Interlocked.Increment(ref connectionGeneration);
                stopping=false;listener=new TcpListener(IPAddress.Any,Port);listener.Start(4);IsClient=false;Connected=true;
                Status="LAN 호스트 · TCP "+Port;session.Started=true;session.MenuOpen=false;
                var acceptingListener=listener;
                new Thread(()=>AcceptLoop(acceptingListener,generation)){IsBackground=true,Name="Mayday LAN accept"}.Start();return true;
            }
            catch(Exception e)
            {
                listener?.Stop();listener=null;stopping=true;Connected=false;IsClient=false;
                Status=e.Message;return false;
            }
        }
        public void Join(string address)
        {
            // Reserve the attempt before its worker starts. Repeated menu clicks
            // must not create several crew connections or start hosting meanwhile.
            if(Connected||connecting)return;
            Address=address;Status="연결 중…";stopping=false;connecting=true;
            int generation=Interlocked.Increment(ref connectionGeneration);
            new Thread(()=>
            {
                TcpClient client=null;
                try
                {
                    client=new TcpClient();var result=client.BeginConnect(address,Port,null,null);
                    using(var wait=result.AsyncWaitHandle)
                    {
                        if(!wait.WaitOne(5000))throw new TimeoutException("호스트 응답 없음");
                        client.EndConnect(result);
                    }
                    if(stopping||generation!=Volatile.Read(ref connectionGeneration)){client.Close();return;}
                    var peer=CreatePeer(client,generation);
                    // Assign server on the main thread only after this attempt's
                    // completion event has been accepted.
                    incoming.Enqueue(new Received{peer=peer,message=new Message{type="client-connected"},internalEvent=true,generation=generation});ReadLoop(peer);
                }
                catch(Exception e)
                {
                    client?.Close();
                    incoming.Enqueue(new Received{message=new Message{type="error",text=e.Message},internalEvent=true,generation=generation});
                }
            }){IsBackground=true,Name="Mayday LAN client"}.Start();
        }
        Peer CreatePeer(TcpClient client,int generation)
        {client.NoDelay=true;client.SendTimeout=200;return new Peer{socket=client,stream=client.GetStream(),generation=generation};}
        void AcceptLoop(TcpListener acceptingListener,int generation)
        {
            while(!stopping&&generation==Volatile.Read(ref connectionGeneration))
            {
                try
                {
                    var client=acceptingListener.AcceptTcpClient();
                    if(stopping||generation!=Volatile.Read(ref connectionGeneration)){client.Close();break;}
                    var peer=CreatePeer(client,generation);
                    incoming.Enqueue(new Received{peer=peer,message=new Message{type="accepted"},internalEvent=true,generation=generation});
                    new Thread(()=>ReadLoop(peer)){IsBackground=true,Name="Mayday peer"}.Start();
                }
                catch
                {
                    if(!stopping&&generation==Volatile.Read(ref connectionGeneration))
                        incoming.Enqueue(new Received{message=new Message{type="error",text="연결 수신 오류"},internalEvent=true,generation=generation});
                    break;
                }
            }
        }
        static bool ReadExact(Stream stream,byte[] data,int count)
        {int read=0;while(read<count){int n=stream.Read(data,read,count-read);if(n<=0)return false;read+=n;}return true;}
        void ReadLoop(Peer peer)
        {
            try
            {
                var header=new byte[4];
                while(!stopping&&peer.generation==Volatile.Read(ref connectionGeneration)&&ReadExact(peer.stream,header,4))
                {
                    int size=BitConverter.ToInt32(header,0);if(size<=0||size>512000)break;
                    var bytes=new byte[size];if(!ReadExact(peer.stream,bytes,size))break;
                    var message=JsonUtility.FromJson<Message>(Encoding.UTF8.GetString(bytes));
                    if(message==null)break;incoming.Enqueue(new Received{peer=peer,message=message,generation=peer.generation});
                }
            }
            catch(Exception){ }
            finally
            {
                peer.socket.Close();
                incoming.Enqueue(new Received{peer=peer,message=new Message{type="closed"},internalEvent=true,generation=peer.generation});
            }
        }
        bool Send(Peer peer,Message message)
        {
            if(peer==null)return false;
            try
            {
                var data=Encoding.UTF8.GetBytes(JsonUtility.ToJson(message));var header=BitConverter.GetBytes(data.Length);
                lock(peer.writeLock){peer.stream.Write(header,0,4);peer.stream.Write(data,0,data.Length);}return true;
            }
            catch{incoming.Enqueue(new Received{peer=peer,message=new Message{type="closed"},internalEvent=true,generation=peer.generation});return false;}
        }
        public void SendCommand(PlayerCommand cmd){if(IsClient&&server!=null&&server.authenticated)Send(server,new Message{type="command",command=cmd});}
        public HashSet<int> ConnectedActorIds()=>new(peers.Where(x=>x.authenticated).Select(x=>x.actor));
        public void SendTeleport(int actorId)=>teleports.Add(actorId);
        public void TeleportAll(){foreach(var peer in peers)teleports.Add(peer.actor);}
        void Update()
        {
            if(session==null)session=GetComponent<MaydaySession>();
            int limit=0;
            while(limit++<200&&incoming.TryDequeue(out var r))
            {
                if(r.generation!=Volatile.Read(ref connectionGeneration)){r.peer?.socket.Close();continue;}
                Handle(r.peer,r.message,r.internalEvent);
            }
            if(connecting&&IsClient&&Time.unscaledTime>welcomeDeadline)
            {
                Disconnect();Status="호스트 참가 응답 시간이 초과되었습니다. 다시 연결하세요.";
                session.MenuOpen=true;session.Notify(Status);return;
            }
            if(!Connected)return;
            if(IsClient&&(server==null||!server.authenticated))return;
            if(IsClient&&Time.unscaledTime>nextPose)
            {nextPose=Time.unscaledTime+.05f;Send(server,new Message{type="pose",pose=session.LocalActor});}
            else if(!IsClient&&Time.unscaledTime>nextSnapshot)
            {
                nextSnapshot=Time.unscaledTime+.05f;
                foreach(var peer in peers.ToArray())if(peer.authenticated)Send(peer,new Message{type=teleports.Remove(peer.actor)?"teleport":"snapshot",snapshot=session.State,text=session.Notice});
            }
        }
        void Handle(Peer peer,Message message,bool internalEvent)
        {
            if(message==null)return;
            // Socket traffic may request gameplay actions, but cannot impersonate
            // the transport's local connect/disconnect callbacks.
            bool lifecycle=message.type=="error"||message.type=="accepted"||
                message.type=="client-connected"||message.type=="closed";
            if(lifecycle&&!internalEvent)return;
            if(message.type=="error")
            {
                if(connecting){Disconnect();session.MenuOpen=true;}
                Status=message.text;session.Notify(Status);return;
            }
            if(message.type=="accepted"){peers.Add(peer);return;}
            if(message.type=="client-connected")
            {
                server=peer;IsClient=true;Connected=true;welcomeDeadline=Time.unscaledTime+10;
                Send(peer,new Message{type="hello",version=MaydayRules.Version});return;
            }
            if(message.type=="closed")
            {
                peer?.socket.Close();
                if(peer==server)
                {
                    ContinueOfflineAfterHostDisconnect();
                    Status="호스트 연결 종료 · 마지막 상태를 1인으로 계속할 수 있습니다. 자동 호스트 승계는 지원하지 않습니다.";
                    session.Notify(Status);
                }
                else if(peer!=null&&peers.Remove(peer)&&peer.authenticated)session.RemoveActor(peer.actor);
                return;
            }
            if(IsClient)
            {
                if(peer!=server)return;
                if(message.type=="denied"){Status=message.text;Disconnect();session.Notify(Status);return;}
                if(message.type=="welcome")
                {
                    // An incompatible scene/state must not replace the local
                    // identity before ApplySnapshot can accept that actor.
                    if(!session.ValidateSnapshot(message.snapshot)||
                        !message.snapshot.actors.Any(actor=>actor.id==message.actor))
                    {
                        Status="참가할 게임 상태가 맞지 않습니다. 같은 게임 파일로 다시 연결하세요.";
                        Disconnect();session.MenuOpen=true;session.Notify(Status);return;
                    }
                    session.LocalActorId=message.actor;session.ApplySnapshot(message.snapshot,true);
                    server.authenticated=true;connecting=false;welcomeDeadline=0;
                    session.MenuOpen=false;Status="LAN 연결 · CREW "+(message.actor+1);return;
                }
                if(message.type=="snapshot"||message.type=="teleport")
                {session.ApplySnapshot(message.snapshot,message.type=="teleport");if(message.text!=session.Notice)session.Notify(message.text);}
                return;
            }
            if(peer==null)return;
            if(message.type=="hello")
            {
                string reason=message.version!=MaydayRules.Version?"게임 버전이 다릅니다.":session.State.actors.Count>=4?"최대 4명입니다.":!session.IsParked?"비행 중에는 신규 참가할 수 없습니다. 착륙 후 다시 연결하세요.":null;
                if(reason!=null){Send(peer,new Message{type="denied",text=reason});peer.socket.Close();return;}
                if(peer.authenticated)return;
                peer.authenticated=true;peer.actor=nextActor++;peer.lastPose=Time.unscaledTime;session.AddActor(peer.actor,"CREW "+(peer.actor+1));
                Send(peer,new Message{type="welcome",actor=peer.actor,snapshot=session.State});session.Notify("동료가 합류했습니다 · "+session.State.actors.Count+" / 4");return;
            }
            if(!peer.authenticated)return;
            if(message.type=="command")
            {
                if(message.command==null||message.command.action=="restore"||message.command.action=="save")return;
                session.Execute(peer.actor,message.command);return;
            }
            if(message.type=="pose"&&message.pose!=null)
            {
                var actor=session.State.actors.Find(x=>x.id==peer.actor);var pose=message.pose;
                if(actor==null||actor.down||session.State.aircraft.pilot==actor.id||pose.cabin!=actor.cabin)return;
                if(!float.IsFinite(pose.position.x)||!float.IsFinite(pose.position.y)||!float.IsFinite(pose.position.z)||!float.IsFinite(pose.yaw)||!float.IsFinite(pose.pitch))return;
                float elapsed=Mathf.Clamp(Time.unscaledTime-peer.lastPose,0,.5f);peer.lastPose=Time.unscaledTime;
                if(session.IsRepairing(actor))
                {actor.yaw=pose.yaw;actor.pitch=Mathf.Clamp(pose.pitch,-82,82);return;}
                if(Vector3.Distance(actor.position,pose.position)>8*elapsed+.65f){SendTeleport(actor.id);return;}
                if(actor.cabin&&(Mathf.Abs(pose.position.x)>1.5f||pose.position.z< -5.6f||pose.position.z>6.2f||pose.position.y<.15f||pose.position.y>1)){SendTeleport(actor.id);return;}
                actor.position=pose.position;actor.yaw=pose.yaw;actor.pitch=Mathf.Clamp(pose.pitch,-82,82);
            }
        }
        void ContinueOfflineAfterHostDisconnect()
        {
            stopping=true;Connected=false;IsClient=false;connecting=false;welcomeDeadline=0;
            Interlocked.Increment(ref connectionGeneration);server=null;teleports.Clear();
            var local=session.LocalActor;
            // The last host snapshot is now a separate, paused solo copy. Keep the
            // local hands and inventory; other crew leave through the same path as
            // a normal host-side disconnect, releasing their items and materials.
            if(local!=null)
            {
                session.CancelAllRepairs();
                foreach(var other in session.State.actors.Where(actor=>actor.id!=local.id).ToArray())
                    session.RemoveActor(other.id);
                int previousId=local.id;
                foreach(var item in session.State.items)
                    if(item.owner==previousId)item.owner=0;
                if(session.State.aircraft.pilot==previousId)session.State.aircraft.pilot=0;
                local.id=0;session.LocalActorId=0;local.ready=false;
            }
            session.aircraft.ClearControls();
            var aircraft=session.State.aircraft;aircraft.directPilotTime=0;
            if(!aircraft.departed){aircraft.countdown=-1;aircraft.throttle=0;}
            session.Started=false;session.MenuOpen=true;session.MapOpen=session.HelpOpen=false;
            session.CloseCrafting();session.RepairSelection=-1;
            session.player.SnapToState();
        }
        public void Disconnect()
        {
            stopping=true;connecting=false;welcomeDeadline=0;Interlocked.Increment(ref connectionGeneration);
            listener?.Stop();listener=null;server?.socket.Close();server=null;
            foreach(var peer in peers)peer.socket.Close();peers.Clear();Connected=false;IsClient=false;
            // Accepted sockets may still be queued when the scene closes, before
            // they have been registered in peers or assigned to server.
            while(incoming.TryDequeue(out var pending))pending.peer?.socket.Close();
        }
        void OnDestroy()=>Disconnect();
    }
}
