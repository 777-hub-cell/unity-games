using UnityEngine;

namespace Coast
{
    // One dynamic draw call. Keep chevrons fixed in track space so they give a speed cue.
    public sealed class DrivingLine
    {
        const int Count=22;
        readonly Vector3[] points=new Vector3[Count*6];
        readonly Color32[] colors=new Color32[Count*6];
        readonly Mesh mesh;
        readonly GameObject root;
        readonly Route route;
        readonly double spacing;
        int first=int.MinValue;

        public DrivingLine(Route road)
        {
            route=road;
            spacing=road.length/Mathf.RoundToInt((float)road.length/4.6f);
            int[] faces=new int[Count*12];
            int[] pattern={0,1,2,2,3,0,3,2,4,4,5,3};
            for(int i=0;i<faces.Length;i++)faces[i]=i/12*6+pattern[i%12];
            mesh=new Mesh{name="Apex guide"};
            mesh.MarkDynamic();
            mesh.vertices=points;mesh.triangles=faces;
            root=Vehicle.Display(mesh,null,new Material(Resources.Load<Shader>("Guide"))).gameObject;
            root.SetActive(false);
        }

        Vector3 Point(double s,float offset)=>Scenery.At(route,s,(float)route.Line(s)+offset,.047f);
        public void Show(Race race,bool visible)
        {
            if(root.activeSelf!=visible)root.SetActive(visible);
            if(!visible)return;
            var p=race.Player;
            int next=(int)System.Math.Floor(p.distance/spacing);
            for(int i=0;i<Count;i++){
                double s=(next+i+1)*spacing;
                int k=6*i;
                if(first!=next){
                    points[k]=Point(s,-.55f);points[k+1]=Point(s+.63,-.55f);
                    points[k+2]=Point(s+1.46,0);points[k+3]=Point(s+.83,0);
                    points[k+4]=Point(s+.63,.55f);points[k+5]=Point(s,.55f);
                }
                float distance=(float)(s-p.distance);
                float strength=Mathf.Clamp01((distance-3)/6)*Mathf.Clamp01((95-distance)/35);
                if(s>=race.goal)strength=0;
                float excess=(float)(p.speed-race.ReferenceSpeed(s));
                Color32 shade=excess>0?new Color32(255,65,38,224):
                    excess>-3.2f?new Color32(255,186,38,204):new Color32(40,230,196,149);
                shade.a=(byte)(shade.a*strength);
                for(int j=0;j<6;j++)colors[k+j]=shade;
            }
            if(first!=next){
                mesh.vertices=points;mesh.RecalculateBounds();first=next;
            }
            mesh.colors32=colors;
        }
    }
}
