// Steering fade, coast braking and axle stabilization adapted from Adrian
// Ilisescu's Modular Car Controller (MIT). See Ilisescu-MIT.txt.
using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using static UnityEngine.Mathf;

namespace Coast
{
    // A second, independent player model for solo Time Trial. Physics lives in
    // its own scene, so it cannot hit or modify the legacy race or garage.
    public sealed class WheelTrial : IDisposable
    {
        readonly Route route;
        readonly Scene world;
        readonly PhysicsScene physics;
        readonly Rigidbody body;
        readonly WheelCollider[] wheels = new WheelCollider[4];
        readonly Mesh rail;
        readonly PhysicsMaterial railMaterial;
        readonly int tune;
        double distance;
        float rack, age;
        int direction;
        static int serial;
        public const float Dt = 1f / 60f;
        public float Rack => rack;
        public float Speed => body.linearVelocity.magnitude;
        public int GroundedCount
        {
            get { int n = 0; foreach (var w in wheels) if (w.isGrounded) n++; return n; }
        }
        public WheelTrial(Route road, int tuneLevel = 0)
        {
            route = road; tune = Clamp(tuneLevel, 0, 3);
            world = SceneManager.CreateScene("Apex_Wheels_" + ++serial, new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            physics = world.GetPhysicsScene();
            var ground = Make("Ground");
            ground.transform.position = new Vector3(256, -1, 0);
            ground.AddComponent<BoxCollider>().size = new Vector3(2600, 2, 2200);
            railMaterial = new PhysicsMaterial("Barriers") {
                dynamicFriction = .16f, staticFriction = .18f, bounciness = 0,
                frictionCombine = PhysicsMaterialCombine.Minimum, bounceCombine = PhysicsMaterialCombine.Minimum
            };
            rail = MakeRail();
            var border = Make("Barriers").AddComponent<MeshCollider>();
            border.sharedMaterial = railMaterial; border.sharedMesh = rail;

            var car = Make("Trial chassis");
            car.transform.SetPositionAndRotation(Scenery.At(route, 0, 0, .065f),
                Quaternion.Euler(0, (float)route.Heading(0)*Rad2Deg, 0));
            var shell = car.AddComponent<BoxCollider>();
            shell.center = new Vector3(0, .6f, 0);
            shell.size = new Vector3(1.89f, .58f, 4.24f);
            shell.sharedMaterial = railMaterial;
            body = car.AddComponent<Rigidbody>();
            body.mass = 1480; body.centerOfMass = new Vector3(0,.34f,-.16f);
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            body.solverIterations = 10; body.solverVelocityIterations = 5;
            body.angularDamping = .9f;
            for (int i = 0; i < 4; i++)
            {
                var obj = Make("Wheel " + i);
                obj.transform.SetParent(car.transform, false);
                obj.transform.localPosition = new Vector3(i%2 == 0 ? -.82f : .82f,.47f,i < 2 ? 1.32f : -1.33f);
                var w = wheels[i] = obj.AddComponent<WheelCollider>();
                w.radius = .345f; w.mass = 21; w.suspensionDistance = .16f; w.wheelDampingRate = .55f;
                w.forceAppPointDistance = .32f;
                var spring = w.suspensionSpring; spring.spring = 37500; spring.damper = 4800; spring.targetPosition = .52f;
                w.suspensionSpring = spring;
                SetGrip(w, 1.13f, i < 2 ? 1.32f : 1.36f);
                w.ConfigureVehicleSubsteps(8, 4, 3);
            }
            Reset(0, 0, 0);
        }
        GameObject Make(string name)
        {
            var o = new GameObject(name);
            SceneManager.MoveGameObjectToScene(o,world);
            return o;
        }
        Mesh MakeRail()
        {
            const int n = 600;
            var vertices = new Vector3[(n + 1) * 4];
            var triangles = new int[n * 12];
            for (int side = 0; side < 2; side++)
            {
                float edge = side == 0 ? 9.18f : -9.18f;
                for (int i = 0; i <= n; i++)
                {
                    int a = side*(n+1)*2 + i*2;
                    double d = i*route.length/n;
                    vertices[a] = Scenery.At(route,d,edge,-.15f);
                    vertices[a+1] = Scenery.At(route,d,edge,1.65f);
                    if (i == n) continue;
                    int k = (side*n+i)*6;
                    if (side == 0)
                    {
                        triangles[k]=a; triangles[k+1]=a+2; triangles[k+2]=a+1;
                        triangles[k+3]=a+1; triangles[k+4]=a+2; triangles[k+5]=a+3;
                    }
                    else
                    {
                        triangles[k]=a; triangles[k+1]=a+1; triangles[k+2]=a+2;
                        triangles[k+3]=a+1; triangles[k+4]=a+3; triangles[k+5]=a+2;
                    }
                }
            }
            var mesh = new Mesh { name = "Apex trial barriers" };
            mesh.vertices = vertices; mesh.triangles = triangles; mesh.RecalculateBounds();
            return mesh;
        }
        static void SetGrip(WheelCollider w, float longitudinal, float side)
        {
            var f = w.forwardFriction;
            f.extremumSlip = .29f; f.extremumValue = 1; f.asymptoteSlip = .82f; f.asymptoteValue = .67f;
            f.stiffness = longitudinal; w.forwardFriction = f;
            var s = w.sidewaysFriction;
            s.extremumSlip = .19f; s.extremumValue = 1; s.asymptoteSlip = .65f; s.asymptoteValue = .64f;
            s.stiffness = side; w.sidewaysFriction = s;
        }
        public void Reset(double s, float lane, float speed, float yawOffset = 0)
        {
            distance=s; rack=0; age=0; direction=0;
            body.position=Scenery.At(route,s,lane,.055f);
            body.rotation=Quaternion.Euler(0,(float)route.Heading(s)*Rad2Deg+yawOffset,0);
            body.angularVelocity=Vector3.zero; body.linearVelocity=Vector3.zero;
            foreach(var w in wheels){w.steerAngle=0;w.motorTorque=0;w.brakeTorque=1500;}
            for(int i=0;i<18;i++) physics.Simulate(Dt);
            body.linearVelocity=body.transform.forward*speed;
        }
        public static float SteeringLimit(float speed)
        {
            // Upstream linear fade, then a second taper for Apex's higher speeds.
            float medium = Lerp(34f, 13.2f, Clamp01(speed/25f));
            return medium*Lerp(1,.48f,Clamp01((speed-25)/33));
        }
        float Travel(WheelCollider w,out bool grounded)
        {
            grounded = w.GetGroundHit(out var hit);
            return grounded ? Clamp01((-w.transform.InverseTransformPoint(hit.point).y-w.radius)/w.suspensionDistance) : 1f;
        }
        void AntiRoll(int i)
        {
            float l=Travel(wheels[i],out bool onL),r=Travel(wheels[i+1],out bool onR);
            float force=(l-r)*5100;
            if(onL)body.AddForceAtPosition(-body.transform.up*force,wheels[i].transform.position);
            if(onR)body.AddForceAtPosition(body.transform.up*force,wheels[i+1].transform.position);
        }

        // The closest point is local to the previous tick. Never jump to a
        // different nearby piece of road or reset progress at the start seam.
        public static double Project(Route road, double seed, Vector3 point, out float lane)
        {
            double s = seed;
            for (int i=0;i<4;i++)
            {
                float h=(float)road.Heading(s);
                var p=point-Scenery.At(road,s);
                double advance=p.x*Sin(h)+p.z*Cos(h);
                s+=Math.Max(-4,Math.Min(4,advance));
            }
            float yaw=(float)road.Heading(s);
            var d=point-Scenery.At(road,s);
            lane=d.x*Cos(yaw)-d.z*Sin(yaw);
            return s;
        }
        public void Step(Driver state, float input, float gas, float brake, bool handbrake, bool buttons, float response)
        {
            float v=Speed;
            int next=Abs(input)<.01f?0:(int)Sign(input);
            if(next!=direction){direction=next;age=0;}
            if(buttons && direction!=0)
            {
                float t=Clamp01(age/.19f);
                input=direction*Lerp(.37f,1,t*(2-t)); age+=Dt;
            }
            float cap=SteeringLimit(v);
            float target=cap*Clamp(input*response,-1,1);
            rack=MoveTowards(rack,target,(target*rack<0?305f:Abs(target)<.01f?248f:205f)*Dt);
            wheels[0].steerAngle=wheels[1].steerAngle=rack;
            float slipGrip = handbrake ? .68f : 1.36f;
            SetGrip(wheels[2],1.13f,slipGrip); SetGrip(wheels[3],1.13f,slipGrip);
            float power=gas*(1-Clamp01(brake*2));
            float torque=power*Lerp(1680,540,Clamp01(v/70))*(1+.044f*tune);
            if(v>=78 || handbrake)torque=0;
            wheels[2].motorTorque=wheels[3].motorTorque=torque;
            float coast=(power<.01f?Lerp(45,18,Clamp01(v/4)):0);
            wheels[0].brakeTorque=wheels[1].brakeTorque=brake*1920+coast*.7f;
            wheels[2].brakeTorque=wheels[3].brakeTorque=brake*1420+coast+(handbrake?2050:0);
            var before = body.linearVelocity;
            if(v>.1f)
                body.AddForce(-before.normalized*(82 + .36f*v*v));
            body.AddForce(Vector3.down*(.69f*v*v));
            AntiRoll(0);AntiRoll(2);
            physics.Simulate(Dt);
            var p=body.position;
            distance=Project(route,distance,p,out float lane);
            float h=(float)route.Heading(distance);
            var vel=body.linearVelocity;
            float speed=new Vector2(vel.x,vel.z).magnitude;
            float ownYaw=Atan2(body.transform.forward.x,body.transform.forward.z);
            float along=Vector3.Dot(vel,body.transform.forward);
            // If an extremely hard impact tunnels beyond the continuous wall,
            // retain along-track progress and remove only outward velocity.
            if(Abs(lane)>8.48f)
            {
                float side=Sign(lane);
                var right=new Vector3(Cos(h),0,-Sin(h));
                float outward=Vector3.Dot(vel,right)*side;
                if(outward>0)body.linearVelocity-=right*(side*outward);
                if(Abs(lane)>9.6f){lane=side*8.43f;body.position=Scenery.At(route,distance,lane,p.y);}
                state.scrape=.12;
            }
            else state.scrape=Max(0,(float)state.scrape-Dt);
            state.distance=distance; state.lane=lane;
            state.speed=speed; state.angle=Route.Wrap(ownYaw-h);
            state.yawRate=body.angularVelocity.y;
            state.steer=rack/34f;
            state.slip=0; state.rotation=0;
            state.roll=DeltaAngle(0,body.rotation.eulerAngles.z);
            state.pitch=DeltaAngle(0,body.rotation.eulerAngles.x);
            state.throttle=power; state.brake=brake;
            state.spin=(state.spin+along*Dt/.345)%(2*Math.PI);
            state.gear=Clamp(1+(int)(speed/10.5f),1,7);
            state.rpm=Lerp((float)state.rpm,Clamp(1100+power*1850+(speed-(state.gear-1)*10.5f)*510,1100,8900),Dt*13);
            float slip=0;
            foreach(var w in wheels) if(w.GetGroundHit(out var hit))slip=Max(slip, Abs(hit.sidewaysSlip));
            state.tyreLoad=Lerp((float)state.tyreLoad,Clamp(slip*2.8f,0,1.4f),Dt*12);
            state.impact=Max(0,(float)state.impact-Dt);
            if(state.scrape>0 && (before-vel).magnitude>1.5f)state.impact=.18;
        }
        public void Dispose()
        {
            if(!world.IsValid() || !world.isLoaded)return;
            if(Application.isPlaying)
            {
                SceneManager.UnloadSceneAsync(world);
                UnityEngine.Object.Destroy(rail);
                UnityEngine.Object.Destroy(railMaterial);
            }
#if UNITY_EDITOR
            else
            {
                UnityEditor.SceneManagement.EditorSceneManager.CloseScene(world,true);
                UnityEngine.Object.DestroyImmediate(rail);
                UnityEngine.Object.DestroyImmediate(railMaterial);
            }
#endif
        }
    }
}
