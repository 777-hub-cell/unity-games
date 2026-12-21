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
        readonly Material mat;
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
        Transform Batch(string name)
        {
            var mesh=new Mesh{name=name,indexFormat=pos.Count>65535?IndexFormat.UInt32:IndexFormat.UInt16};
            mesh.SetVertices(pos);mesh.SetColors(colors);mesh.SetUVs(0,uv);mesh.SetTriangles(ix,0);
            mesh.RecalculateBounds();mesh.UploadMeshData(true);
            pos.Clear(); colors.Clear(); uv.Clear(); ix.Clear();
            return Vehicle.Display(mesh,null,mat);
        }
        public Scenery(Route track)
        {
            route=track;
            mat=new Material(Resources.Load<Shader>("Coastline"));
            foreach(string n in new[]{"Tarmac","Rock","Grass","Sunset"})
                mat.SetTexture("_"+n,Resources.Load<Texture2D>(n));
            // Camera follows inside this cube. The sky uses the direction per pixel.
            for(int j=0;j<4;j++){
                Vector3 a=Quaternion.Euler(0,j*90,0)*new Vector3(-900,0,900);
                Vector3 b=Quaternion.Euler(0,90,0)*a;
                Quad(a-Y*900,b-Y*900,b+Y*900,a+Y*900,Color.white,5);
            }
            for(int j=-1;j<=1;j+=2) Quad(new Vector3(-900,j*900,-900),new Vector3(900,j*900,-900),
                new Vector3(900,j*900,900),new Vector3(-900,j*900,900),Color.white,5);
            horizon=Batch("Sky");
            Quad(new Vector3(-900,-6,-900),new Vector3(1200,-6,-900),new Vector3(1200,-6,1200),
                new Vector3(-900,-6,1200),RGB(32,73,91),4,0,2100,0,2100);
            for(int j=0;j<80;j++){
                float a=j*.07854f;
                Vector3 basePos=new Vector3(258+Mathf.Sin(a)*655,-9,36+Mathf.Cos(a)*621);
                float ht=Rand(32,180)*(a>4.12&&a<5.23?.18f:1);
                Crag(basePos,ht,Rand(105,209));
            }
            Batch("Headlands");
            double step=route.length/720;
            for(int i=0;i<720;i++)
            {
                Section(i,i*step,(i+1)*step);
                if(i%40==39) Batch("Cape sector "+i/40);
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
                Band(a,b,side*9.4f,side*13,0,sea?-.5f:.1f,RGB(224,194,152),2);
                if(sea){
                    Band(a,b,-13,-17,-.5f,-6.5f,RGB(180,167,158),3);
                    if(i%12==0) Crag(P(a,-21,-6.7f),Rand(3,7),6);
                }else{
                    Band(a,b,side*13,side*28,.1f,-.22f,RGB(192,173,141),2);
                    if(i%2==0&&i%40<26){
                        float h=Rand(4,13);
                        Cypress(P(a,side*Rand(13,22),-.25f),h);
                    }
                    if(i%6==0) Crag(P(a,side*34,-1),Rand(6,27),Rand(12,20));
                    if(i%17==0) House(P(a,side*24,0),Rand(4,11));
                }
                if(i%11==0&&(side==1||!sea)) Lamp(a,side);
            }
            if(i%5==0){
                Vector3 o=new Vector3(244,-.65f,8);
                Quad(P(a,17,-.3f),P(a+route.length/144,17,-.3f),o,o,RGB(166,172,122),2,0,1,0,15);
            }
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
                float lit=.57f+.33f*Mathf.Cos(j*.698f-.6f);
                Color c=RGB(171,169,187)*lit;
                Quad(prev,next,end,mid,c,3,0,radius*.09f,0,h*.06f);
                Quad(mid,end,peak,peak,c*1.14f,3,0,radius*.09f,h*.06f,h*.12f);
                prev=next;
            }
        }
        void Cypress(Vector3 o,float h)
        {
            float r=h*Rand(.068f,.135f);
            for(int j=0;j<6;j++){
                Vector3 a=Quaternion.Euler(0,60*j,0)*Vector3.forward*r,b=Quaternion.Euler(0,60,0)*a;
                Vector3 l=o+Y*h*.34f+a,z=o+Y*h*.34f+b;
                Color green=RGB(78,101,53)*Rand(.68f,1.3f);
                Quad(o+a*.55f,o+b*.55f,z,l,green*.73f,2);
                Quad(l,z,o+Y*h+b*.08f,o+Y*h+a*.08f,green,2,0,.4f,0,1.1f);
            }
        }
        void House(Vector3 o,float h){
            for(int j=0;j<4;j++){
                var a=Quaternion.Euler(0,j*90,0)*new Vector3(5,0,5);
                var b=Quaternion.Euler(0,90,0)*a;
                Quad(o+a,o+b,o+b+Y*h,o+a+Y*h,ivory*(j%2==0?.87f:.64f));
                Quad(o+a+Y*h,o+b+Y*h,o+Y*(h+2),o+Y*(h+2),RGB(165,87,56));
                for(int n=0;n<3;n++){
                    Vector3 window=o+Vector3.Lerp(a,b,.2f+.29f*n)*1.01f+Y*(h-2.3f);
                    Vector3 w=(b-a)*.085f;
                    Quad(window-w,window+w,window+w+Y*1.44f,window-w+Y*1.44f,navy);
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
