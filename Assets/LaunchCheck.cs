using Coast;
using UnityEngine;
using RaceType=Coast.Event;
using static UnityEngine.Mathf;

[RequireComponent(typeof(Camera))]
public sealed class LaunchCheck : MonoBehaviour
{
    enum View { Garage,Grid,Driving,Paused,Result,Credits }
    View view,previous;
    Camera lens;
    Scenery world;
    Race race;
    Route course;
    Vehicle[] cars;
    EngineSound engine;
    Font display;
    Texture2D fade;
    GUIStyle label;
    RaceType mode;
    int cameraMode,paint,tune,reward,credits;
    bool assisted=true,muted,record;
    double steps;
    float countdown,yaw=-39,elevation=14,steering,gas,brake,lastTouch;
    bool sliding,orbiting;
    Vector2 dragFrom;
    Rect safe;
    float scale,width;
    const float H=720;
    readonly Color[] palette={new Color32(222,16,16,255),new Color32(255,182,15,255),new Color32(37,100,227,255),new Color32(234,238,245,255),new Color32(48,50,59,255)};
    static readonly Color ember=new Color32(255,92,42,255),milk=new Color32(250,249,242,255),
        fog=new Color32(194,205,217,255),ink=new Color32(7,13,20,232),clear=new Color32(13,20,29,153);
    readonly string[] names={"CIRCUIT","SPRINT","TIME TRIAL"};
    readonly string[] descriptions={"2 LAPS    /    3.50 KM","POINT TO POINT    /    1.10 KM","SOLO    /    1.75 KM"};
    readonly string[] views={"CHASE","COCKPIT","WIDE"};
    string BestKey=>"Best"+(int)mode;
    void Awake()
    {
        Application.targetFrameRate=60;
        Screen.sleepTimeout=SleepTimeout.NeverSleep;
        Input.multiTouchEnabled=true;
        lens=GetComponent<Camera>();
        lens.orthographic=false;lens.clearFlags=CameraClearFlags.SolidColor;
        lens.backgroundColor=ink;lens.nearClipPlane=.08f;lens.farClipPlane=1750;
        display=Resources.Load<Font>("Barlow");
        fade=new Texture2D(1,64,TextureFormat.RGBA32,false);
        for(int i=0;i<64;i++)fade.SetPixel(0,i,new Color(1,1,1,1-i/63f));
        fade.wrapMode=TextureWrapMode.Clamp;fade.Apply();
        paint=Clamp(PlayerPrefs.GetInt("Paint"),0,palette.Length-1);
        credits=PlayerPrefs.GetInt("Credits"); tune=Clamp(PlayerPrefs.GetInt("Tune"),0,3);
        muted=PlayerPrefs.GetInt("Mute")==1;assisted=PlayerPrefs.GetInt("Guide",1)==1;
        course=new Route(); world=new Scenery(course);
        cars=new Vehicle[4];
        cars[0]=new Vehicle(new CarKit("Italia"),palette[paint]);
        var rival=new CarKit("Rival");
        for(int i=1;i<4;i++)cars[i]=new Vehicle(rival,palette[i]);
        engine=gameObject.AddComponent<EngineSound>();engine.Init();
        Garage();
    }
    void Save()
    {
        PlayerPrefs.SetInt("Paint",paint);PlayerPrefs.SetInt("Credits",credits);
        PlayerPrefs.SetInt("Tune",tune);PlayerPrefs.SetInt("Guide",assisted?1:0);
        PlayerPrefs.SetInt("Mute",muted?1:0);PlayerPrefs.Save();
    }
    void Garage(){
        view=View.Garage;race=new Race(course,RaceType.TimeTrial);
        race.Player.distance=66;
        orbiting=false; lastTouch=Time.unscaledTime+2;
        world.sprintGate.SetActive(false);
        for(int i=1;i<4;i++)cars[i].root.gameObject.SetActive(false);
        cars[0].Sync(course,race.Player);
    }
    void StartRace(){
        Save();
        race=new Race(course,mode){assist=assisted,tune=tune};
        view=View.Grid; countdown=3; steps=0;record=false;
        world.sprintGate.SetActive(mode==RaceType.Sprint);
        for(int i=0;i<4;i++){
            cars[i].root.gameObject.SetActive(i<race.cars.Length);
            if(i<race.cars.Length)cars[i].Sync(course,race.cars[i]);
        }
    }
    void Finish(){
        view=View.Result;
        reward=mode==RaceType.TimeTrial?120:100+(4-race.place)*65;
        credits+=reward;
        float best=PlayerPrefs.GetFloat(BestKey);
        record=best<=0||race.Player.finish<best;
        if(record)PlayerPrefs.SetFloat(BestKey,(float)race.Player.finish);
        Save();
    }
    void Pause(){
        if(view==View.Grid||view==View.Driving){previous=view;view=View.Paused;}
        else if(view==View.Paused)view=previous;
        else if(view==View.Credits||view==View.Result)Garage();
    }
    void OnApplicationPause(bool paused){
        if(paused&&(view==View.Driving||view==View.Grid))Pause();
    }
    void Update(){
        safe=Screen.safeArea;
        scale=Max(.1f,Min(safe.height/H,safe.width/1200));
        width=safe.width/scale;
        if(Input.GetKeyDown(KeyCode.Escape))Pause();
        if(view==View.Garage){
            if(Input.GetKeyDown(KeyCode.Return))StartRace();
            var p=Local(Input.mousePosition);
            if(Input.GetMouseButtonDown(0)){
                orbiting=p.x>365&&p.y<559&&p.y>95;
                dragFrom=p;
            }
            if(orbiting&&Input.GetMouseButton(0)){
                yaw+=(dragFrom.x-p.x)*.36f;
                elevation=Clamp(elevation+(p.y-dragFrom.y)*.15f,4,59);
                dragFrom=p;lastTouch=Time.unscaledTime+3;
            }else if(Time.unscaledTime>lastTouch)yaw+=Time.deltaTime*6;
            if(!Input.GetMouseButton(0))orbiting=false;
        }
        if(view==View.Grid||view==View.Driving){
            if(Input.GetKeyDown(KeyCode.C))cameraMode=(cameraMode+1)%3;
            ReadInput();
            if(view==View.Grid){
                countdown-=Time.deltaTime;
                if(countdown<=0)view=View.Driving;
            }else{
                steps+=Min(.15f,Time.deltaTime);
                const double dt=1.0/60;
                while(steps>=dt){race.Step(dt,steering,gas,brake,sliding);steps-=dt;}
                for(int i=0;i<race.cars.Length;i++){
                    var c=race.cars[i];
                    bool visible=i==0||c.finish==0;
                    if(visible&&i!=0){
                        double delta=c.distance-race.Player.distance;
                        delta-=System.Math.Round(delta/course.length)*course.length;
                        visible=delta>-24&&delta<235;
                    }
                    if(cars[i].root.gameObject.activeSelf!=visible)cars[i].root.gameObject.SetActive(visible);
                    if(visible)cars[i].Sync(course,c);
                }
                if(race.Player.finish>0)Finish();
            }
        }
        engine.Set(race.Player,!muted&&(view==View.Driving||view==View.Grid));
    }
    Vector2 Local(Vector2 p)=>new Vector2((p.x-safe.x)/scale,(safe.center.y-p.y)/scale+H/2);
    Rect Left=>new Rect(28,527,146,144);
    Rect Right=>new Rect(186,527,146,144);
    Rect Gas=>new Rect(width-155,479,126,192);
    Rect Brake=>new Rect(width-303,534,133,137);
    Rect Slide=>new Rect(width-295,430,115,83);
    void ReadInput(){
        steering=(Input.GetKey(KeyCode.A)||Input.GetKey(KeyCode.LeftArrow)?-1:0)+(Input.GetKey(KeyCode.D)||Input.GetKey(KeyCode.RightArrow)?1:0);
        gas=Input.GetKey(KeyCode.W)||Input.GetKey(KeyCode.UpArrow)?1:0;
        brake=Input.GetKey(KeyCode.S)||Input.GetKey(KeyCode.DownArrow)?1:0;
        sliding=Input.GetKey(KeyCode.Space);
        void Finger(Vector2 p){
            if(Left.Contains(p))steering=-1;
            if(Right.Contains(p))steering=1;
            if(Gas.Contains(p))gas=1;
            if(Brake.Contains(p))brake=1;
            if(Slide.Contains(p))sliding=true;
        }
        if(Input.touchCount==0&&Input.GetMouseButton(0))Finger(Local(Input.mousePosition));
        for(int i=0;i<Input.touchCount;i++){
            Touch t=Input.GetTouch(i);
            if(t.phase!=TouchPhase.Canceled&&t.phase!=TouchPhase.Ended)Finger(Local(t.position));
        }
        if(brake>0)gas=0;
    }
    void LateUpdate(){
        var root=cars[0].root;
        Vector3 center=root.position;
        lens.nearClipPlane=.08f;
        if(view==View.Garage||view==View.Credits||view==View.Result){
            float theta=view==View.Result?142+yaw*.1f:yaw;
            Quaternion orbit=Quaternion.Euler(-elevation,theta,0);
            lens.fieldOfView=31;
            transform.position=center+Vector3.up*.62f+orbit*Vector3.forward*6.85f;
            transform.LookAt(center+Vector3.up*.57f);
            transform.position-=transform.right*(view==View.Result?1.18f:1.01f);
        }else if(cameraMode==1){
            lens.fieldOfView=68;lens.nearClipPlane=.034f;
            transform.SetPositionAndRotation(root.TransformPoint(-.32f,1.045f,-.18f),root.rotation*Quaternion.Euler(6,0,0));
        }else{
            bool wide=cameraMode==2;
            lens.fieldOfView=(wide?55:47)+Min(8,(float)race.Player.speed*.15f);
            float heading=(float)(course.Heading(race.Player.distance)+race.Player.angle*.77+race.Player.slip*.34)*Rad2Deg;
            Vector3 ahead=Quaternion.Euler(0,heading,0)*Vector3.forward;
            Vector3 eye=center-ahead*(wide?8.7f:6.65f)+Vector3.up*(wide?3.62f:2.22f);
            transform.position=eye;
            transform.LookAt(center+ahead*5.7f+Vector3.up*(wide?.56f:.79f));
        }
        world.Follow(transform.position);
    }

    void Box(Rect r,Color c,Texture t=null){
        GUI.color=c; GUI.DrawTexture(r,t==null?Texture2D.whiteTexture:t); GUI.color=Color.white;
    }
    void Text(Rect r,string value,int size,Color color,TextAnchor align=TextAnchor.MiddleCenter){
        label.alignment=align;label.fontSize=size;label.normal.textColor=color;
        GUI.Label(r,value,label);
    }
    void LeftText(float x,float y,float w,float h,string str,int size,Color c)=>Text(new Rect(x,y,w,h),str,size,c,TextAnchor.MiddleLeft);
    bool Button(Rect r,string title,bool hot=false,int size=26){
        Box(r,hot?ember:ink);
        Text(r,title,size,milk);
        return GUI.Button(r,GUIContent.none,GUIStyle.none);
    }
    static string Clock(double t)=>$"{(int)t/60:00}:{(int)t%60:00}.{(int)(t*100)%100:00}";
    void OnGUI(){
        if(race==null||scale<=0)return;
        if(label==null)label=new GUIStyle(GUI.skin.label){font=display,padding=new RectOffset(),wordWrap=false,clipping=TextClipping.Clip};
        var saved=GUI.matrix;
        GUI.matrix=Matrix4x4.TRS(new Vector3(safe.x,Screen.height-safe.center.y-scale*H/2,0),Quaternion.identity,new Vector3(scale,scale,1));
        if(view==View.Garage)GaragePanel();
        else if(view==View.Credits)CreditsPanel();
        else if(view==View.Result)Results();
        else if(view==View.Paused){
            Box(new Rect(-200,-200,width+400,H+400),clear);
            Text(new Rect(0,140,width,95),"PAUSED",78,milk);
            if(Button(new Rect(width/2-162,265,324,78),"RESUME",true))Pause();
            if(Button(new Rect(width/2-162,354,324,78),"RESTART"))StartRace();
            if(Button(new Rect(width/2-162,443,324,78),"GARAGE"))Garage();
        }else RacePanel();
        GUI.matrix=saved;
    }
    void GaragePanel(){
        Box(new Rect(-200,424,width+400,296),ink,fade);
        Box(new Rect(27,28,245,62),ink);
        Box(new Rect(27,28,8,62),ember);
        LeftText(50,22,226,70,"APEX  /  COAST",38,milk);
        if(Button(new Rect(width-148,28,120,54),"CREDITS",false,22))view=View.Credits;
        if(Button(new Rect(width-315,28,155,54),muted?"SOUND OFF":"SOUND ON",false,22)){muted=!muted;Save();}
        Box(new Rect(27,127,317,380),ink);
        LeftText(48,141,250,35,"01     /     OPEN TOP",21,ember);
        LeftText(46,173,290,75,"FERRARI 458",54,milk);
        for(int i=0;i<palette.Length;i++){
            var chip=new Rect(49+i*56,267,45,43);
            if(i==paint)Box(new Rect(chip.x-3,chip.y-3,51,49),milk);
            Box(chip,palette[i]);
            if(GUI.Button(chip,GUIContent.none,GUIStyle.none)){paint=i;cars[0].Paint(palette[paint]);Save();}
        }
        LeftText(49,324,272,39,"TUNE  "+tune+" / 3       "+credits+" CR",23,fog);
        int cost=(tune+1)*150;
        if(Button(new Rect(48,373,274,53),tune>=3?"FULLY TUNED":"UPGRADE    /    "+cost+" CR",tune<3&&credits>=cost,22)&&tune<3&&credits>=cost){
            credits-=cost;tune++;Save();
        }
        if(Button(new Rect(48,436,274,51),assisted?"STEER ASSIST    ON":"STEER ASSIST    OFF",false,21)){assisted=!assisted;Save();}
        Text(new Rect(362,518,width-380,44),"DRAG TO ROTATE",19,milk);
        float w=(width-380)/3;
        for(int i=0;i<3;i++){
            Rect r=new Rect(27+i*w,581,w-10,107);
            Box(r,ink);if((int)mode==i)Box(new Rect(r.x,r.y,r.width,5),ember);
            LeftText(r.x+18,r.y+10,r.width-22,48,names[i],32,milk);
            LeftText(r.x+18,r.y+54,r.width-22,36,descriptions[i],19,fog);
            if(GUI.Button(r,GUIContent.none,GUIStyle.none))mode=(RaceType)i;
        }
        if(Button(new Rect(width-345,581,317,107),"RACE     >",true,43))StartRace();
    }
    void CreditsPanel(){
        Box(new Rect(-200,-200,width+400,H+400),ink);
        string[] lines={"458 Italia by vicent091036    /    CC BY 4.0","Adapted geometry, materials and moving wheels via the three.js example.",
            "Poly Haven    /    CC0 panoramas and ground textures","Barlow Condensed by Jeremy Tribby    /    SIL OFL 1.1",
            "Independent prototype. No manufacturer endorsement."};
        Text(new Rect(0,83,width,84),"APEX COAST    /    0.2",52,milk);
        for(int i=0;i<lines.Length;i++) Text(new Rect(0,185+50*i,width,50),lines[i],27,fog);
        if(Button(new Rect(width*.5f-320,477,302,63),"MODEL SOURCE"))Application.OpenURL("https://threejs.org/examples/webgl_materials_car.html");
        if(Button(new Rect(width*.5f+18,477,302,63),"CC BY 4.0"))Application.OpenURL("https://creativecommons.org/licenses/by/4.0/");
        if(Button(new Rect(width*.5f-150,577,300,68),"BACK",true))Garage();
    }
    void Pedal(Rect r,string str,bool held,int size){
        Box(r,held?ember:clear);
        Box(new Rect(r.x,r.yMax-5,r.width,5),held?milk:ember);
        Text(r,str,size,milk);
    }
    void RacePanel(){
        var p=race.Player;
        Box(new Rect(23,21,340,87),ink);
        LeftText(42,21,140,83,mode==RaceType.TimeTrial?"SOLO":race.place+" / 4",44,milk);
        LeftText(183,26,168,32,mode==RaceType.Circuit?"LAP   "+(p.distance<course.length?1:2)+" / 2":names[(int)mode],23,ember);
        LeftText(183,54,171,43,Clock(race.time),32,milk);
        Box(new Rect(23,108,340,5),clear);
        Box(new Rect(23,108,340*Clamp01((float)(p.distance/race.goal)),5),ember);
        if(Button(new Rect(width-275,21,162,68),views[cameraMode],false,22))cameraMode=(cameraMode+1)%3;
        if(Button(new Rect(width-101,21,77,68),"II",false,34))Pause();
        Pedal(Left,"<",steering<0,63);Pedal(Right,">",steering>0,63);
        Pedal(Gas,"GAS",gas>0,37);Pedal(Brake,"BRAKE",brake>0,28);Pedal(Slide,"DRIFT",sliding,23);
        float mid=width*.5f;
        Box(new Rect(mid-117,590,234,92),ink);
        Text(new Rect(mid-110,581,125,99),RoundToInt((float)p.speed*3.6f).ToString(),66,milk);
        LeftText(mid+25,594,91,38,"GEAR "+p.gear,24,ember);
        LeftText(mid+25,628,90,38,"KM/H",22,fog);
        Box(new Rect(mid-117,678,234*(float)(p.rpm/9000),5),ember);
        if(view==View.Grid||race.time<.72){
            Text(new Rect(0,141,width,165),view==View.Grid?CeilToInt(countdown).ToString():"GO",130,milk);
            Box(new Rect(mid-282,332,564,53),ink);
            Text(new Rect(mid-282,332,564,53),"HOLD GAS     /     BRAKE BEFORE BENDS",25,milk);
        }else{
            double limit=course.Limit(p.distance+7,10.4);
            double bend=course.Curve(p.distance+System.Math.Max(16,p.speed*.85));
            string cue=p.speed>limit+1?"BRAKE":System.Math.Abs(bend)>.006?(bend<0?"<    LEFT":"RIGHT    >"):"";
            if(cue!=""){
                Rect r=new Rect(mid-90,33,180,55);Box(r,cue=="BRAKE"?ember:ink);Text(r,cue,28,milk);
            }
        }
    }
    void Results(){
        Box(new Rect(32,115,379,479),ink);
        LeftText(59,147,331,50,names[(int)mode]+"    /    FINISH",27,ember);
        LeftText(59,195,330,86,mode==RaceType.TimeTrial?"COMPLETE":"PLACE   "+race.place+" / 4",59,milk);
        LeftText(59,290,330,52,Clock(race.Player.finish),44,milk);
        LeftText(59,345,340,44,record?"PERSONAL BEST":"BEST    "+Clock(PlayerPrefs.GetFloat(BestKey)),25,fog);
        LeftText(59,394,330,42,"+ "+reward+" CR",30,ember);
        if(Button(new Rect(57,474,139,72),"GARAGE"))Garage();
        if(Button(new Rect(207,474,177,72),"RACE AGAIN",true))StartRace();
    }
}
