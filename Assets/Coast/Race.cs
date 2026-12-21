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
        }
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
        public double Curve(double s)=>Wrap(Heading(s+5)-Heading(s-5))*.1;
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
        public bool assist=true;
        public int tune;
        public Driver Player=>cars[0];
        public Race(Route route,Event mode)
        {
            track=route; this.mode=mode;
            goal=route.length*(mode==Event.Circuit?2:mode==Event.Sprint?.63:1);
            cars=new Driver[mode==Event.TimeTrial?1:4];
            for(int i=0;i<cars.Length;i++) cars[i]=new Driver{distance=i*6,lane=cars.Length==1?0:i%2==0?-2.2:2.2};
        }
        static double Clamp(double x,double limit)=>Max(-limit,Min(limit,x));
        static double Follow(double x,double y,double rate,double dt)=>x+(y-x)*(1-Exp(-rate*dt));
        static readonly double[] GearSpeed={0,19,29,40,51,62,73,88};

        // A bicycle model integrated in the road's tangent frame. At the grip limit
        // yaw and side slip diverge. Assist supplies steering torque, never a speed boost.
        public void Step(double dt,double turn,double gas,double brake,bool slide)
        {
            if(Player.finish>0) return;
            time+=dt;
            for(int i=0;i<cars.Length;i++){
                var car=cars[i];
                if(car.finish>0) continue;
                double old=car.distance;
                if(i==0) Drive(car,dt,turn,gas,brake,slide);
                else Rival(car,i,dt);
                if(car.distance>=goal) car.finish=time-dt*(car.distance-goal)/Max(.001,car.distance-old);
                car.spin=(car.spin+car.speed*dt/.358)%(2*PI);
            }
            place=1;
            for(int i=1;i<cars.Length;i++){
                var other=cars[i];
                if(other.finish==0 && Player.finish==0) Contact(Player,other);
                if(other.finish>0 ? Player.finish==0 || other.finish<Player.finish : other.distance>Player.distance && Player.finish==0) place++;
            }
        }

        void Drive(Driver c,double dt,double turn,double gas,double brake,bool slide)
        {
            double v=c.speed;
            c.throttle=gas; c.brake=brake;
            c.impact=Max(0,c.impact-dt);
            if(v>GearSpeed[c.gear]*.96 && c.gear<7) c.gear++;
            if(c.gear>1 && v<GearSpeed[c.gear-1]*.77) c.gear--;
            c.rpm=Follow(c.rpm,Max(1100+gas*900,9000*v/GearSpeed[c.gear]),14,dt);
            c.steer=Follow(c.steer,Clamp(turn,1),Abs(turn)>.05?6:9,dt);
            double curve=track.Curve(c.distance);
            double friction=11.8+.35*tune;
            double grip=friction*(slide?.72:1)*(Abs(c.lane)>7.3?.76:1);
            double drag=.34+.00077*v*v;
            double accel=gas*Min(9.1,251/Max(1,v))*(1+.045*tune)-drag-12.8*brake-(slide?3.1:0);
            if(Abs(c.lane)>7.3) accel-=4;
            c.speed=Max(0,Min(84,v+accel*dt));
            double steering=Atan(2.65*grip/Max(42,v*v));
            double demand=Tan(c.steer*steering)*v/2.65;
            if(assist){
                double correct=track.Curve(c.distance+v*.22)*v-2.8*c.angle-.21*c.lane;
                demand+=correct*(1-.72*Abs(c.steer));
            } else demand-=.45*c.angle;
            double maxYaw=Min(1.34,grip/Max(1,v));
            double yaw=Clamp(demand,maxYaw);
            c.yawRate=Follow(c.yawRate,yaw,slide?4.1:8.2,dt);
            c.slip=Follow(c.slip,(slide?.37:.045)*c.steer*Min(1,v/18),slide?4:7,dt);
            double forward=v*Cos(c.angle)/Max(.65,1-curve*c.lane);
            c.distance+=Max(0,forward)*dt;
            c.lane+=v*Sin(c.angle)*dt;
            c.angle=Clamp(c.angle+(c.yawRate-curve*forward)*dt,1.12);
            if(Abs(c.lane)>8.2){
                double side=Sign(c.lane);
                c.lane=side*8.15;
                c.speed*=.95-.45*Abs(Sin(c.angle)); c.angle=-side*.09;
                c.yawRate=0; c.slip*=.3; c.impact=.24;
            }
            c.roll=Follow(c.roll,c.yawRate*v*.22,6,dt);
            c.pitch=Follow(c.pitch,-accel*.116*Min(1,v),7,dt);
        }
        void Rival(Driver c,int i,double dt)
        {
            double desired=(i-2)*4.1+Sin(c.distance*.012+i)*.85;
            double limit=track.Limit(c.distance+4,9.8-i*.55);
            double target=Min(50-i*2,limit);
            double a=Max(-10,Min(Min(8.2-i*.6,212/Max(c.speed,1)),(target-c.speed)*2));
            c.speed=Max(0,c.speed+a*dt); c.brake=a<-1?1:0;
            double lateral=Clamp((desired-c.lane)*1.7,Min(3,c.speed*.18));
            c.lane+=lateral*dt;
            c.angle=Atan2(lateral,Max(1,c.speed));
            c.distance+=c.speed*dt;
            c.steer=Clamp(track.Curve(c.distance)*45,1);
            c.roll=c.steer*1.65;
        }
        void Contact(Driver a,Driver b)
        {
            double gap=b.distance-a.distance;
            gap-=Round(gap/track.length)*track.length;
            if(Abs(gap)>=4.55 || Abs(a.lane-b.lane)>=2) return;
            if(Abs(gap)>3.35){
                Driver rear=gap>0?a:b,front=gap>0?b:a;
                if(rear.speed>front.speed){
                    double delta=rear.speed-front.speed;
                    rear.speed-=delta*.78;front.speed+=delta*.22;
                }
                rear.distance-=4.55-Abs(gap);
            } else {
                double side=a.lane<b.lane?-1:1;
                a.lane=Clamp(b.lane+side*2.02,8.2);
                a.angle=side*.048;
            }
            a.impact=.12;
        }
    }
}
