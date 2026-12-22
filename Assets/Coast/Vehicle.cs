using System.IO;
using System.IO.Compression;
using UnityEngine;
using UnityEngine.Rendering;

namespace Coast
{
    public sealed class CarKit
    {
        public readonly Mesh[] parts=new Mesh[6];
        public readonly Vector3[] pivots=new Vector3[6];
        static readonly Color32[] colors={
            RGB(122,34,21),RGB(160,4,6),RGB(44,45,49),RGB(143,145,149),RGB(118,139,153),
            RGB(220,230,253),RGB(33,31,31),RGB(34,35,37),RGB(30,30,32),RGB(28,42,54),
            RGB(173,179,191),RGB(25,24,22),RGB(45,47,53),RGB(45,46,51),RGB(255,255,255),
            RGB(35,66,123),RGB(255,192,6),RGB(233,128,24),RGB(178,184,196)
        };
        static Color32 RGB(byte r,byte g,byte b)=>new Color32(r,g,b,255);
        static readonly float[] gloss={.02f,-2,.03f,.28f,.57f,3,.02f,.014f,.012f,-1,.7f,.01f,.09f,.04f,2,.3f,.16f,.27f,.48f};
        public CarKit(string asset)
        {
            var bytes=Resources.Load<TextAsset>(asset);
            using(var rdr=new BinaryReader(new GZipStream(new MemoryStream(bytes.bytes),CompressionMode.Decompress)))
            for(int k=0;k<6;k++){
                pivots[k]=new Vector3(rdr.ReadSingle(),rdr.ReadSingle(),rdr.ReadSingle());
                int count=rdr.ReadInt32(),indexCount=rdr.ReadInt32();
                var pos=new Vector3[count]; var norm=new Vector3[count];
                var col=new Color32[count];var uv=new Vector2[count];var indices=new int[indexCount];
                for(int i=0;i<count;i++){
                    pos[i]=new Vector3(rdr.ReadInt16(),rdr.ReadInt16(),rdr.ReadInt16())*.0001f;
                    norm[i]=new Vector3(rdr.ReadSByte(),rdr.ReadSByte(),rdr.ReadSByte()).normalized;
                    byte m=rdr.ReadByte();
                    col[i]=colors[m]; col[i].a=rdr.ReadByte();
                    uv[i]=new Vector2(gloss[m],Mathf.Abs(gloss[m])<.1f?5:m==14?1.8f:1);
                }
                for(int j=0;j<indexCount;j++) indices[j]=count>65535?rdr.ReadInt32():rdr.ReadUInt16();
                var mesh=new Mesh{name=asset+" "+k,indexFormat=count>65535?IndexFormat.UInt32:IndexFormat.UInt16};
                mesh.vertices=pos; mesh.normals=norm; mesh.colors32=col; mesh.uv=uv;
                mesh.triangles=indices; mesh.UploadMeshData(true);
                parts[k]=mesh;
            }
        }
    }
    public sealed class Vehicle
    {
        public readonly Transform root=new GameObject("458 Italia").transform;
        readonly Transform suspension=new GameObject("Chassis").transform;
        readonly Transform[] wheels=new Transform[4];
        readonly Material finish;
        public Vehicle(CarKit kit,Color paint)
        {
            suspension.SetParent(root,false);
            finish=new Material(Resources.Load<Shader>("Coachwork"));
            finish.SetTexture("_Coat",RaceTextures.Get("Coat"));
            Paint(paint);
            var glass=new Material(finish){renderQueue=3000};
            glass.SetFloat("_Write",0);
            for(int k=0;k<6;k++){
                bool wheel=k>=1&&k<=4;
                var t=Display(kit.parts[k],wheel?root:suspension,k==5?glass:finish);
                t.localPosition=kit.pivots[k];
                var renderer=t.GetComponent<MeshRenderer>();
                renderer.receiveShadows=true;
                if(k!=5)renderer.shadowCastingMode=ShadowCastingMode.On;
                if(wheel) wheels[k-1]=t;
            }
            var shade=new Mesh{name="Underbody"};
            shade.vertices=new[]{new Vector3(-2,.046f,-3.5f),new Vector3(2,.046f,-3.5f),new Vector3(2,.046f,3.5f),new Vector3(-2,.046f,3.5f)};
            shade.triangles=new[]{0,1,2,0,2,3};
            Display(shade,root,new Material(Resources.Load<Shader>("Contact")));
        }
        public static Transform Display(Mesh m,Transform parent,Material mat)
        {
            var g=new GameObject(m.name,typeof(MeshFilter),typeof(MeshRenderer));
            g.transform.SetParent(parent,false);
            g.GetComponent<MeshFilter>().sharedMesh=m;
            var r=g.GetComponent<MeshRenderer>();
            r.sharedMaterial=mat;r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;
            return g.transform;
        }
        public void Paint(Color tint)=>finish.SetColor("_Paint",tint);
        public void Sync(Route road,Driver car)
        {
            float angle=(float)(road.Heading(car.distance)+car.angle+car.slip+car.rotation)*Mathf.Rad2Deg;
            root.SetPositionAndRotation(Scenery.At(road,car.distance,(float)car.lane,0),Quaternion.Euler(0,angle,0));
            suspension.localRotation=Quaternion.Euler((float)car.pitch,0,(float)car.roll);
            finish.SetFloat("_Brake",(float)car.brake);
            for(int i=0;i<4;i++){
                float turn=i>=2?(float)car.steer* Mathf.Lerp(27,5,Mathf.Clamp01((float)car.speed/28)):0;
                wheels[i].localRotation=Quaternion.Euler((float)car.spin*Mathf.Rad2Deg,turn,0);
            }
        }
    }
}
