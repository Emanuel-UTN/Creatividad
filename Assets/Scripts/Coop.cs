using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

public sealed partial class Coop : MonoBehaviour
{
    const int Port=27841;
    static Coop self;
    CoopWire wire;
    public static bool Connected => self && self.wire!=null;
    public static bool Host {get; private set;}
    public static int Id {get; private set;}
    public static int Count => Connected ? self.members.Count : 0;
    public static bool CanBegin => Connected && Host && Listening && Count>=2 && Count<=4 && self.members.Values.All(m=>m.loaded);
    public static string Status {get; private set;}="";
    public static bool Active {get; private set;}
    public static bool Frozen => Active && (!self.ready || self.end!="" || self.members[Id].hp<=0);
    [Serializable] class Packet {
        public string op,data;
        public int id,n;
        public Vector3 pos,enemy;
        public float yaw,rotation,radius;
        public bool lamp,hidden,boost;
        public int chase;
        public float pitch;
    }
    class Member {
        public int hp=100;
        public string label;
        public int lastDistance, lastHealth;
        public bool lastExited;
        public string lastDirection;
        public bool exited,hidden,loaded=true;
        public CoopAvatar avatar;
        public Transform body;
    }
    readonly Dictionary<int,Member> members=new Dictionary<int,Member>();
    readonly Transform[] targets = new Transform[4];
    Transform[] LivingTargets(){
        int n=0;
        if(ready)foreach(var m in members.Values)if(m.body && m.hp>0 && !m.hidden)targets[n++]=m.body;
        Array.Clear(targets,n,4-n);
        return targets;
    }
    string end="";
    bool ready,returnable,returningLobby;
    float nextSend,nextPing,progress;
    int assisting=-1;
    Vector3 enemyPos;
    float enemyYaw, enemyFloor;
    bool enemySeen;
    GameController game;
    PlayerController local;
    AudioManager coopAudio;
    EnemyBehaviour coopEnemy;
    Light lamp;
    PlayerFlashlightController flashlightController;
    readonly Packet outgoing=new Packet{op="pose"}, incoming=new Packet{op="pose"};
    readonly byte[] packed=new byte[31];
    float refreshPose;
    GUIStyle hudStyle;
    string teamText;
    int teamKey=-1;
    public static long PoseBytes {get; private set;}

    // One flags byte, three IEEE floats and two angles. Only the host appends the enemy.
    void Put(int index,int value,int count){
        for(int i=0;i<count;i++)packed[index+i]=unchecked((byte)(value>>(8*i)));
    }
    int ReadInt(int index)=>packed[index]|packed[index+1]<<8|packed[index+2]<<16|packed[index+3]<<24;
    void PutPoint(int i,Vector3 v){
        Put(i,BitConverter.SingleToInt32Bits(v.x),4);
        Put(i+4,BitConverter.SingleToInt32Bits(v.y),4);
        Put(i+8,BitConverter.SingleToInt32Bits(v.z),4);
    }
    Vector3 ReadPoint(int i)=>new Vector3(BitConverter.Int32BitsToSingle(ReadInt(i)),
        BitConverter.Int32BitsToSingle(ReadInt(i+4)),BitConverter.Int32BitsToSingle(ReadInt(i+8)));
    float ReadAngle(int i)=>unchecked((short)(packed[i]|packed[i+1]<<8))*.01f;
    void PutAngle(int i,float angle)=>Put(i,Mathf.RoundToInt(Mathf.DeltaAngle(0,angle)*100f),2);
    string EncodePose(Packet p){
        packed[0]=(byte)(p.id|(p.lamp?4:0)|(p.hidden?8:0)|(p.boost?16:0)|(p.id==0 ? (p.chase<<5) : 0));
        PutPoint(1,p.pos); PutAngle(13,p.yaw); PutAngle(15,p.pitch);
        if(p.id==0){PutPoint(17,p.enemy); PutAngle(29,p.rotation);}
        return "~"+Convert.ToBase64String(packed,0,p.id==0?31:17);
    }
    bool DecodePose(string raw){
        if(!Active || !ready || (raw.Length!=25 && raw.Length!=45))return false;
        if(!Convert.TryFromBase64Chars(raw.AsSpan(1),packed,out int n))return false;
        int flags=packed[0];
        incoming.chase=(flags>>5)&7;
        incoming.id=flags&3;
        if(n!=(incoming.id==0?31:17) || (Host && incoming.id==0))return false;
        incoming.pos=ReadPoint(1); incoming.yaw=ReadAngle(13); incoming.pitch=ReadAngle(15);
        incoming.lamp=(flags&4)!=0; incoming.hidden=(flags&8)!=0; incoming.boost=(flags&16)!=0;
        if(incoming.id!=0)return true;
        incoming.enemy=ReadPoint(17); incoming.rotation=ReadAngle(29);
        return incoming.enemy.sqrMagnitude<1e9f;
    }
    void SendPose(string payload,int except=-1){
        if(!Host){wire.Send(0,payload); PoseBytes+=payload.Length;return;}
        foreach(int recipient in members.Keys)
            if(recipient!=0 && recipient!=except){wire.Send(recipient,payload); PoseBytes+=payload.Length;}
    }
    void SyncPose(Member me){
        float now=Time.unscaledTime;
        if(now<nextSend)return;
        // Keep fractional time across frames without sending bursts after stalls.
        nextSend+=1f/15f;
        if(nextSend<=now)nextSend=now+1f/15f;
        var p=outgoing;
        var pos=local.transform.position;
        float yaw=local.transform.eulerAngles.y;
        float pitch=lamp?Mathf.DeltaAngle(0,lamp.transform.eulerAngles.x):0;
        bool lit=lamp && lamp.isActiveAndEnabled && lamp.intensity>0;
        bool boost=flashlightController && flashlightController.IsBoosting;
        int chase=0;
        if(Host){
            var target=coopEnemy ? coopEnemy.ChaseTarget : null;
            if(target)foreach(var member in members)if(member.Value.body==target && member.Value.hp>0){chase=member.Key+1;break;}
            coopAudio?.SetCoopChase(chase==Id+1);
        }
        var enemy=Host?game.enemy.transform.position:Vector3.zero;
        float rotation=Host?game.enemy.transform.eulerAngles.y:0;
        if(now<refreshPose && p.chase==chase && p.hidden==me.hidden && p.lamp==lit && p.boost==boost &&
           (pos-p.pos).sqrMagnitude<.0001f && (enemy-p.enemy).sqrMagnitude<.0001f &&
           Mathf.Abs(Mathf.DeltaAngle(p.yaw,yaw))<.5f && Mathf.Abs(p.pitch-pitch)<.5f &&
           Mathf.Abs(Mathf.DeltaAngle(p.rotation,rotation))<.5f)return;
        refreshPose=now+1f;
        p.id=Id;p.pos=pos;p.yaw=yaw;p.pitch=pitch;p.hidden=me.hidden;p.lamp=lit;
        p.boost=boost;p.chase=chase;p.enemy=enemy;p.rotation=rotation;
        SendPose(EncodePose(p));
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Init(){
        if(self)return;
        self=new GameObject("Equipo").AddComponent<Coop>();
        DontDestroyOnLoad(self.gameObject);
        Application.runInBackground=true;
        SceneManager.sceneLoaded+=self.Loaded;
    }
    void Loaded(Scene s,LoadSceneMode mode){
        if(s.name!="Menu Scene")return;
        if(returningLobby && Connected){
            returningLobby=false;
            if(members.TryGetValue(Id,out var me))me.loaded=true;
            if(!Host)Send(new Packet{op="lobby-loaded"});
        }else if(Active) Leave();
    }
    void OnDestroy(){
        SceneManager.sceneLoaded-=Loaded;
        if(self==this) Leave();
    }
    public static bool Online {get; private set;}
    public static string Invitation {get; private set;}
    static string onlineDomain;
    float nextHeartbeat;
    public static bool ValidDomain(string domain) =>
        System.Text.RegularExpressions.Regex.IsMatch(domain, @"^[a-z0-9][a-z0-9-]{0,62}(\.eu)?\.pythonanywhere\.com$");
    public static void CreateOnline() => Open(true, "matias111.pythonanywhere.com");
    public static void Listen(){ Open(true,null); }
    public static void Join(string ip){ Open(false,ip.Trim()); }
    [Serializable] sealed class ReleaseInfo { public string minimum; }
    static int generation;
    bool checkingVersion;
    float joinDeadline, loadDeadline;
    public static bool Listening { get; private set; }
    public static bool Checking => self && self.checkingVersion;
    public static bool Present(int slot) => Connected && self.members.ContainsKey(slot);
    public static bool UpdateRequired { get; private set; }
    public const string DownloadPage = "https://emanuel-utn.github.io/Creatividad/";
    static void Open(bool host,string ip){
        if(!self || self.checkingVersion) return;
        self.StartCoroutine(self.CheckRelease(host, ip));
    }
    System.Collections.IEnumerator CheckRelease(bool host, string ip){
        int session = generation;
        checkingVersion=true;
        Status="Comprobando versión…";
        using(var request=UnityEngine.Networking.UnityWebRequest.Get(DownloadPage+"version.json?t="+DateTime.UtcNow.Ticks)){
            request.timeout=3;
            yield return request.SendWebRequest();
            if (session != generation) yield break;
            if(request.result==UnityEngine.Networking.UnityWebRequest.Result.Success){
                ReleaseInfo release=null;
                try { release=JsonUtility.FromJson<ReleaseInfo>(request.downloadHandler.text); }
                catch(ArgumentException) { }
                if(Version.TryParse(release?.minimum,out var minimum) && Version.TryParse(Application.version,out var current))
                    UpdateRequired=current<minimum;
            }
        }
        if (session != generation) yield break;
        checkingVersion=false;
        if(UpdateRequired){ Status="Actualizá Quimera para jugar en equipo."; yield break; }
        OpenConnection(host,ip);
    }
    static void OpenConnection(bool host,string ip){
        Leave();
        #if !UNITY_WEBGL || UNITY_EDITOR
        if(!host && !CoopWire.TryTunnelAddress(ip, out _, out _) && (!System.Net.IPAddress.TryParse(ip,out var address) || address.AddressFamily!=System.Net.Sockets.AddressFamily.InterNetwork)){
            Status="Ingresá una IP válida o el enlace y la clave de Cloudflare.";return;
        }
#else
        if(!host && (!ip.StartsWith("wss://") || !ip.Contains("|"))){ Status="Ingresá wss://dirección|clave"; return; }
#endif
        Host=host;
        Online=host ? ip!=null : ip.Contains("|");
        self.wire=new CoopWire();
        if(host){
            self.members[0]=new Member();
            if(Online){
                onlineDomain=ip;
                self.joinDeadline=Time.realtimeSinceStartup+18f;
                self.wire.HostOnline(onlineDomain);
            }else self.wire.Listen(Port);
            Status="Abriendo sala…";
        }else{
            self.joinDeadline=Time.realtimeSinceStartup+12f;
            Status="Conectando…";
            self.wire.Connect(ip,Port);
        }
    }
    public static void Leave(){
        generation++;
        if(!self)return;
#if !UNITY_WEBGL || UNITY_EDITOR
        CoopTunnel.Stop();
#endif
        self.wire?.Dispose(); self.wire=null;
        self.checkingVersion=false;
        self.StopSpectating();
        self.members.Clear();
        self.end=""; self.ready=false; self.returnable=false; self.returningLobby=false; self.enemySeen=false;
        self.assisting=-1;self.progress=0;
        Invitation=onlineDomain=null; Online=false; self.nextHeartbeat=0;
        Active=Host=Listening=false; Id=0; Status="";
        self.joinDeadline=self.loadDeadline=self.nextPing=self.nextSend=0;
        MazeGenerator.CoopSeed=null;
        EnemyController.CoopTargets=null; EnemyController.CoopHit=null;
        CoopPuzzle.ResetSession();
    }
    void Send(Packet p,int only=-1){
        string json=JsonUtility.ToJson(p);
        if(!Host)wire.Send(0,json);
        else foreach(int i in members.Keys) if(i!=0 && (only<0 || only==i))wire.Send(i,json);
    }
    void Roster(){
        foreach(int i in members.Keys)if(i!=0)
            Send(new Packet{op="room",id=i,n=members.Keys.Sum(k=>1<<k)},i);
    }
    public static void Begin(){
        if(!CanBegin || Active)return;
        var p=new Packet{op="start",n=Guid.NewGuid().GetHashCode()};
        self.Send(p); self.StartRound(p.n);
    }
    void StartRound(int seed){
        generation++;
        refreshPose=nextSend=0; teamKey=-1;
        loadDeadline=Time.realtimeSinceStartup+90f;
        foreach(var member in members.Values)member.loaded=false;
        Active=true; MazeGenerator.CoopSeed=seed;
        GameController.ResetRuntimeState();
        MenuUI.EnterGame();
    }
    public static void Spawn(GameController g){
        if(!Active)return;
        self.game=g;
        self.coopAudio=g.GetComponentInChildren<AudioManager>();
        self.coopEnemy=g.enemy.GetComponentInChildren<EnemyBehaviour>();
        self.local=g.player.GetComponent<PlayerController>();
        self.flashlightController=g.player.GetComponent<PlayerFlashlightController>();
        self.lamp=self.flashlightController?.flashlight;
        self.members[Id].body=g.player.transform;
        if(Host){
            EnemyController.CoopTargets=self.LivingTargets;
            EnemyController.CoopHit=(t,d)=>{
                foreach(var item in self.members)if(item.Value.body==t)self.Health(item.Key,Math.Max(0,item.Value.hp-d));
            };
        }
        self.enemyPos=g.enemy.transform.position;
        self.enemyFloor=self.enemyPos.y;
        self.StartCoroutine(self.AfterSpawn());
    }
    System.Collections.IEnumerator AfterSpawn(){
        yield return null;
        if(!Active || !game)yield break;
        foreach(var kv in members)if(kv.Key!=Id){
            var a=CoopAvatar.Create(kv.Key,lamp);
            a.transform.position=local.transform.position;
            kv.Value.avatar=a; kv.Value.body=a.transform;
        }
        CoopPuzzle.IndexScene();
        members[Id].loaded=true;
        if(!Host)Send(new Packet{op="loaded"});
        else CheckReady();
    }
    void CheckReady(){
        if(ready || end!="" || !members.Values.All(m=>m.loaded))return;
        ready=true; Send(new Packet{op="go"});
    }
    public static void SendEvent(string payload){ if(Active)self.Send(new Packet{op="event",data=payload,id=Id}); }
    public static void RequestFlashlightStun(Vector3 origin){
        if(Active && !Host && self.ready && !Frozen)self.Send(new Packet{op="flash",pos=origin});
    }
    public static void Noise(Vector3 pos,float radius){
        if(Active && !Host && self.ready)self.Send(new Packet{op="sound",pos=pos,radius=radius});
    }
    public static void ExitZone(bool inside){
        if(!Active || !self.ready)return;
        var p=new Packet{op="exit",id=Id,n=inside?1:0};
        if(Host)self.ApplyExit(p);
        else self.Send(p);
    }
    void ApplyExit(Packet p){
        members[p.id].exited=p.n==1;
        if(Host)Send(p);
    }
    internal static bool TryHeal(int id, FirstAidKit kit)
    {
        if (!Active || !Host || !self.ready || !kit || !self.members.TryGetValue(id, out var m)
            || !m.body || m.hp <= 0 || m.hp >= 100 || m.hidden
            || (m.body.position - kit.transform.position).sqrMagnitude > 9f) return false;
        self.Health(id, Mathf.Min(100, m.hp + Mathf.RoundToInt(kit.healthAmount)));
        return true;
    }

    void Health(int i,int hp){
        if(end!="")return;
        if(Host)Send(new Packet{op="hp",id=i,n=hp});
        bool knockedDown = members[i].hp > 0 && hp == 0;
        members[i].hp=hp;
        if(Host && knockedDown && game && game.enemy)
            game.enemy.GetComponentInChildren<EnemyBehaviour>()?.OnCoopKnockdown(members[i].body);
        if(i==Id && local)local.GetComponent<PlayerHealth>().SyncHealth(hp);
    }
    void Finish(string text,bool canReturn=false){
        if(end!="")return;
        end=text; returnable=canReturn;
        StopSpectating();
        if(Host)Send(new Packet{op="end",data=text,n=canReturn?1:0});
        Cursor.lockState=CursorLockMode.None;Cursor.visible=true;
    }
    void ReturnTeamToLobby(){
        if(!Host || !Active || !returnable || end=="")return;
        Send(new Packet{op="lobby"});
        ResetForLobby();
    }
    void ResetForLobby(){
        StopSpectating();
        Active=false; ready=false; returnable=false; returningLobby=true;
        end=""; enemySeen=false; assisting=-1; progress=0;
        joinDeadline=loadDeadline=nextSend=0;
        foreach(var member in members.Values){
            member.hp=100; member.exited=false; member.hidden=false; member.loaded=false;
            member.avatar=null; member.body=null;
        }
        game=null; local=null; lamp=null;
        MazeGenerator.CoopSeed=null;
        EnemyController.CoopTargets=null; EnemyController.CoopHit=null;
        CoopPuzzle.ResetSession();
        GameController.ResetRuntimeState();
        Status="En la sala · esperando al equipo";
        SceneManager.LoadScene("Menu Scene");
    }
    void Receive(int peer,string raw){
        if(wire==null)return;
        if(Host && Online && peer==0 && raw.StartsWith("@room ") && raw.Length==30){
            Invitation="https://"+onlineDomain+"#"+raw.Substring(6);
            Listening=true; joinDeadline=0; Status="";return;
        }
        if(raw=="@busy" || raw=="@full" || raw=="@invalid"){
            Leave();
            Status=raw=="@busy"?"El servidor está lleno. Intentá más tarde.":raw=="@full"?
                "La sala está llena o ya empezó.":"Invitación incorrecta o vencida.";
            return;
        }
        if(Host && raw=="@listening"){Listening=true;Status="";return;}
        if(raw.StartsWith("@error") || (!Host && raw=="@close")){
            if(Active){
                if(end!=""){end="Se perdió la conexión con el anfitrión";returnable=false;}
                else Finish("Se perdió la conexión con el anfitrión");
            }else{
                bool failedHost=Host, failedOnline=Online;
                Leave();
#if UNITY_WEBGL && !UNITY_EDITOR
                Status="No se pudo entrar. Revisá el enlace y la clave, y que la sala del anfitrión siga abierta.";
#else
                Status=failedOnline ? (failedHost ? "El servidor no aceptó la sala. Verificá que esté activa la versión 2." :
                    "No se pudo entrar. Pedí una invitación nueva y verificá que la sala siga abierta.") : failedHost ? "No se pudo abrir el puerto TCP 27841. Cerrá otras salas en este equipo." :
                    "No se pudo entrar. Comprobá que la sala esté abierta, tenga lugar y usen la misma red.";
#endif
            }
            return;
        }
        if(raw=="@open"){
            if(Host){
                if(Active){wire.Drop(peer);return;}
                members[peer]=new Member();Roster();
            }
            return;
        }
        if(raw=="@close"){
            if(!members.TryGetValue(peer,out var gone))return;
            if(gone.avatar)Destroy(gone.avatar.gameObject);
            members.Remove(peer);
            if(!Active)Roster();
            else{
                Send(new Packet{op="left",id=peer});
                if(Count<2)Finish("Se desconectó el último compañero.");
                else CheckReady();
            }
            return;
        }
        if(raw=="ping")return;
        Packet p;
        if(raw.Length>0 && raw[0]=='~'){if(!DecodePose(raw))return;p=incoming;}
        else try{p=JsonUtility.FromJson<Packet>(raw);}catch(ArgumentException){return;}
        if(p==null || (p.op=="pose" && p!=incoming))return;
        if(!Host && !Active){
            if(p.op=="room" && p.id>=1 && p.id<=3){
                if((p.n & 1)==0 || (p.n & (1<<p.id))==0)return;
                joinDeadline=0;
                Id=p.id; members.Clear();
                for(int i=0;i<4;i++)if((p.n&(1<<i))!=0)members[i]=new Member();
                Status="Conectado · Esperando al anfitrión";
            }else if(p.op=="start" && members.ContainsKey(Id)) StartRound(p.n);
            return;
        }
        if(Host && !Active && p.op=="lobby-loaded"){
            if(members.TryGetValue(peer,out var arrived))arrived.loaded=true;
            return;
        }
        if(Active && end!=""){
            if(Host && p.op=="lobby-request" && members.ContainsKey(peer))ReturnTeamToLobby();
            else if(!Host && peer==0 && p.op=="lobby" && returnable)ResetForLobby();
            return;
        }
        if(!Active)return;
        if(Host)p.id=peer;
        if(!members.TryGetValue(p.id,out var m))return;
        if(Host){
            if(p.op=="loaded"){m.loaded=true;CheckReady();return;}
            if(!ready)return;
            if(p.op=="sound"){ game.AlertEnemy(p.pos,Mathf.Clamp(p.radius,0,100));return; }
            if(p.op=="flash"){ ApplyRemoteFlash(m,p.pos);return; }
            if(p.op=="revive"){
                if(m.hp>0 && members.TryGetValue(p.n,out var victim) && victim.hp==0 && Near(m,victim))Health(p.n,50);
                return;
            }
            if(p.op=="event"){
                if(p.data==null || !p.data.StartsWith("puzzle-request|") || m.hp<=0)return;
                var fields=p.data.Split('|');
                if(fields.Length!=4 || fields[2]!=peer.ToString())return;
            }
            if(p.op!="pose" && p.op!="exit" && p.op!="event")return;
        }
        switch(p.op){
            case "go": ready=true;break;
            case "left": if(m.avatar)Destroy(m.avatar.gameObject);members.Remove(p.id);break;
            case "hp": Health(p.id,p.n);break;
            case "exit": ApplyExit(p);break;
            case "event": CoopPuzzle.Receive(p.data);break;
            case "end": Finish(p.data,p.n==1);break;
            case "pose":
                if(p.id==Id || !(p.pos.sqrMagnitude<1e9f))return;
                if(!m.avatar){
                    Debug.LogWarning($"Coop: recuperando avatar {p.id}");
                    m.avatar=CoopAvatar.Create(p.id,lamp);
                    m.body=m.avatar.transform;
                }
                if(!m.avatar.gameObject.activeSelf)m.avatar.gameObject.SetActive(true);
                m.hidden=p.hidden;
                p.pitch = p.pitch >= -90f && p.pitch <= 90f ? p.pitch : 0f;
                m.avatar.Pose(p.pos,p.yaw,p.lamp,m.hp<=0,p.hidden,p.pitch,p.boost);
                if(Host && members.Count>2)SendPose((packed[0]&3)==peer ? raw : EncodePose(p),peer);
                if(p.id==0){enemyPos=p.enemy;enemyYaw=p.rotation;enemySeen=true;coopAudio?.SetCoopChase(p.chase==Id+1);}
                break;
        }
    }
    void ApplyRemoteFlash(Member member,Vector3 origin){
        if(member.hp<=0 || member.hidden || !member.body || !game || !game.enemy || !lamp)return;
        if(!(origin.sqrMagnitude<1e9f) || (origin-member.body.position).sqrMagnitude>9f)return;
        var controller=flashlightController;
        var enemy=game.enemy.GetComponentInChildren<EnemyBehaviour>();
        if(!controller || !enemy)return;
        Vector3 direction=enemy.transform.position+Vector3.up*1.2f-origin;
        float distance=direction.magnitude;
        if(distance<0.001f || distance>lamp.range*1.1f)return;
        foreach(var hit in Physics.RaycastAll(origin,direction/distance,distance,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)){
            var t=hit.transform;
            if(!t || t==member.body || t.IsChildOf(member.body) || t==enemy.transform || t.IsChildOf(enemy.transform))continue;
            return;
        }
        enemy.ApplyFlashlightStun(controller.EnemyStunDuration);
    }
    bool Near(Member a,Member b)=>a.body && b.body && Vector3.Distance(a.body.position,b.body.position)<2.6f;
    static readonly Unity.Profiling.ProfilerMarker syncMarker=new Unity.Profiling.ProfilerMarker("Quimera.SyncPose");
    void Update(){
        if(wire==null)return;
        wire.Poll(Receive);
        if(wire==null)return;
        if(!Active && joinDeadline>0 && Time.realtimeSinceStartup>=joinDeadline){
            bool internet=Online; Leave(); Status=internet?"El servidor no respondió. Volvé a intentar.":"El anfitrión no respondió. Revisá la dirección y el firewall (TCP 27841)."; return;
        }
        if(Active && !ready && end=="" && Time.realtimeSinceStartup>=loadDeadline){
            Finish("Se agotó el tiempo de carga del equipo."); return;
        }
        if(Online && Host && Listening && Time.unscaledTime>=nextHeartbeat){
            nextHeartbeat=Time.unscaledTime+12f;
            wire.KeepAlive();
        }
        if((Host || members.Count>0) && Time.unscaledTime>=nextPing){
            nextPing=Time.unscaledTime+3;
            if(Host){foreach(int i in members.Keys)if(i!=0)wire.Send(i,"ping");}
            else wire.Send(0,"ping");
        }
        if(!Active || !ready || !local || end!="")return;
        if(!game)return;
        if(!game.enemy){
            Debug.LogWarning($"Coop: recuperando Cuidador en {enemyPos}, anfitrión={Host}");
            game.SpawnEnemy(enemyPos);
            coopEnemy=game.enemy.GetComponentInChildren<EnemyBehaviour>();
        }
        if(!game.enemy.activeSelf)game.enemy.SetActive(true);
        if(Host){
            var t=game.enemy.transform;
            var pos=t.position;
            // Flat maze. Never propagate a fall through the floor or a non-finite position.
            if(!(pos.sqrMagnitude<1e9f) || Mathf.Abs(pos.y-enemyFloor)>3f){
                Debug.LogWarning($"Coop: Cuidador fuera del piso en {pos}");
                enemyPos.y=enemyFloor;
                t.position=enemyPos;
            }else enemyPos=pos;
        }
        var me=members[Id];
        me.hidden=local.IsHidden;
        using(syncMarker.Auto())SyncPose(me);
        if(!Host && enemySeen){
            var e=game.enemy.transform;
            e.position=(e.position-enemyPos).sqrMagnitude>16f ? enemyPos : Vector3.Lerp(e.position,enemyPos,Time.deltaTime*18);
            e.rotation=Quaternion.Slerp(e.rotation,Quaternion.Euler(0,enemyYaw,0),Time.deltaTime*18);
        }
        if(Host){
            bool down=true,escaped=true;
            foreach(var member in members.Values){
                if(member.hp>0)down=false;
                if(!member.exited || member.hp<=0)escaped=false;
            }
            if(down)Finish("Todo el equipo cayó",true);
            else if(escaped)Finish("¡Escaparon juntos!",true);
        }
        int target=-1;
        if(me.hp>0 && !GameController.IsPaused)
            foreach(var kv in members)if(kv.Value.hp==0 && Near(me,kv.Value)){target=kv.Key;break;}
        if(target!=assisting){progress=0;assisting=target;}
        if(target<0 || !QuimeraControls.Pressed("Recharge", true))progress=0;
        else if((progress+=Time.deltaTime)>=2){
            if(Host)Health(target,50);else Send(new Packet{op="revive",n=target});
            progress=0;
        }
    }
    void OnGUI(){
        if(!Active)return;
        if(end=="" && Event.current.type!=EventType.Repaint)return;
        GUI.depth=-1500;
        float x=Screen.width/2f;
        var style=hudStyle ?? (hudStyle=new GUIStyle(GUI.skin.box){alignment=TextAnchor.MiddleCenter,fontSize=16});
        style.normal.textColor=Color.white;
        if(end!=""){
            PadMenu.Poll();
            bool won=end=="¡Escaparon juntos!";
            bool waiting=returnable && !Host && Status=="Volviendo a la sala…";
            float width=Mathf.Clamp(Screen.width-32f,100f,440f);
            float inner=width-24f;
            var title=new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleCenter,fontSize=18,wordWrap=true};
            var note=new GUIStyle(title){fontSize=13};
            float titleHeight=Mathf.Max(30f,title.CalcHeight(new GUIContent(end),inner));
            const string graffiti="En la pared: NTVG estuvo acá";
            float noteHeight=won?note.CalcHeight(new GUIContent(graffiti),inner)+6f:0f;
            float statusHeight=waiting?note.CalcHeight(new GUIContent(Status),inner)+8f:0f;
            float height=16f+titleHeight+noteHeight+16f+40f+statusHeight+16f;
            float top=(Screen.height-height)*.5f;
            GUI.Box(new Rect(x-width*.5f,top,width,height),GUIContent.none,style);
            float y=top+16f;
            GUI.Label(new Rect(x-inner*.5f,y,inner,titleHeight),end,title);
            y+=titleHeight;
            if(won)GUI.Label(new Rect(x-inner*.5f,y+6f,inner,noteHeight-6f),graffiti,note);
            y+=noteHeight+16f;
            float buttonWidth=Mathf.Min(inner,210f);
            if(PadMenu.Button(new Rect(x-buttonWidth*.5f,y,buttonWidth,40f),returnable?"Volver a la sala":"Volver al menú")){
                if(returnable){
                    if(Host)ReturnTeamToLobby();
                    else {Send(new Packet{op="lobby-request"}); Status="Volviendo a la sala…";}
                }else {Leave();GameController.ResetRuntimeState();SceneManager.LoadScene("Menu Scene");}
            }
            PadMenu.DrawPointer();
            if(waiting)GUI.Label(new Rect(x-inner*.5f,y+48f,inner,statusHeight-8f),Status,note);
            return;
        }
        int exits=0,down=0;
        foreach(var member in members.Values){if(member.exited)exits++;if(member.hp==0)down++;}
        int key=Count*100+exits*10+down;
        if(teamKey!=key){
            teamKey=key;
            teamText=$"Equipo {Count}   ·   En la salida {exits}/{Count}   ·   Caídos {down}";
        }
        string msg=!ready?"Esperando al equipo…":Frozen?SpectatorHint():
            assisting>=0?"Mantené " + QuimeraControls.Display("Recharge") + " para reanimar · "+(int)(progress*50)+"%":
            teamText;
        GUI.Box(new Rect(x-210,12,420,36),msg,style);
        if(assisting>=0 && progress>0){
            var color=GUI.color;
            GUI.color=new Color(.28f,.93f,.72f);
            GUI.DrawTexture(new Rect(x-200,48,400*Mathf.Clamp01(progress/2f),4),Texture2D.whiteTexture);
            GUI.color=color;
        }
        if(ready && !Frozen){
            int row=0;
            foreach(var pair in members){
                var friend=pair.Value;
                if(pair.Key==Id || !friend.body)continue;
                int distance=Mathf.RoundToInt(Vector3.Distance(friend.body.position,local.transform.position));

                Vector3 delta=local.transform.InverseTransformDirection(friend.body.position-local.transform.position);
                string direction=Mathf.Abs(delta.x)>Mathf.Abs(delta.z) ? (delta.x>0?"derecha":"izquierda") : (delta.z>0?"adelante":"atrás");
                if(friend.label==null || friend.lastDistance!=distance || friend.lastHealth!=friend.hp ||
                    friend.lastExited!=friend.exited || friend.lastDirection!=direction){
                    string state=friend.hp==0?"Caído":friend.exited?"Salida":friend.hp+" PV";
                    friend.label=$"J{pair.Key+1}   ·   {state}   ·   {distance} m {direction}";
                    friend.lastDistance=distance;friend.lastHealth=friend.hp;
                    friend.lastExited=friend.exited;friend.lastDirection=direction;
                }
                style.normal.textColor=friend.hp==0 ? new Color(1f,.59f,.43f) : friend.exited ? new Color(.39f,.96f,.76f) : Color.white;
                GUI.Box(new Rect(12,60+row++*33,Mathf.Min(288,Screen.width-24),31),
                    friend.label,style);
            }
        }
    }
}
