using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Coast
{
    // Bake static surfaces into independently culled road sectors at startup.
    public sealed class Scenery
    {
        readonly List<Vector3> pos=new List<Vector3>(), uv=new List<Vector3>();
        readonly List<int> ix=new List<int>();
        readonly List<Color32> colors=new List<Color32>();
        readonly Material mat,leaf;
        readonly List<Action> trees=new List<Action>();
        readonly Route route;
        readonly System.Random random=new System.Random(450);
        readonly Transform horizon;
        public readonly GameObject sprintGate;
        static readonly Vector3 Y=Vector3.up;
        static readonly Color ivory=RGB(247,243,216), orange=RGB(248,78,26), navy=RGB(24,35,49);
        static Color RGB(byte r,byte g,byte b)=>new Color32(r,g,b,255);
        float Rand(float a,float b)=>Mathf.Lerp(a,b,(float)random.NextDouble());

        public static Vector3 At(Route route,double s,float x=0,float y=0)
        {
            var p=route.At(s);
            double angle=route.Heading(s);
            return new Vector3((float)(p.x+Math.Cos(angle)*x),y,(float)(p.z-Math.Sin(angle)*x));
        }
        Vector3 P(double d,float x,float y)=>At(route,d,x,y);

        void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color color,
            float kind=0,float left=0,float right=1,float start=0,float end=1)
        {
            int i=pos.Count;
            pos.Add(a); pos.Add(b); pos.Add(c); pos.Add(d);
            colors.Add(color);colors.Add(color);colors.Add(color);colors.Add(color);
            uv.Add(new Vector3(left,start,kind));uv.Add(new Vector3(right,start,kind));
            uv.Add(new Vector3(right,end,kind));uv.Add(new Vector3(left,end,kind));
            ix.Add(i);ix.Add(i+1);ix.Add(i+2);ix.Add(i);ix.Add(i+2);ix.Add(i+3);
        }
        Transform Batch(string name,Material material=null,bool shadow=true)
        {
            var mesh=new Mesh{name=name,indexFormat=pos.Count>65535?IndexFormat.UInt32:IndexFormat.UInt16};
            mesh.SetVertices(pos);mesh.SetColors(colors);mesh.SetUVs(0,uv);mesh.SetTriangles(ix,0);
            mesh.RecalculateBounds();mesh.UploadMeshData(true);
            pos.Clear(); colors.Clear(); uv.Clear(); ix.Clear();
            var obj=Vehicle.Display(mesh,null,material??mat);
            if(shadow){
                var renderer=obj.GetComponent<MeshRenderer>();
                renderer.shadowCastingMode=ShadowCastingMode.On;
                renderer.receiveShadows=true;
            }
            return obj;
        }
        public Scenery(Route track)
        {
            route=track;
            mat=new Material(Resources.Load<Shader>("Coastline"));
            foreach(string n in new[]{"Tarmac","Rock","Grass","Sunset","Stucco","Tiles"})
                mat.SetTexture("_"+n,RaceTextures.Get(n));
            leaf=new Material(Resources.Load<Shader>("Canopy"));
            leaf.SetTexture("_Tree",RaceTextures.Get("Canopy"));
            var sunlight=UnityEngine.Object.FindFirstObjectByType<Light>();
            if(sunlight!=null){
                sunlight.transform.rotation=Quaternion.LookRotation(new Vector3(-.58f,-.36f,-.81f));
                sunlight.shadows=LightShadows.Hard;
                RenderSettings.sun=sunlight;
            }
            // Camera follows inside this cube. The sky uses the direction per pixel.
            for(int j=0;j<4;j++){
                Vector3 a=Quaternion.Euler(0,j*90,0)*new Vector3(-900,0,900);
                Vector3 b=Quaternion.Euler(0,90,0)*a;
                Quad(a-Y*900,b-Y*900,b+Y*900,a+Y*900,Color.white,5);
            }
            for(int j=-1;j<=1;j+=2) Quad(new Vector3(-900,j*900,-900),new Vector3(900,j*900,-900),
                new Vector3(900,j*900,900),new Vector3(-900,j*900,900),Color.white,5);
            horizon=Batch("Sky",null,false);
            Quad(new Vector3(-900,-6,-900),new Vector3(1200,-6,-900),new Vector3(1200,-6,1200),
                new Vector3(-900,-6,1200),RGB(32,73,91),4,0,2100,0,2100);
            for(int j=0;j<80;j++){
                float a=j*.07854f;
                Vector3 basePos=new Vector3(258+Mathf.Sin(a)*655,-9,36+Mathf.Cos(a)*621);
                float ht=Rand(32,180)*(a>4.12&&a<5.23?.18f:1);
                Crag(basePos,ht,Rand(105,209));
            }
            Batch("Headlands",null,false);
            for(int i=0;i<9;i++)Yacht(new Vector3(-96-(i*89)%174,-5.92f,-201+58*i),i);
            Batch("Regatta",null,false);
            // Open-sided stone gallery above the back stretch.
            for(int i=0;i<9;i++)Gallery(route.length*.484+i*9);
            Batch("Cliff gallery");
            double step=route.length/720;
            for(int i=0;i<720;i++)
            {
                Section(i,i*step,(i+1)*step);
                if(i%40==39){
                    Batch("Cape sector "+i/40);
                    foreach(var draw in trees)draw();
                    if(trees.Count>0)Batch("Foliage "+i/40,leaf);
                    trees.Clear();
                }
            }
            Gate(0);
            Batch("Start");
            Gate(track.length*.63);
            sprintGate=Batch("Sprint finish").gameObject;
        }
        public void Follow(Vector3 p)=>horizon.position=p;
        void Band(double a,double b,float x,float z,float y,float h,Color col,int style=0)
        {
            float scale=style==1?1:.12f;
            Quad(P(a,x,y),P(a,z,h),P(b,z,h),P(b,x,y),col,style,x*scale,z*scale,(float)a*scale,(float)b*scale);
        }
        void Section(int i,double a,double b)
        {
            Band(a,b,-9.5f,9.5f,0,0,RGB(214,218,227),1);
            if(i%6<2)Band(a,b,-.075f,.075f,.012f,.012f,ivory);
            float curve=(float)route.Curve(a);
            bool coast=i<108||i>619;
            for(int side=-1;side<=1;side+=2){
                Band(a,b,side*7.12f,side*7.28f,.013f,.013f,ivory);
                Band(a,b,side*7.3f,side*8,.018f,.035f,Mathf.Abs(curve)>.006f?(i%2==0?orange:ivory):RGB(98,104,108));
                Band(a,b,side*8.82f,side*9.35f,.024f,.024f,RGB(40,44,50));
                float rail=side*9.6f;
                Band(a,b,rail,rail,0,.21f,RGB(61,62,67));
                Band(a,b,rail,rail,.21f,.69f,RGB(152,153,150));
                Band(a,b,rail-side*.023f,rail-side*.023f,.53f,.61f,navy);
                Band(a,b,rail,rail+side*.32f,.69f,.72f,ivory);
                if(i%4==0){
                    Band(a,a+.21,rail-side*.04f,rail-side*.04f,.34f,.69f,side>0?orange:ivory);
                    if(curve*side<-.007f) Sign(a,side);
                }
                bool sea=coast&&side<0;
                Band(a,b,side*9.5f,side*13,0,sea?-.5f:.1f,RGB(224,194,152),2);
                if(sea){
                    Band(a,b,-13,-17,-.5f,-6.5f,RGB(180,167,158),3);
                    if(i%12==0) Crag(P(a,-21,-6.7f),Rand(3,7),6);
                }else{
                    Band(a,b,side*13,side*28,.1f,-.22f,RGB(192,173,141),2);
                    bool village=(i<85||i>655||i>130&&i<191||i>265&&i<331||i>415&&i<467||i>535&&i<588);
                    if(!village&&i%2==0){
                        float h=Rand(4,13);
                        Tree(P(a,side*Rand(14.4f,21),-.25f),h);
                        if(i%4==0)Tree(P(a,side*Rand(21,25),-.4f),Rand(9,16));
                    }
                    if(i%6==0) Crag(P(a,side*46,-1),Rand(9,31),Rand(14,20));
                    if(village&&i%7==0)Villa(a,side);
                    if(village&&i%7==3)Tree(P(a,side*13.8f,0),Rand(5.6f,9.2f));

                }
                if(i%11==0&&(side==1||!sea)&&(a<route.length*.484-2||a>route.length*.484+83)) Lamp(a,side);
            }
            if(i%5==0){
                Vector3 o=new Vector3(244,-.65f,8);
                Quad(P(a,17,-.3f),P(a+route.length/144,17,-.3f),o,o,RGB(166,172,122),2,0,1,0,15);
            }
        }
        void Gallery(double s)
        {
            Color stone=RGB(192,168,137);
            for(int side=-1;side<=1;side+=2){
                float inner=9.99f*side,outer=11.25f*side;
                Band(s,s+1.5,inner,inner,0,6.7f,stone,6);
                Band(s,s+1.5,outer,outer,0,6.7f,stone,6);
                for(int k=0;k<=1;k++){
                    double d=s+1.5*k;
                    Quad(P(d,inner,0),P(d,outer,0),P(d,outer,6.7f),P(d,inner,6.7f),stone*.76f,6);
                }
                Band(s,s+9,inner,inner,5.8f,7.05f,stone,6);
                Band(s,s+9,inner,outer,7.06f,7.06f,ivory);
                Band(s,s+1.5,inner-side*.05f,inner-side*.05f,.78f,1.21f,orange);
                Band(s,s+1.5,inner-side*.05f,inner-side*.05f,1.21f,1.52f,ivory);
                Band(s,s+9,side*7.1f,side*7.31f,6.24f,6.24f,RGB(255,226,173));
            }
            Band(s,s+9,-10,10,6.65f,6.65f,RGB(153,131,109),6);
            Band(s,s+1.5,-10,10,6.05f,6.05f,navy);
            Quad(P(s,-10,6.04f),P(s,10,6.04f),P(s,10,6.71f),P(s,-10,6.71f),stone);
        }
        void Yacht(Vector3 o,int index)
        {
            Vector3 axis=Quaternion.Euler(0,index*38,0)*Vector3.forward;
            Vector3 width=Vector3.Cross(Y,axis);
            float h=15+index%4*2.3f;
            Color stripe=index%2==0?orange:RGB(57,142,174);
            for(int side=-1;side<=1;side+=2){
                Vector3 v=width*side;
                Quad(o-axis*5+v,o+axis*5+v,o+axis*7+v*2+Y*1.8f,o-axis*6+v*2+Y*1.8f,ivory);
                Quad(o-axis*6+v*2+Y*1.3f,o+axis*7+v*2+Y*1.3f,o+axis*7+Y*1.8f,o-axis*6+Y*1.8f,stripe);
            }
            Quad(o-width*.1f,o+width*.1f,o+width*.1f+Y*h,o-width*.1f+Y*h,navy);
            Vector3 top=o+Y*h;
            Quad(top,o+Y*2.3f,o-axis*6+Y*3.2f,top,ivory);
            Quad(top-Y*1.5f,o+axis*.5f+Y*2.3f,o+axis*6+Y*2.3f,top-Y*1.5f,stripe);
        }
        void Sign(double a,int side)
        {
            Vector3 o=P(a,9.79f*side,1.48f);
            Vector3 x=(P(a,0,0)-P(a,side,0)).normalized;
            Vector3 u=(x-(P(a+1,0,0)-P(a,0,0)).normalized*.55f).normalized;
            o-=u*.87f;
            Vector3 t=(P(a,0,0)-o).normalized*.02f;
            Quad(o-u-Y*.72f,o+u-Y*.72f,o+u+Y*.72f,o-u+Y*.72f,navy);
            for(int j=-1;j<=1;j+=2){
                Vector3 tip=o+t+u*.68f;
                Quad(tip,tip-u*.63f,tip-u*1.32f+Y*(.58f*j),tip-u*.68f+Y*(.58f*j),RGB(255,202,41));
            }
        }
        void Lamp(double a,int side)
        {
            Vector3 o=P(a,10.34f*side,0), u=(P(a,0,0)-o).normalized;
            Vector3 v=Vector3.Cross(Y,u)*.09f;
            Quad(o-v,o+v,o+v+Y*7,o-v+Y*7,navy);
            Quad(o-u*.09f,o+u*.09f,o+u*.09f+Y*7,o-u*.09f+Y*7,RGB(78,82,89));
            o+=Y*7;
            Quad(o,o+u*2.8f+Y*.52f,o+u*2.8f+Y*.64f,o+Y*.1f,navy);
            o+=u*2+Y*.48f;
            Quad(o-v*2,o+v*2,o+v*2+u*1.5f,o-v*2+u*1.5f,ivory);
        }
        void Crag(Vector3 o,float h,float radius)
        {
            var peak=o+new Vector3(.18f*radius,h,.11f*radius);
            Vector3 prev=o+Vector3.forward*radius;
            for(int j=1;j<=9;j++){
                Vector3 next=o+Quaternion.Euler(0,40*j,0)*Vector3.forward*radius;
                Vector3 mid=Vector3.Lerp(prev,peak,.52f), end=Vector3.Lerp(next,peak,.52f);
                float lit=.64f+.28f*Mathf.Cos(j*.698f-.6f)+Rand(-.06f,.06f);
                Color c=RGB(171,169,187)*lit;
                Quad(prev,next,end,mid,c,3,0,radius*.09f,0,h*.06f);
                Quad(mid,end,peak,peak,c*1.14f,3,0,radius*.09f,h*.06f,h*.12f);
                prev=next;
            }
        }
        void Tree(Vector3 basePos,float height)
        {
            int variant=random.Next(3);
            float angle=Rand(0,90), tint=Rand(.74f,1.1f);
            // Crossed alpha-cut planes, baked from Poly Haven meshes in Blender.
            trees.Add(()=>{
                float h=height*(variant==1?1.23f:1.03f);
                Vector3 origin=basePos-Y*(h*(variant==1?.109f:.018f));
                for(int i=0;i<3;i++){
                    var axis=Quaternion.Euler(0,angle+60*i,0)*Vector3.right*h*.5f;
                    Quad(origin-axis,origin+axis,origin+axis+Y*h,origin-axis+Y*h,
                        new Color(tint,tint*.99f,tint*.93f),0,(variant+.01f)/3,(variant+.99f)/3,.006f,.994f);
                }
            });
        }
        void Villa(double s,int side)
        {
            int floors=random.Next(2,5);
            float h=floors*3.22f;
            Vector3 center=P(s,side*22,-.27f);
            Vector3 front=(P(s,0,0)-center).normalized;
            front.y=0;front.Normalize();
            Color wall=new[]{RGB(250,209,151),RGB(235,225,200),RGB(235,162,121),RGB(217,204,174)}[random.Next(4)];
            Color shutter=random.Next(2)==0?RGB(52,87,83):RGB(83,72,60);
            for(int sideIndex=0;sideIndex<4;sideIndex++){
                Vector3 normal=Quaternion.Euler(0,90*sideIndex,0)*front;
                Vector3 along=Vector3.Cross(Y,normal);
                float light=.61f+.37f*Mathf.Max(0,Vector3.Dot(normal,new Vector3(.58f,0,.81f)));
                Vector3 V(float x,float y,float depth)=>center+normal*(5.6f+depth)+along*x+Y*y;
                void Panel(float x,float bottom,float w,float size,float depth,Color c){
                    Quad(V(x-w*.5f,bottom,depth),V(x+w*.5f,bottom,depth),V(x+w*.5f,bottom+size,depth),V(x-w*.5f,bottom+size,depth),c*light);
                }
                Quad(V(-5.6f,0,0),V(5.6f,0,0),V(5.6f,h,0),V(-5.6f,h,0),wall*light,6,0,3,0,h/4);
                Vector3 top=center+Y*(h+2.7f);
                Quad(V(-6,h,.4f),V(6,h,.4f),top,top,RGB(244,187,135)*light,7,0,3,0,2);
                Panel(0,h-.28f,12,.32f,.38f,RGB(113,65,45));
                Panel(0,h-.54f,11.2f,.27f,.04f,wall*.64f);
                Panel(0,.1f,11.2f,.6f,.08f,RGB(125,114,100));
                if(sideIndex==2)continue;
                if(sideIndex==0){
                    Color fabric=s%3<1.5?RGB(199,71,42):RGB(43,126,136);
                    for(int k=0;k<21;k++){
                        float x=k*.47f-4.935f;
                        Color cloth=k%2==0?fabric:ivory;
                        Quad(V(x,3.18f,.17f),V(x+.47f,3.18f,.17f),V(x+.47f,2.76f,1.76f),V(x,2.76f,1.76f),cloth);
                        Panel(x+.235f,2.53f,.47f,.23f,1.76f,cloth);
                    }
                }
                for(int level=0;level<floors;level++){
                    float y=level*3.22f+.66f;
                    Panel(0,y-.46f,11.3f,.17f,.12f,ivory);
                    for(int bay=-1;bay<=1;bay++){
                        float x=bay*3.5f;
                        if(level==0&&bay==0){
                            Panel(0,.24f,1.98f,2.76f,.13f,ivory);
                            Panel(0,.25f,1.68f,2.54f,.16f,shutter*.68f);
                            Panel(0,2.32f,1.4f,.32f,.18f,navy);
                            continue;
                        }
                        bool balcony=level>0&&sideIndex==0;
                        float y0=y+(balcony?0:.43f);
                        Panel(x,y0-.12f,1.66f,y+2.16f-y0,.07f,ivory);
                        Panel(x,y0,1.38f,y+1.93f-y0,.09f,random.Next(6)==0?RGB(255,203,126):RGB(53,73,92));
                        Panel(x,y0,.064f,y+1.94f-y0,.11f,ivory);
                        Panel(x,y+1.42f,1.4f,.055f,.12f,ivory);
                        for(int j=-1;j<=1;j+=2)Panel(x+j*1.12f,y0,.49f,y+1.96f-y0,.09f,shutter);
                        if(!balcony)continue;
                        Quad(V(x-1.48f,y-.06f,0),V(x+1.48f,y-.06f,0),V(x+1.48f,y-.06f,1),V(x-1.48f,y-.06f,1),ivory);
                        Panel(x,y-.22f,2.96f,.18f,1,ivory);
                        Panel(x,y+.83f,2.98f,.08f,1,navy);
                        for(int k=-4;k<=4;k++)Panel(x+k*.35f,y-.06f,.041f,.9f,1,navy);
                        for(int j=-1;j<=1;j+=2){
                            float edge=x+1.46f*j;
                            Quad(V(edge,y+.83f,0),V(edge,y+.83f,1),V(edge,y+.91f,1),V(edge,y+.91f,0),navy);
                        }
                        Panel(x,y-1.22f,3,1,.02f,wall*.71f);
                    }
                }
            }
        }
        void Gate(double d)
        {
            for(int i=-9;i<9;i++)
                for(int j=0;j<2;j++)
                    Band(d+j*.59,d+(j+1)*.59,i,i+1,.028f,.028f,(i+j)%2==0?ivory:navy);
            for(int side=-1;side<=1;side+=2)
                Quad(P(d,side*9.2f,0),P(d,side*10.2f,0),P(d,side*10.2f,6.8f),P(d,side*9.2f,6.8f),navy);
            Quad(P(d,-10.2f,5.15f),P(d,10.2f,5.15f),P(d,10.2f,6.85f),P(d,-10.2f,6.85f),navy);
            for(int side=-1;side<=1;side+=2)
                for(int j=0;j<7;j++){
                    float x=side*(3+j);
                    Quad(P(d-.05,x,5.28f),P(d-.05,x+side*.59f,5.28f),P(d-.05,x+side*1.25f,6.72f),P(d-.05,x+side*.66f,6.72f),j<3?orange:ivory);
                }
            for(int i=-2;i<=2;i++)
                Quad(P(d-.06,i-.33f,5.7f),P(d-.06,i+.33f,5.7f),P(d-.06,i+.33f,6.3f),P(d-.06,i-.33f,6.3f),RGB(119,255,161));
        }
    }
}
