using Coast;
using UnityEngine;
using RaceType=Coast.Event;
using static UnityEngine.Mathf;

[RequireComponent(typeof(Camera))]
public sealed class LaunchCheck : MonoBehaviour
{
    enum View { Garage,Grid,Driving,Paused,Result,Credits,Options }
    View view,previous;
    Camera lens;
    Scenery world;
    DrivingLine drivingLine;
    bool guideVisible,lookAhead,lookingBack;
    int skill;
    const int Splits=100;
    readonly float[] splits=new float[Splits+1], bestSplits=new float[Splits+1];
    int split;
    bool hasTrace;
    float deltaTime;
    readonly string[] levels={"CLUB","SPORT","PRO"};
    readonly Color mint=new Color32(58,230,193,255);
    readonly Color amber=new Color32(255,190,49,255);
    int arrowId=-1,arrowDir;
    float lensSpeed;
    Rect Rear=>new Rect(width-275,101,251,58);
    Race race;
    WheelTrial wheelTrial;
    bool useWheels = true;
    Route course;
    Vehicle[] cars;
    EngineSound engine;
    Font display;
    Texture2D fade;
    GUIStyle label;
    RaceType mode;
    int cameraMode,paint,tune,reward,credits;
    bool muted,record;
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
    readonly string[] views={"BUMPER","CHASE","COCKPIT","WIDE"};
    string BestKey=>(wheelTrial==null?"Best":"WheelBest")+(int)mode;
    string TraceKey=>wheelTrial==null?"Trace":"WheelTrace";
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
        muted=PlayerPrefs.GetInt("Mute")==1;
        useWheels=PlayerPrefs.GetInt("WheelTrial",1)==1; mode=RaceType.TimeTrial;
        LoadControls();course=new Route(); world=new Scenery(course);drivingLine=new DrivingLine(course);
        cars=new Vehicle[4];
        cars[0]=new Vehicle(new CarKit("Italia"),palette[paint]);
        var rival=new CarKit("Rival");
        for(int i=1;i<4;i++)cars[i]=new Vehicle(rival,palette[i]);
        engine=gameObject.AddComponent<EngineSound>();engine.Init();
        Garage();
    }
    void Save()
    {
        SaveControls();PlayerPrefs.SetInt("WheelTrial",useWheels?1:0);PlayerPrefs.SetInt("Paint",paint);PlayerPrefs.SetInt("Credits",credits);
        PlayerPrefs.SetInt("Tune",tune);
        PlayerPrefs.SetInt("Mute",muted?1:0);PlayerPrefs.Save();
    }
    void ReleaseTrial(){wheelTrial?.Dispose();wheelTrial=null;}
    void OnDestroy(){ReleaseTrial();}
    void Garage(){
        ReleaseTrial();
        view=View.Garage;race=new Race(course,RaceType.TimeTrial);
        race.Player.distance=66;
        orbiting=false; lastTouch=Time.unscaledTime+2;
        world.sprintGate.SetActive(false);
        for(int i=1;i<4;i++)cars[i].root.gameObject.SetActive(false);
        cars[0].Sync(course,race.Player);
    }
    void StartRace(){
        Save();
        ReleaseTrial();
        race=new Race(course,mode){tune=tune};
        if(useWheels&&mode==RaceType.TimeTrial)wheelTrial=new WheelTrial(course,tune);
        SetupDriving();view=View.Grid; countdown=3; steps=0;record=false;
        split=0;hasTrace=false;
        if(mode==RaceType.TimeTrial){
            float best=PlayerPrefs.GetFloat(BestKey);
            hasTrace=best>0&&PlayerPrefs.GetFloat(TraceKey+"100")==best;
            if(hasTrace)for(int i=1;i<=Splits;i++)bestSplits[i]=PlayerPrefs.GetFloat(TraceKey+i);
        }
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
        if(record){
            PlayerPrefs.SetFloat(BestKey,(float)race.Player.finish);
            if(mode==RaceType.TimeTrial){
                splits[Splits]=(float)race.Player.finish;
                for(int i=1;i<=Splits;i++)PlayerPrefs.SetFloat(TraceKey+i,splits[i]);
            }
        }
        Save();
    }
    void Pause(){
        if(view==View.Options){ApplyOptions();return;}
        if(view==View.Grid||view==View.Driving){previous=view;view=View.Paused;lookingBack=false;arrowId=stickId=-1;}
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
        if(scheme==Scheme.Tilt)
            tilt=Lerp(tilt,(float)Race.Axis((Input.acceleration.x-neutral)*(flipTilt?-2.45:2.45),.07,1),1-Exp(-18*Time.unscaledDeltaTime));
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
            if(Input.GetKeyDown(KeyCode.C))CameraNext();
            ReadInput();
            if(view==View.Grid){
                countdown-=Time.deltaTime;
                if(countdown<=0)view=View.Driving;
            }else{
                steps+=Min(.15f,Time.deltaTime);
                const double dt=1.0/60;
                while(steps>=dt){
                    double old=race.Player.distance;
                    if(wheelTrial==null)race.Step(dt,steering,gas,brake,sliding);
                    else
                    {
                        wheelTrial.Step(race.Player,steering,gas,brake,sliding,scheme==Scheme.Buttons,response);
                        race.time+=dt;
                        double now=race.Player.distance;
                        if(now>=race.goal && now>old)
                            race.Player.finish=race.time-dt*(now-race.goal)/(now-old);
                    }
                    steps-=dt;
                    if(mode==RaceType.TimeTrial&&split<Splits){
                        double now=race.Player.distance;
                        double gate=(split+1)*race.goal/Splits;
                        if(now>=gate&&now>old){
                            split++;
                            splits[split]=(float)(race.time-dt*(now-gate)/(now-old));
                            deltaTime=splits[split]-bestSplits[split];
                        }
                    }
                }
                for(int i=0;i<race.cars.Length;i++){
                    var c=race.cars[i];
                    bool visible=i==0||c.finish==0;
                    if(visible&&i!=0){
                        double delta=c.distance-race.Player.distance;
                        delta-=System.Math.Round(delta/course.length)*course.length;
                        visible=lookingBack?delta>-235&&delta<24:delta>-24&&delta<235;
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
    enum Scheme { Buttons,Stick,Tilt }
    Scheme scheme;
    View returnView;
    bool autoGas,brakingAid,flipTilt;
    float response,guideSize,padScale,inset,lift,neutral,tilt;
    int stickId=-1,lastCamera=-1;
    Vector2 stickBase;
    float cameraYaw,cameraPitch;
    Texture2D circle;
    readonly string[] layouts={"BUTTONS","JOYSTICK","TILT"};
    void LoadControls(){
        guideVisible=PlayerPrefs.GetInt("RacingLine",1)==1;
        lookAhead=PlayerPrefs.GetInt("CornerViewV5",0)==1;
        skill=Clamp(PlayerPrefs.GetInt("Opponents",1),0,2);
        scheme=(Scheme)Clamp(PlayerPrefs.GetInt("Scheme"),0,2);
        if(scheme==Scheme.Tilt&&!SystemInfo.supportsAccelerometer)scheme=Scheme.Buttons;
        cameraMode=Clamp(PlayerPrefs.GetInt("View03"),0,3);
        response=Clamp(PlayerPrefs.GetFloat("Response",1),.65f,1.5f);
        guideSize=Clamp01(PlayerPrefs.GetFloat("RoadFollowV5",0));
        padScale=Clamp(PlayerPrefs.GetFloat("PadSize",1),.8f,1.25f);
        inset=Clamp(PlayerPrefs.GetFloat("Inset",24),4,110);
        lift=Clamp(PlayerPrefs.GetFloat("Lift",30),4,120);
        autoGas=PlayerPrefs.GetInt("Cruise")==1;
        brakingAid=PlayerPrefs.GetInt("BrakeAid",1)==1;
        flipTilt=PlayerPrefs.GetInt("Invert")==1;
        neutral=PlayerPrefs.GetFloat("Level");
        circle=new Texture2D(96,96,TextureFormat.RGBA32,true);
        for(int y=0;y<96;y++)for(int x=0;x<96;x++)
            circle.SetPixel(x,y,new Color(1,1,1,Clamp01(47.5f-Vector2.Distance(new Vector2(x,y),Vector2.one*47.5f))));
        circle.Apply();
    }
    void SaveControls(){
        PlayerPrefs.SetInt("RacingLine",guideVisible?1:0);
        PlayerPrefs.SetInt("CornerViewV5",lookAhead?1:0);
        PlayerPrefs.SetInt("Opponents",skill);
        PlayerPrefs.SetInt("Scheme",(int)scheme);PlayerPrefs.SetInt("View03",cameraMode);
        PlayerPrefs.SetFloat("Response",response);PlayerPrefs.SetFloat("RoadFollowV5",guideSize);
        PlayerPrefs.SetFloat("PadSize",padScale);PlayerPrefs.SetFloat("Inset",inset);PlayerPrefs.SetFloat("Lift",lift);
        PlayerPrefs.SetInt("Cruise",autoGas?1:0);PlayerPrefs.SetInt("BrakeAid",brakingAid?1:0);
        PlayerPrefs.SetInt("Invert",flipTilt?1:0);PlayerPrefs.SetFloat("Level",neutral);
    }
    void SetupDriving(){
        race.assist=guideSize>0;race.aid=guideSize;race.sensitivity=response;race.brakeHelp=brakingAid;
        race.difficulty=skill;race.progressiveButtons=scheme==Scheme.Buttons;arrowId=stickId=-1;steering=0;lastCamera=-1;lookingBack=false;
    }
    void Settings(){
        returnView=view;view=View.Options;stickId=-1;
    }
    void ApplyOptions(){
        view=returnView;SetupDriving();Save();
    }
    void CameraNext(){
        cameraMode=(cameraMode+1)%4;
        PlayerPrefs.SetInt("View03",cameraMode);
    }
    Rect Pad(float x,float y,float w,float h,bool right=false){
        float margin=Min(inset,width*.5f-129-318*padScale);
        return new Rect(right?width-margin-(x+w)*padScale:margin+x*padScale,
            H-lift-(y+h)*padScale,w*padScale,h*padScale);
    }
    Rect Left=>Pad(0,0,154,154);
    Rect Right=>Pad(164,0,154,154);
    Rect Gas=>Pad(0,0,143,204,true);
    Rect Brake=>Pad(158,0,138,143,true);
    Rect Slide=>Pad(158,156,138,86,true);
    Vector2 StickHome=>Pad(0,0,274,195).center;
    void ReadInput(){
        steering=(Input.GetKey(KeyCode.A)||Input.GetKey(KeyCode.LeftArrow)?-1:0)+(Input.GetKey(KeyCode.D)||Input.GetKey(KeyCode.RightArrow)?1:0);
        gas=autoGas||Input.GetKey(KeyCode.W)||Input.GetKey(KeyCode.UpArrow)?1:0;
        brake=Input.GetKey(KeyCode.S)||Input.GetKey(KeyCode.DownArrow)?1:0;
        sliding=Input.GetKey(KeyCode.Space);
        if(scheme==Scheme.Tilt&&steering==0)steering=tilt;
        lookingBack=Input.GetKey(KeyCode.R);
        bool active=false,arrowHeld=false;
        int newArrow=-1,newDirection=0;
        void Finger(Vector2 p,int id,bool began){
            if(Rear.Contains(p)&&id!=arrowId&&id!=stickId){lookingBack=true;return;}
            if(scheme==Scheme.Stick){
                if(began&&stickId==-1&&p.x<width*.47f&&p.y>H*.47f){
                    stickId=id;
                    stickBase=Vector2.Distance(p,StickHome)<105*padScale?StickHome:p;
                    stickBase.x=Clamp(stickBase.x,92*padScale,width*.44f);
                    stickBase.y=Clamp(stickBase.y,365,H-90*padScale);
                }
                if(stickId==id){
                    active=true;
                    steering=(float)Race.Axis((p.x-stickBase.x)/(89*padScale),.045,1);
                    return;
                }
            }else if(scheme==Scheme.Buttons){
                // Keep the steering thumb captured through vertical drift. Sliding across
                // the seam reverses lock. A second tap takes priority regardless of touch order.
                float seam=(Left.xMax+Right.x)*.5f;
                if(id==arrowId){
                    arrowHeld=true;
                    if(Abs(p.x-seam)>9*padScale)arrowDir=p.x<seam?-1:1;
                    return;
                }
                if(p.y>=Left.y-45&&p.x>=Left.x-54&&p.x<Right.xMax+42){
                    if(began||newArrow==-1){
                        newArrow=id;newDirection=p.x<seam?-1:1;
                        if(began)arrowHeld=false;
                    }
                    if(began)arrowId=-1;
                    return;
                }
            }
            if(p.x>=Gas.x-7&&p.y>=Gas.y-22)gas=1;
            else if(p.x>=Brake.x-20&&p.y>=Brake.y-8)brake=1;
            else if(Slide.Contains(p))sliding=true;
        }
        if(Input.touchCount==0&&Input.GetMouseButton(0))Finger(Local(Input.mousePosition),-2,Input.GetMouseButtonDown(0));
        for(int i=0;i<Input.touchCount;i++){
            Touch t=Input.GetTouch(i);
            if(t.phase!=TouchPhase.Canceled&&t.phase!=TouchPhase.Ended)Finger(Local(t.position),t.fingerId,t.phase==TouchPhase.Began);
        }
        if(!active)stickId=-1;
        if(!arrowHeld){arrowId=newArrow;arrowDir=newDirection;}
        if(arrowId!=-1)steering=arrowDir;
        if(brake>0)gas=0;
    }
    void DriveCamera(Transform root){
        var c=race.Player;
        bool bumper=cameraMode==0, cockpit=cameraMode==2,wide=cameraMode==3;
        float road=(float)course.Heading(c.distance)*Rad2Deg;
        float body=road+(float)(c.angle+c.slip+c.rotation)*Rad2Deg;
        float target=body-(float)c.slip*(bumper?.68f:.3f)*Rad2Deg;
        if(wheelTrial==null&&lookAhead&&!cockpit&&c.skidTime<=0){
            float upcoming=(float)course.Heading(c.distance+8+c.speed*.52)*Rad2Deg;
            target+=Clamp(DeltaAngle(road,upcoming)*.34f,-7,7)*Clamp01((float)c.speed/18);
        }
        float pitch=bumper?2.35f+(float)c.pitch*.25f:cockpit?6:0;
        if(lastCamera!=cameraMode){
            cameraYaw=target;cameraPitch=pitch;lastCamera=cameraMode;lensSpeed=(float)c.speed;
        }
        float dt=Min(.08f,Time.deltaTime);
        cameraYaw=LerpAngle(cameraYaw,target,1-Exp(-(bumper?19:cockpit?26:10)*dt));
        cameraPitch=Lerp(cameraPitch,pitch,1-Exp(-9*dt));
        lensSpeed=Lerp(lensSpeed,(float)c.speed,1-Exp(-4*dt));
        float pace=SmoothStep(0,1,lensSpeed/62);
        Vector3 Mount(float height,float offset){
            Vector3 position=root.position+Vector3.up*height+root.forward*offset;
            Vector3 right=Quaternion.Euler(0,road,0)*Vector3.right;
            float lateral=(float)c.lane+Vector3.Dot(position-root.position,right);
            return position+right*(Clamp(lateral,-9.24f,9.24f)-lateral);
        }
        if(lookingBack){
            transform.SetPositionAndRotation(Mount(1.32f,-2.42f),Quaternion.Euler(4,body+180,0));
            lens.fieldOfView=65;
        }else if(bumper){
            // Mount to the nose independently of sight direction. Contain the lens
            // inside the guardrail even when a collision spins the body sideways.
            Vector3 sensor=Mount(1.03f,2.38f);
            transform.SetPositionAndRotation(sensor,Quaternion.Euler(cameraPitch,cameraYaw,0));
            lens.fieldOfView=55+10*pace;lens.nearClipPlane=.072f;
        }else if(cockpit){
            lens.fieldOfView=68;lens.nearClipPlane=.034f;
            transform.SetPositionAndRotation(root.TransformPoint(-.32f,1.045f,-.18f),root.rotation*Quaternion.Euler(6,0,0));
        }else{
            lens.fieldOfView=(wide?55:47)+8*pace;
            Vector3 ahead=Quaternion.Euler(0,cameraYaw,0)*Vector3.forward;
            Vector3 eye=root.position-ahead*(wide?8.7f:6.65f)+Vector3.up*(wide?3.62f:2.22f);
            transform.position=eye;
            transform.LookAt(root.position+ahead*5.7f+Vector3.up*(wide?.56f:.79f));
        }
    }
    void SteeringUI(){
        if(scheme==Scheme.Buttons){
            Pedal(Left,"<",steering<0,63);Pedal(Right,">",steering>0,63);
        }else if(scheme==Scheme.Stick){
            Vector2 o=stickId==-1?StickHome:stickBase;
            float d=padScale*97;
            Box(new Rect(o.x-d,o.y-d,d*2,d*2),clear,circle);
            Box(new Rect(o.x-d,o.y-2,d*2,4),fog);
            Box(new Rect(o.x+steering*d*.77f-d*.36f,o.y-d*.36f,d*.72f,d*.72f),stickId==-1?milk:ember,circle);
        }else{
            var r=Pad(0,0,253,87);
            Box(r,clear);Text(r,"TILT",22,milk);
            Box(new Rect(r.center.x+steering*r.width*.45f-6,r.yMax-14,12,12),ember,circle);
        }
        Pedal(Gas,autoGas?"AUTO":"GAS",gas>0,34);Pedal(Brake,"BRAKE",brake>0,28);Pedal(Slide,"DRIFT",sliding,23);
    }
    void Adjust(float x,float y,string title,ref float value,float min,float max,float delta,bool percent=true){
        LeftText(x,y,226,60,title,23,fog);
        if(Button(new Rect(x+231,y,60,60),"-",false,37))value=Max(min,value-delta);
        if(Button(new Rect(x+402,y,60,60),"+",false,33))value=Min(max,value+delta);
        if(value<.001f)value=0;
        Text(new Rect(x+292,y,108,60),percent?RoundToInt(value*100)+"%":RoundToInt(value).ToString(),25,milk);
    }
    void OptionsPanel(){
        Box(new Rect(-400,-200,width+800,H+400),new Color(.027f,.043f,.063f,.97f));
        float x=width/2-514, b=x+557;
        LeftText(x,17,500,72,"DRIVING SETTINGS",46,milk);
        if(Button(new Rect(b+230,23,232,62),"DONE",true,29))ApplyOptions();
        for(int i=0;i<3;i++){
            if(Button(new Rect(x+344*i,108,331,70),layouts[i],(int)scheme==i,29)
                &&(i!=2||SystemInfo.supportsAccelerometer))scheme=(Scheme)i;
        }
        Adjust(x,213,"SENSITIVITY",ref response,.65f,1.5f,.05f);
        Adjust(x,290,"ROAD FOLLOWING",ref guideSize,0,1,.1f);
        Adjust(b,213,"BUTTON SIZE",ref padScale,.8f,1.25f,.05f);
        Adjust(b,290,"SIDE INSET",ref inset,4,110,10,false);
        Adjust(b,367,"RAISE CONTROLS",ref lift,4,120,10,false);
        if(Button(new Rect(x,367,226,60),autoGas?"AUTO GAS    ON":"AUTO GAS    OFF",autoGas,21))autoGas=!autoGas;
        if(Button(new Rect(x+236,367,226,60),brakingAid?"BRAKE ASSIST    ON":"BRAKE ASSIST    OFF",brakingAid,21))brakingAid=!brakingAid;
        if(Button(new Rect(x,449,462,60),"CAMERA     /     "+views[cameraMode]))CameraNext();
        if(Button(new Rect(b,449,462,60),muted?"SOUND    OFF":"SOUND    ON"))muted=!muted;
        if(Button(new Rect(x,524,227,58),guideVisible?"LINE    ON":"LINE    OFF",guideVisible,22))guideVisible=!guideVisible;
        if(Button(new Rect(x+236,524,226,58),lookAhead?"LOOK AHEAD    ON":"LOOK AHEAD    OFF",lookAhead,21))lookAhead=!lookAhead;
        if(Button(new Rect(b,524,462,58),"RIVALS     /     "+levels[skill],false,24))skill=(skill+1)%3;
        if(scheme==Scheme.Tilt){
            if(Button(new Rect(x,600,227,60),"SET NEUTRAL"))neutral=Input.acceleration.x;
            if(Button(new Rect(x+236,600,226,60),flipTilt?"INVERTED":"INVERT",flipTilt))flipTilt=!flipTilt;
            Box(new Rect(b,626,462,6),fog);
            Box(new Rect(b+215+tilt*213,613,32,32),ember,circle);
            LeftText(x,659,1010,56,"Hold the phone at your normal driving angle, then tap SET NEUTRAL.",23,milk);
        }else{
            LeftText(x,593,1020,56,scheme==Scheme.Stick?"Drag horizontally on the lower left. A wider movement increases steering.":"Hold an arrow to turn, or tap briefly to make a small correction.",26,milk);
            LeftText(x,652,1020,56,!SystemInfo.supportsAccelerometer?"Tilt unavailable on this device.":"Set steering assist to 0% for manual steering. Brake assist slows the car into bends.",23,fog);
        }
    }
    void LateUpdate(){
        var root=cars[0].root;
        Vector3 center=root.position;
        lens.nearClipPlane=.08f;
        if(view==View.Garage||view==View.Credits||view==View.Result||(view==View.Options&&returnView==View.Garage)){
            float theta=view==View.Result?142+yaw*.1f:yaw;
            Quaternion orbit=Quaternion.Euler(-elevation,theta,0);
            lens.fieldOfView=31;
            transform.position=center+Vector3.up*.62f+orbit*Vector3.forward*6.85f;
            transform.LookAt(center+Vector3.up*.57f);
            transform.position-=transform.right*(view==View.Result?1.18f:1.01f);
        }else DriveCamera(root);
        world.Follow(transform.position);
        drivingLine.Show(race,guideVisible&&!lookingBack&&(view==View.Driving||view==View.Grid));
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
        if(view==View.Options)OptionsPanel();
        else if(view==View.Garage)GaragePanel();
        else if(view==View.Credits)CreditsPanel();
        else if(view==View.Result)Results();
        else if(view==View.Paused){
            Box(new Rect(-200,-200,width+400,H+400),clear);
            Text(new Rect(0,140,width,95),"PAUSED",78,milk);
            if(Button(new Rect(width/2-162,265,324,78),"RESUME",true))Pause();
            if(Button(new Rect(width/2-162,354,324,78),"RESTART"))StartRace();
            if(Button(new Rect(width/2-162,532,324,78),"SETTINGS"))Settings();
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
        if(Button(new Rect(width-315,28,155,54),"SETTINGS",true,22))Settings();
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
        if(Button(new Rect(48,436,274,53),"VIEW    /    "+views[cameraMode],false,22))CameraNext();
        Text(new Rect(362,505,width-380,34),"DRAG TO ROTATE",19,milk);
        if(mode==RaceType.TimeTrial){
            if(Button(new Rect(width-345,529,317,44),useWheels?"HANDLING  /  WHEEL TRIAL":"HANDLING  /  ORIGINAL",useWheels,20)){useWheels=!useWheels;Save();}
        }else Text(new Rect(width-345,529,317,44),"WHEEL TRIAL IN TIME TRIAL",18,fog);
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
            "Wheel physics adapted from Adrian Ilisescu (MIT).","Independent prototype. No manufacturer endorsement."};
        Text(new Rect(0,83,width,84),"APEX COAST    /    0.6 TEST",52,milk);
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
    void Radar(){
        if(mode==RaceType.TimeTrial){
            if(hasTrace&&split>0){
                Box(new Rect(23,119,225,51),ink);
                Text(new Rect(23,119,225,51),"VS BEST    "+deltaTime.ToString("+0.00;-0.00;0.00")+" s",24,deltaTime<=0?mint:amber);
            }
            return;
        }
        float x=100,y=202;
        bool visible=false;
        for(int i=1;i<race.cars.Length;i++){
            var rival=race.cars[i];
            float dz=(float)race.Gap(race.Player,rival);
            if(rival.finish>0||Abs(dz)>15)continue;
            if(!visible){
                visible=true;
                Box(new Rect(x-74,y-74,148,148),clear,circle);
                Box(new Rect(x-52,y-1,104,2),clear);
                Box(new Rect(x-5,y-10,10,20),milk);
            }
            float dx=(float)(rival.lane-race.Player.lane);
            Vector2 offset=Vector2.ClampMagnitude(new Vector2(dx*6,-dz*4.3f),59);
            Box(new Rect(x+offset.x-5,y+offset.y-10,10,20),Abs(dz)<4.8f&&Abs(dx)<3.5f?ember:amber);
        }
    }
    void RacePanel(){
        var p=race.Player;
        Box(new Rect(23,21,340,87),ink);
        LeftText(42,21,140,83,mode==RaceType.TimeTrial?"SOLO":race.place+" / 4",44,milk);
        LeftText(183,26,168,32,mode==RaceType.Circuit?"LAP   "+(p.distance<course.length?1:2)+" / 2":names[(int)mode],23,ember);
        LeftText(183,54,171,43,Clock(race.time),32,milk);
        Box(new Rect(23,108,340,5),clear);
        Box(new Rect(23,108,340*Clamp01((float)(p.distance/race.goal)),5),ember);
        if(Button(new Rect(width-275,21,162,68),views[cameraMode],false,22))CameraNext();
        if(Button(new Rect(width-101,21,77,68),"II",false,34))Pause();
        Pedal(Rear,"HOLD   /   REAR",lookingBack,22);
        SteeringUI();
        Radar();
        float mid=width*.5f;
        Box(new Rect(mid-117,590,234,92),ink);
        Text(new Rect(mid-110,581,125,99),RoundToInt((float)p.speed*3.6f).ToString(),66,milk);
        LeftText(mid+25,594,91,38,"GEAR "+p.gear,24,ember);
        LeftText(mid+25,628,90,38,"KM/H",22,fog);
        Box(new Rect(mid-117,678,234*Clamp01((float)(p.rpm/9000)),5),p.rpm>8300?milk:ember);
        if(p.draft>.12&&p.speed>14){
            Box(new Rect(mid-80,489,160,45),ink);
            Text(new Rect(mid-80,489,160,45),"SLIPSTREAM",22,mint);
            Box(new Rect(mid-80,532,(float)p.draft*160,3),mint);
        }
        Box(new Rect(mid-117,560,234,5),clear);
        Box(new Rect(mid-8+109*steering,555,16,16),milk,circle);
        if(view==View.Grid||race.time<.72){
            Text(new Rect(0,141,width,165),view==View.Grid?CeilToInt(countdown).ToString():"GO",130,milk);
            Box(new Rect(mid-282,332,564,53),ink);
            Text(new Rect(mid-282,332,564,53),autoGas?"AUTO GAS    /    BRAKE BEFORE BENDS":"HOLD GAS    /    BRAKE BEFORE BENDS",25,milk);
        }else{
            if(lookingBack)return;
            double limit=race.ReferenceSpeed(p.distance);
            double bend=course.Curve(p.distance+System.Math.Max(16,p.speed*.85));
            bool slow=p.speed>limit;
            string cue=slow?"BRAKE":System.Math.Abs(bend)>.006?(bend<0?"<    LEFT":"RIGHT    >"):"";
            if(cue!=""&&race.goal-p.distance>9){
                Rect r=new Rect(mid-119,29,238,59);
                Box(r,slow?ember:ink);
                Text(r,cue+"    /    "+RoundToInt((float)limit*3.6f),27,milk);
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
