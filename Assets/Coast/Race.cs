using System;
using System.Collections.Generic;
using static System.Math;

namespace Coast
{
    // XZ plane, clockwise heading measured from north. Sample the spline by arc length
    // so the lap clock and wheel speed remain independent of knot spacing.
    public sealed class Route
    {
        public struct Point
        {
            public double x,z;
            public Point(double x,double z) { this.x=x; this.z=z; }
            public static Point operator +(Point a, Point b)=>new Point(a.x+b.x,a.z+b.z);
            public static Point operator -(Point a, Point b)=>new Point(a.x-b.x,a.z-b.z);
            public static Point operator *(Point a,double k)=>new Point(a.x*k,a.z*k);
            public double Length=>Sqrt(x*x+z*z);
        }
        readonly Point[] path;
        // Bake curvature and braking distances once, including the wrap onto the start straight.
        readonly double[] bends=new double[Samples], pace=new double[Samples], line=new double[Samples];
        public readonly double length;
        public const int Samples=1200;
        public Route()
        {
            Point[] knots={
                new Point(0,0),new Point(0,126),new Point(22,217),new Point(88,285),
                new Point(203,300),new Point(292,260),new Point(329,174),new Point(409,127),
                new Point(485,121),new Point(542,50),new Point(532,-25),new Point(471,-74),
                new Point(342,-77),new Point(261,-149),new Point(184,-221),new Point(80,-217),
                new Point(13,-154),new Point(0,-84)
            };
            int k=knots.Length;
            var dense=new List<Point>();
            var arc=new List<double>();
            for(int i=0;i<k;i++)
            {
                Point a=knots[(i+k-1)%k], b=knots[i], c=knots[(i+1)%k], d=knots[(i+2)%k];
                for(int j=0;j<100;j++){
                    double t=j*.01;
                    var pt=b+((c-a)+(a*2-b*5+c*4-d+(b*3-a-c*3+d)*t)*t)*(.5*t);
                    if(dense.Count>0) length+=(pt-dense[dense.Count-1]).Length;
                    dense.Add(pt); arc.Add(length);
                }
            }
            length+=(dense[0]-dense[dense.Count-1]).Length;
            dense.Add(dense[0]); arc.Add(length);
            path=new Point[Samples];
            for(int i=0,j=0;i<Samples;i++){
                double s=i*length/Samples;
                while(arc[j+1]<s) j++;
                path[i]=dense[j]+(dense[j+1]-dense[j])*((s-arc[j])/(arc[j+1]-arc[j]));
            }
            for(int i=0;i<Samples;i++){
                double s=i*length/Samples;
                bends[i]=Wrap(Heading(s+5)-Heading(s-5))*.1;
                pace[i]=Min(72,Sqrt(12.25/Max(.0001,Abs(bends[i]))));
            }
            for(int i=Samples*2-1;i>=0;i--){
                double next=pace[(i+1)%Samples];
                pace[i%Samples]=Min(pace[i%Samples],Sqrt(next*next+16*length/Samples));
            }
            // Smooth inside apex with a wider setup on entry and exit.
            for(int i=0;i<Samples;i++){
                double s=i*length/Samples, offset=0;
                for(int j=-18;j<=18;j+=3)
                    offset+=Curve(s+j)-.49*(Curve(s+j+53)+Curve(s+j-53));
                line[i]=3.55*Tanh(offset*6.8);
            }
        }
        double Sample(double[] data,double s)
        {
            double f=(s/length-Floor(s/length))*Samples;
            int i=(int)f%Samples;
            return data[i]+(data[(i+1)%Samples]-data[i])*(f-Floor(f));
        }
        public double Pace(double s)=>Sample(pace,s);
        public double Line(double s)=>Sample(line,s);
        public Point At(double s)
        {
            double f=(s/length-Floor(s/length))*Samples;
            int i=(int)f%Samples;
            return path[i]+(path[(i+1)%Samples]-path[i])*(f-Floor(f));
        }
        public double Heading(double s){
            var d=At(s+2)-At(s-2);
            return Atan2(d.x,d.z);
        }
        public static double Wrap(double a)=>Atan2(Sin(a),Cos(a));
        public double Curve(double s)=>Sample(bends,s);
        public double Limit(double s,double grip)
        {
            double speed=72;
            for(int i=0;i<=120;i+=8)
                speed=Min(speed,Sqrt(grip/Max(.0001,Abs(Curve(s+i)))+2*8*i));
            return speed;
        }
    }

    public enum Event { Circuit, Sprint, TimeTrial }
    public sealed class Driver
    {
        public double distance,lane,speed,angle,yawRate,slip,steer,roll,pitch,spin;
        public double brake,throttle,finish,impact;
        public double lateralKick, angularKick, rotation, skidTime, scrape;
        public double mass=1480;
        public double draft,tyreLoad,passUntil,passLane;
        public int gear=1;
        public double rpm=1100;
    }

    public sealed class Race
    {
        public readonly Route track;
        public readonly Driver[] cars;
        public readonly Event mode;
        public readonly double goal;
        public double time;
        public int place=1;
        public bool assist, brakeHelp=true, progressiveButtons;
        double buttonAge;
        int buttonDirection;
        public double sensitivity=1, aid=.7;
        public int tune, difficulty=1;
        public double ReferenceSpeed(double distance)=>track.Pace(distance+4)*(1+.012*tune);

        public double Gap(Driver from,Driver to){
            double gap=to.distance-from.distance;
            return gap-Round(gap/track.length)*track.length;
        }
        double Tow(Driver c){
            double best=0;
            if(c.speed<14||c.skidTime>0)return 0;
            foreach(var front in cars){
                if(front==c||front.finish>0||front.speed<14)continue;
                double gap=Gap(c,front);
                if(gap<4||gap>34)continue;
                double centered=1-Abs(front.lane-c.lane)/2.3;
                best=Max(best,centered*(34-gap)/30);
            }
            return best*Min(1,(c.speed-14)/12);
        }
        public Driver Player=>cars[0];
        public Race(Route route,Event mode)
        {
            track=route; this.mode=mode;
            goal=route.length*(mode==Event.Circuit?2:mode==Event.Sprint?.63:1);
            cars=new Driver[mode==Event.TimeTrial?1:4];
            for(int i=0;i<cars.Length;i++) cars[i]=new Driver{mass=1480+i*12,distance=i*7,lane=cars.Length==1?0:i%2==0?-2.2:2.2};
        }
        static double Clamp(double x,double limit)=>Max(-limit,Min(limit,x));
        static double Follow(double x,double y,double rate,double dt)=>x+(y-x)*(1-Exp(-rate*dt));
        static readonly double[] GearSpeed={0,19,29,40,51,62,73,88};

        public static double Axis(double value,double deadZone,double response)
        {
            double input=Clamp((Abs(value)-deadZone)/(1-deadZone),1);
            if(input<=0) return 0;
            return Sign(value)*Min(1,input*(.8+.2*input)*response);
        }
        // Digital controls start responding on the first physics step, with room
        // for a quick nudge before a long press reaches full lock.
        double ButtonTurn(double input,double dt)
        {
            int direction=Abs(input)<.01?0:Sign(input);
            if(direction!=buttonDirection){buttonDirection=direction;buttonAge=0;}
            if(direction==0)return 0;
            double t=Min(1,buttonAge/.18);
            buttonAge+=dt;
            return direction*(.32+.68*t*(2-t));
        }

        public void Step(double dt,double turn,double gas,double brake,bool slide)
        {
            if(Player.finish>0)return;
            time+=dt;
            foreach(var c in cars)
                c.draft=Follow(c.draft,Tow(c),6,dt);
            for(int i=0;i<cars.Length;i++){
                Driver c=cars[i];
                if(c.finish>0)continue;
                double old=c.distance;
                if(i==0){
                    if(brakeHelp&&gas>0&&!slide){
                        double safe=ReferenceSpeed(c.distance);
                        double correction=Max(0,Min(1,(c.speed-safe+.55)*.33));
                        brake=Max(correction,brake);
                    }
                    double manual=progressiveButtons?ButtonTurn(turn,dt):turn;
                    Drive(c,dt,manual,gas,brake,slide,true);
                }
                else Rival(c,i,dt);
                if(c.distance>=goal){
                    Rail(c,dt);
                    c.finish=time-dt*(c.distance-goal)/Max(.001,c.distance-old);
                }
            }
            for(int i=0;i<cars.Length;i++)
                for(int j=i+1;j<cars.Length;j++)
                    if(cars[i].finish==0&&cars[j].finish==0)Contact(cars[i],cars[j]);
            foreach(Driver c in cars)if(c.finish==0)Rail(c,dt);
            place=1;
            for(int i=1;i<cars.Length;i++){
                var other=cars[i];
                if(other.finish>0 ? Player.finish==0 || other.finish<Player.finish : other.distance>Player.distance && Player.finish==0) place++;
            }
        }

        // Integrate in road coordinates. Heading follows the tyres, lateral momentum
        // and impact yaw decay separately. Steering aid tracks heading, never lane 0.
        void Drive(Driver c,double dt,double turn,double gas,double brake,bool slide,bool human)
        {
            double v=c.speed,curve=track.Curve(c.distance);
            double speedScale=Min(1,v/9);
            double support=human?(assist?aid:0):1;
            int kit=human?tune:0;
            c.impact=Max(0,c.impact-dt);c.scrape=Max(0,c.scrape-dt);
            c.skidTime=Max(0,c.skidTime-dt);
            if(c.skidTime>0)gas*=.13;
            gas*=1-Clamp(brake*2,1);
            c.brake=brake;
            if(v>GearSpeed[c.gear]*.96&&c.gear<7)c.gear++;
            if(c.gear>1&&v<GearSpeed[c.gear-1]*.77)c.gear--;
            c.rpm=Follow(c.rpm,Max(1100+gas*9000*.22,9000*v/GearSpeed[c.gear]),15,dt);
            double response=human?sensitivity:1;
            // Reverse lock quickly. A tap takes effect on the first physics step.
            double rack=turn*c.steer<0?39:Abs(turn)<.05?26:23*response;
            c.steer=Follow(c.steer,Clamp(turn,1),rack,dt);
            double grip=(14.4+kit*.42+.00085*v*v)*(slide?.79:1)*(Abs(c.lane)>7.45?.79:1);
            // Braking and cornering share grip. Mild trail braking leaves most of it available.
            double longitudinal=brake*.74;
            grip*=Sqrt(1-longitudinal*longitudinal);
            // Extra travel at parking/crawl speed does not change the high-speed tyre limit.
            double slowLock=human?Min(1,Max(0,(12-v)/9)):0;
            double lateral=Min(grip,v*v*Tan(.53+.22*slowLock)/2.65);
            double maxYaw=Min(1.5+.35*slowLock,lateral/Max(v,.1));
            double roadYaw=curve*v/Max(.68,1-curve*c.lane);
            double requested=c.steer*maxYaw*response*(human?1.18:1);
            double guide=track.Curve(c.distance+v*.065)*v/Max(.68,1-curve*c.lane);
            // Steering assistance cannot rescue a corner after the tyres saturate.
            if(human&&support>0)
                support*=Min(1,Max(0,(1.04-Abs(guide)/Max(.01,maxYaw))*4));
            double free=1-Min(1,Abs(c.steer)*1.04);
            if(human){
                // Countersteering always overrides guidance. Centre release damps
                // heading error without pulling the player back across the road.
                double centering=Clamp((c.angle+c.yawRate*.038-roadYaw*.038)*5.0,maxYaw);
                requested+=support*(guide*free-centering*free);
                if(Abs(turn)<.02&&support>0){
                    requested+=guide*(1-support)*.92*Min(1,support/.6);
                    if(Abs(c.lane)>6.1)requested-=support*Sign(c.lane)*Min(maxYaw*.72,(Abs(c.lane)-6.1)*.12);
                }
            }else requested+=guide;
            if(c.skidTime>0)requested*=.23;
            double demand=Abs(requested)/Max(.01,maxYaw);
            c.tyreLoad=Follow(c.tyreLoad,Min(1.4,demand)*speedScale,12,dt);
            c.yawRate=Follow(c.yawRate,Clamp(requested,maxYaw),slide?10:25,dt);
            double before=c.angle;
            c.angle=Clamp(c.angle+(c.yawRate-roadYaw*Cos(c.angle))*dt,.94);
            c.slip=Follow(c.slip,(slide?.43:.033)*c.steer*speedScale,slide?6:9,dt);
            double yawDamping=c.skidTime>0?1.12:6;
            c.angularKick*=Exp(-yawDamping*dt);
            c.rotation=Route.Wrap(c.rotation+c.angularKick*dt);
            if(c.skidTime<=0)c.rotation=Follow(c.rotation,0,3.1,dt);
            double drag=.31+.0008*v*v*(1-.52*c.draft)+Abs(c.yawRate)*1.3+(slide?2.6:0);
            // The rough shoulder adds rolling resistance, progressively with wheel overlap.
            double shoulder=Min(1,Max(0,(Abs(c.lane)-7.35)/.8));
            drag+=shoulder*(3+.014*v*v);
            // Sliding along a barrier costs speed while the car is loaded against it.
            if(c.scrape>0&&Abs(c.lane)>7.8){
                double load=Min(1,c.scrape/.12);
                drag+=load*.038*v*v;
                gas*=1-.75*load*Min(1,v/25);
            }
            if(c.skidTime>0)drag+=9.5;
            c.throttle=gas;
            double accel=gas*Min(9.2,258/Max(v,1))*(1+.047*kit)-drag-13.4*brake;
            c.speed=Max(0,Min(84,v+accel*dt));
            double heading=(before+c.angle)*.5;
            c.distance+=v*Cos(heading)*dt/Max(.68,1-curve*c.lane);
            c.lane+=(v*Sin(heading)+c.lateralKick)*dt;
            c.lateralKick*=Exp(-(c.skidTime>0?1.55:3.65)*dt);
            c.roll=Follow(c.roll,c.yawRate*v*.17+c.lateralKick*.25,7,dt);
            c.pitch=Follow(c.pitch,-Clamp(accel,16)*.106*speedScale,8,dt);
            c.spin=(c.spin+v*dt/.358)%(2*PI);
        }
        void Rival(Driver c,int i,double dt)
        {
            double lane=(i-2)*2.8+track.Line(c.distance+12)*.66;
            double skill=(difficulty-1)*.072;
            double target=Min(56-i,track.Pace(c.distance+5)*(1.036-i*.019+skill));
            // Commit to the open side for the pass instead of swerving as the leader moves.
            if(time<c.passUntil)lane=c.passLane;
            foreach(Driver other in cars){
                if(other==c||other.finish>0)continue;
                double gap=Gap(c,other);
                if(gap < -4 || gap>24)continue;
                if(gap<4){
                    if(Abs(other.lane-c.lane)<3.1)
                        lane=Clamp(other.lane+(other.lane>c.lane?-2.85:2.85),5.9);
                    continue;
                }
                if(Abs(c.lane-other.lane)>2.4||other.speed>c.speed+.6)continue;
                if(time>=c.passUntil){
                    double side=other.lane>0?-1:1;
                    for(int k=0;k<2;k++,side=-side){
                        double choice=other.lane+side*3.35;
                        if(Abs(choice)>6)continue;
                        bool open=true;
                        foreach(var obstacle in cars){
                            if(obstacle==c||obstacle==other||obstacle.finish>0)continue;
                            double d=Gap(c,obstacle);
                            if(d>-7&&d<gap+5&&Abs(obstacle.lane-choice)<2.45)open=false;
                        }
                        if(!open)continue;
                        c.passLane=lane=choice;c.passUntil=time+1.42;
                        break;
                    }
                }
                if(gap<7+Max(0,c.speed-other.speed)*.7)target=Min(target,other.speed-1);
            }
            double delta=target-c.speed;
            double correction=Clamp((lane-c.lane)*.078,.19)-c.angle;
            double turn=Clamp(correction*Max(1,c.speed)*3.4/14.4,1);
            Drive(c,dt,turn,Max(0,Min(.94-i*.02+skill,delta*.44)),Max(0,Min(1,-delta*.29)),false,false);
        }
        // Remove outward motion only. Preserve travel along the barrier on a scrape.
        static void Rail(Driver c,double dt)
        {
            double side=Sign(c.lane);
            if(Abs(c.lane)<8.2)return;
            c.lane=8.2*side;
            double normal=side*(c.speed*Sin(c.angle)+c.lateralKick);
            if(normal<=0)return;
            double severity=normal/Max(1,c.speed);
            if(c.scrape==0){
                c.impact=Min(.32,normal*.023);
                c.speed*=Max(.35,1-Min(.65,severity*severity*.78));
                c.lateralKick=-side*Min(2.1,normal*.14);
            }else c.lateralKick=side*Min(0,side*c.lateralKick);
            c.scrape=.12;
            c.speed=Max(0,c.speed-(6.5+7*severity+.002*c.speed*c.speed)*dt);
            c.angle=side*Min(0,side*c.angle);
            c.yawRate=side*Min(0,side*c.yawRate);
            c.slip=Follow(c.slip,0,13,dt);
        }

        // Rounded bodies with three contact points along each wheelbase.
        // A rear-quarter hit generates a signed moment, a centred hit does not.
        void Contact(Driver a,Driver b)
        {
            double gap=Gap(a,b);
            double dx=b.lane-a.lane;
            if(Abs(gap)>4.65||Abs(dx)>4.65)return;
            double ya=a.angle+a.slip+a.rotation,yb=b.angle+b.slip+b.rotation;
            double ax=Sin(ya),az=Cos(ya),bx=Sin(yb),bz=Cos(yb);
            double depth=0,nx=0,nz=0,armA=0,armB=0;
            for(int i=-1;i<=1;i++)for(int j=-1;j<=1;j++){
                double pa=i*1.25,pb=j*1.25;
                double x=dx+pb*bx-pa*ax,z=gap+pb*bz-pa*az;
                double r=Sqrt(x*x+z*z);
                if(r>=2.04-depth)continue;
                depth=2.04-r;
                nx=r>.001?x/r:1;nz=r>.001?z/r:0;
                armA=pa*(az*nx-ax*nz);armB=pb*(bz*nx-bx*nz);
            }
            if(depth<=0)return;
            double closing=(a.speed*Sin(a.angle)+a.lateralKick-b.speed*Sin(b.angle)-b.lateralKick)*nx
                +(a.speed*Cos(a.angle)-b.speed*Cos(b.angle))*nz+a.angularKick*armA-b.angularKick*armB;
            double normal=Max(0,closing)*1.19+Min(1.5,depth*3);
            double impulse=normal/((1+armA*armA/2.2)/a.mass+(1+armB*armB/2.2)/b.mass);
            double lateral=Clamp(depth*.34*nx,.12);
            a.lane-=lateral;b.lane+=lateral;
            // Never teleport the following car backward to correct penetration.
            if(nz>0)b.distance+=Min(.12,depth*nz*.35);else a.distance+=Min(.12,-depth*nz*.35);
            Hit(a,-impulse/a.mass,nx,nz,armA);
            Hit(b,impulse/b.mass,nx,nz,armB);
        }
        static void Hit(Driver c,double velocity,double x,double z,double lever)
        {
            c.lateralKick=Clamp(c.lateralKick+velocity*x,11);
            c.speed=Max(0,Min(84,c.speed+velocity*z));
            double torque=velocity*lever/2.2;
            // A large moment breaks rear grip. Small taps stay controllable.
            double breakaway=Abs(torque)>1.55&&c.skidTime<=0?1.78:1;
            c.angularKick=Clamp(c.angularKick+torque*breakaway,7);
            c.impact=Max(c.impact,Min(.3,Abs(velocity)*.046));
            if(Abs(c.angularKick)>1.28){
                c.skidTime=Min(1.35,.38+.18*Abs(c.angularKick));
                c.speed*=.96;
            }
        }
    }
}
