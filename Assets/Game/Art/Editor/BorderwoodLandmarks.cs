using System.Linq;
using HeroesOfDragonland.World.Camps;
using UnityEngine;
using static HeroesOfDragonland.Art.Editor.BorderwoodGeometry;
using static UnityEngine.Vector3;

namespace HeroesOfDragonland.Art.Editor
{
    internal sealed class BorderwoodLandmarks
    {
        private readonly System.Random random = new(100);
        private float Range(float min, float max) => Mathf.Lerp(min, max, (float)random.NextDouble());
        private static readonly Color Bronze = new(.42f,.21f,.064f,0), Basalt = new(.084f,.09f,.116f,0),
            Brass = new(.82f,.47f,.15f,.12f), Fire = new(1,.27f,.032f,.88f), Ice = new(.16f,.74f,1,.6f),
            Violet = new(.235f,.082f,.54f,.17f), Slate = new(.22f,.235f,.25f,0);
        private static Color Shade(Color c, float k) => new(c.r*k,c.g*k,c.b*k,c.a);

        internal static void Generate(Transform root, MeshRenderer[] models, Texture2D map, Material mat, bool dressingOnly = false)
        {
            var art = new BorderwoodLandmarks();
            art.Pines(root,models.First(x=>x.name=="SM_AF_DistantTreeline_LOD1"), dressingOnly);
            var center = new BorderwoodGeometry();
            foreach (var r in models.Where(x=>x.name=="SM_FR_Pillar_LOD0"))
            {
                var p = r.bounds.center;
                Beacon(center, new Vector3(p.x,r.bounds.max.y-.07f,p.z), .63f, Fire);
            }
            foreach (var r in models.Where(x=>x.name=="SM_BS_CorruptedSpire_LOD0"))
                art.Shards(center, new Vector3(r.bounds.center.x,0,r.bounds.center.z));
            var spawner = Object.FindAnyObjectByType<Multiplayer.NetworkCampSpawner>();
            var entries = new UnityEditor.SerializedObject(spawner).FindProperty("entries");
            for (int i=0;i<entries.arraySize;i++)
            {
                var e = entries.GetArrayElementAtIndex(i);
                var pos = spawner.transform.TransformPoint(e.FindPropertyRelative("localPosition").vector3Value);
                var camp = (Multiplayer.NetworkCamp)e.FindPropertyRelative("prefab").objectReferenceValue;
                switch (camp.Definition.Difficulty)
                {
                    case CampDifficulty.Tier1: Camp(center, pos, 1); break;
                    case CampDifficulty.Tier2: Camp(center, pos, 2); break;
                    case CampDifficulty.Tier3: Camp(center, pos, 3); break;
                    case CampDifficulty.Contested: Seal(center, pos); break;
                }
            }
            if (!dressingOnly) center.Save(root,"BW_SunCourt",mat);
            foreach (int side in new[]{-1,1})
            {
                var keep = new BorderwoodGeometry();
                foreach (var tower in models.Where(x=>x.name=="SM_FR_Tower_LOD0" && x.bounds.center.x*side>0))
                    Turret(keep, tower.bounds, side);
                BorderwoodDressing.Gatehouse(keep, side);
                keep.Save(root,side<0?"BW_WestKeep":"BW_EastKeep",mat, dressingOnly);
                foreach (int z in new[]{-1,1})
                {
                    var sector = new BorderwoodGeometry();
                    art.Verge(sector,map,side,z);
                    art.Ridge(sector,side,z);
                    BorderwoodDressing.Meadow(sector, map, side, z);
                    sector.Save(root,"BW_"+(side<0?"West":"East")+(z<0?"South":"North"),mat, dressingOnly);
                }
            }
        }

        // Recessed compass rose with a slit pupil. No collider or gameplay light.
        private static void Seal(BorderwoodGeometry g, Vector3 origin)
        {
            var p=origin+up*.023f;
            g.Band(p,5.08f,.52f,Basalt,72,.025f);
            g.Band(p+up*.004f,5.04f,.052f,Brass);
            g.Band(p+up*.004f,4.7f,.06f,Bronze);
            g.Band(p+up*.005f,4.91f,.1f,Brass,96,.76f);
            g.Band(p,2.22f,.24f,Basalt);
            g.Band(p+up*.006f,2.18f,.06f,Brass);
            g.Band(p+up*.01f,1.98f,.07f,Bronze);
            for (int i=0;i<16;i++)
            {
                float a=i*22.5f;
                var d=Radial(a);
                var t=Radial(a+90);
                float r=i%4==0?4.56f:i%2==0?3.92f:3.28f;
                var tip=p+d*r;
                var foot=p+d*2.26f;
                var edge=p+d*2.67f;
                g.Triangle(tip,edge+t*.36f,foot,Brass);
                g.Triangle(foot,edge-t*.36f,tip,Bronze);
                var node=p+d*5.42f;
                g.Quad(node-d*.26f,node-t*.14f,node+d*.26f,node+t*.14f,i%4==0?Fire:Bronze);
            }
            g.Band(origin+up*.021f,1.9f,1.9f,Basalt);
            for (int s=-1;s<=1;s+=2)
            for (int j=0;j<20;j++)
            {
                Vector3 Lid(int n,float r) => origin + up*.03f + right*((n-10)*.17f) + forward*(s*r*Mathf.Sin(n*Mathf.PI/20));
                g.Quad(Lid(j,1),Lid(j+1,1),Lid(j+1,.84f),Lid(j,.84f),Brass);
            }
            g.Band(origin+up*.032f,.79f,.75f,Bronze,36,.05f);
            g.Band(origin+up*.036f,.75f,.07f,Fire);
            var eye=origin+up*.04f;
            g.Quad(eye+forward*.73f,eye+right*.24f,eye-forward*.73f,eye-right*.24f,Basalt);
        }

        private static void Camp(BorderwoodGeometry g,Vector3 p,int tier)
        {
            Color tint=tier==3?Violet:tier==2?Ice:Brass;
            float radius=tier==3?3.7f:2.85f;
            p+=up*.022f;
            for(int i=0;i<8;i++)
            {
                var d=Radial(i*45);
                var t=Radial(i*45+90);
                var b=p+d*radius;
                for(int j=0;j<tier;j++)
                {
                    var e=b+t*((j-(tier-1)*.5f)*.32f);
                    g.Quad(e-t*.14f,e+d*.26f,e+t*.14f,e-d*.26f,Basalt);
                    e+=up*.006f;
                    g.Quad(e-t*.079f,e+d*.16f,e+t*.079f,e-d*.16f,tint);
                }
                for(int k=0;k<2;k++)
                {
                    float a=i*45+12+k*11;
                    var u=Radial(a);var v=Radial(a+10);
                    g.Quad(p+u*radius,p+v*radius,p+v*(radius-.08f),p+u*(radius-.08f),Bronze);
                }
            }
        }

        internal static void Beacon(BorderwoodGeometry g,Vector3 p,float size,Color flame)
        {
            var h=up*size;
            // Reserve the highest emission values for the flickering flame tips.
            flame.a=1;
            g.Spire(p,.8f*size,.68f*size,.25f*size,Basalt);
            g.Spire(p+h*.24f,.45f*size,.83f*size,.53f*size,Bronze);
            g.Spire(p+h*.76f,.89f*size,.85f*size,.16f*size,Brass);
            g.Spire(p+h*.93f,.73f*size,0,.85f*size,flame,7);
            for(int j=0;j<7;j++)
            {
                var d=Radial(j*360f/7)*size;
                var flameBase=p+h*.9f+d*.42f;
                float height=(j%2==0?1.27f:.7f)*size;
                g.Spire(flameBase,.27f*size,.17f*size,.32f*size,flame,5,0,d*.07f);
                g.Spire(flameBase+h*.32f+d*.07f,.17f*size,0,height-.32f*size,
                    new Color(1,.125f,.015f,1),5,0,d*.21f);
                g.Spire(p+h*.8f+d*.79f,.074f*size,0,.8f*size,Basalt,4);
            }
        }

        private static void Turret(BorderwoodGeometry g,Bounds bounds,int side)
        {
            var p=new Vector3(bounds.center.x,bounds.max.y-.38f,bounds.center.z);
            Color cloth=side<0?new Color(.032f,.108f,.34f,.035f):new Color(.34f,.033f,.025f,.035f);
            g.Spire(p,1.54f,1.48f,1.55f,Basalt,12);
            for(int i=0;i<12;i++)
            {
                var d=Radial(i*30+15);var t=Radial(i*30+105);
                var e=p+d*1.49f+up*.35f;
                g.Quad(e-t*.08f,e+t*.08f,e+t*.08f+up*.81f,e-t*.08f+up*.81f,Shade(Fire,.57f));
                g.Triangle(e+up*.81f-t*.08f,e+up*.81f+t*.08f,e+up*.98f,Shade(Fire,.57f));
                g.Spire(p+Radial(i*30)*1.48f,.1f,.095f,1.48f,Slate,5);
            }
            for(int k=0;k<12;k++)
            {
                float r=2.14f-k*.164f;
                var basePoint=p+up*(1.46f+k*.286f);
                g.Spire(basePoint,r,r-.205f,.346f,Shade(cloth,.46f+k*.028f),12);
                g.Spire(basePoint-up*.047f,r,r+.01f,.051f,k==0?Brass:Basalt,12);
                for(int j=0;j<12;j++)
                {
                    var u=Radial(j*30);
                    var t=Radial(j*30+90)*.024f;
                    var start=basePoint+u*(r+.06f);
                    var end=start-u*.164f+up*.286f;
                    g.Quad(start-t,start+t,end+t,end-t,Bronze);
                }
            }
            g.Spire(p+up*4.86f,.22f,.05f,1.6f,Bronze);
            g.Spire(p+up*6.4f,.12f,0,.32f,Brass);
            var flag=p+up*6.29f;
            Vector3 Fringe(float u,float v) => flag + right*(u*1.94f*side)
                + forward*(Mathf.Sin(u*8)*.16f) - up*(u*.32f+v*.63f+Mathf.Sin(u*6)*.082f);
            for(int j=0;j<8;j++)
            {
                float a=j/10f,b=(j+1)/10f;
                g.Quad(Fringe(a,0),Fringe(b,0),Fringe(b,.09f),Fringe(a,.09f),Brass);
                g.Quad(Fringe(a,.09f),Fringe(b,.09f),Fringe(b,1),Fringe(a,1),cloth);
            }
            g.Triangle(Fringe(.8f,0),Fringe(1,0),Fringe(.8f,.55f),cloth);
            g.Triangle(Fringe(.8f,.55f),Fringe(1,1),Fringe(.8f,1),cloth);
        }

        private void Shards(BorderwoodGeometry g,Vector3 p)
        {
            for(int j=0;j<14;j++)
            {
                var d=Radial(j*137.5f);
                var h=Range(.4f,1.9f);
                var b=p+d*Range(.66f,1.4f);
                var tint=Shade(Violet,Range(.25f,.91f));
                g.Spire(b,.19f,.12f,h,tint,5,j*80,d*h*.27f);
                g.Spire(b+d*h*.27f+up*h,.12f,0,.39f,Shade(tint,1.24f),5,j*80,d*.14f);
                for(int k=0;k<4;k++)
                {
                    var point=p+d*Range(1.7f,3.8f);
                    g.Spire(point,Range(.05f,.16f),0,Range(.05f,.17f),tint,5);
                }
            }
        }

        private void Verge(BorderwoodGeometry g,Texture2D mask,int side,int z)
        {
            bool forest=side*z<0;
            var straw=new Color(.53f,.31f,.10f,0);
            var grass=new Color(.13f,.24f,.06f,0);
            for (int j=0;j<1750;j++)
            {
                var point=new Vector3(side*Range(.2f,54),.005f,z*Range(4,54));
                if (Mathf.Abs(point.x)>29 && Mathf.Abs(point.z)<21) continue;
                if (mask.GetPixelBilinear(point.x/110+.5f,point.z/110+.5f).r < .41f) continue;
                float patch = Mathf.PerlinNoise(point.x*.32f+31,point.z*.32f+68);
                if (patch<.43f && j%5!=0) continue;
                bool scar=Mathf.Abs(point.x)<6;
                bool ruins=Mathf.Abs(point.z)<13;
                if (ruins && j%4!=0) continue;
                var tint = scar ? new Color(.20f,.1f,.26f,0) :
                    Color.Lerp(grass,straw,Range(.05f,.65f)+(forest?0:.45f));
                if (j%3==0 || ruins)
                {
                    var r=Range(.045f,.21f);
                    g.Spire(point,r,r*.49f,r*Range(.28f,.8f),Shade(Slate,Range(.45f,1.35f)),5,j);
                }
                if (ruins) continue;
                var h=Range(.08f,.32f)*(forest?1.12f:.84f);
                for (int i=0;i<9;i++)
                {
                    var dir=Radial(i*137.5f+j);
                    var blade=point+dir*Range(.02f,.24f);
                    var width=Radial(i*137.5f+j+90)*h*.105f;
                    var tip=blade + up*(h*Range(.55f,1.4f))+dir*h*.62f;
                    g.Triangle(blade-width,blade+width,tip,Shade(tint,Range(.46f,1.3f)));
                    if(i==1 && j%7==0)
                        g.Spire(tip,.038f,0,.068f,scar?Violet:forest?Brass:new Color(.65f,.24f,.087f,0),4);
                }
            }
        }

        // Continuous, irregular ridges avoid visible gaps between the playable walls and the sky.
        private void Ridge(BorderwoodGeometry g,int x,int z)
        {
            for(int edge=0;edge<2;edge++)
            {
                Vector3 outward=edge==0?right*x:forward*z;
                Vector3 across=edge==0?forward*z:right*x;
                const int width=72, depth=14;
                var grid=new Vector3[width+1,depth+1];
                for(int i=0;i<=width;i++)
                for(int j=0;j<=depth;j++)
                {
                    float u=i*1.55f+Range(-.49f,.49f);
                    float v=j*3.1f+Range(-.82f,.82f);
                    var p=outward*(56+v)+across*u;
                    float undulation=Mathf.PerlinNoise(p.x*.051f+30,p.z*.051f+15);
                    float ridge=1-Mathf.Abs(2*Mathf.PerlinNoise(p.x*.093f+20,p.z*.093f+25)-1);
                    float height=(8+17*undulation+ridge*5+Range(-1,1))*Mathf.SmoothStep(0,1,j/11f)-2.4f;
                    grid[i,j]=p+up*height;
                    if(i==0||j==0)continue;
                    var a=grid[i-1,j-1];var b=grid[i,j-1];var c=grid[i,j];var d=grid[i-1,j];
                    float slope=Mathf.Abs(Cross(b-a,d-a).normalized.y);
                    Color stone=Color.Lerp(new Color(.074f,.075f,.088f,0),new Color(.14f,.18f,.16f,0),slope);
                    float frost=Mathf.InverseLerp(15,21,height+slope*3);
                    stone=Color.Lerp(stone,new Color(.47f,.51f,.54f,0),frost);
                    g.Triangle(a,b,c,Shade(stone,Range(.85f,1.12f)));
                    g.Triangle(c,d,a,Shade(stone,Range(.85f,1.12f)));
                }
            }
        }

        private void Pines(Transform root,MeshRenderer source,bool dressingOnly)
        {
            var mesh=source.GetComponent<MeshFilter>().sharedMesh;
            for(int i=0;i<4;i++)
            for(int j=0;j<9;j++)
            {
                var rotation=Quaternion.Euler(0,90*i,0);
                var position=rotation*new Vector3((j-4)*16,Range(-1.3f,.6f),Range(65,72));
                var facing=rotation*Quaternion.Euler(0,Range(-13,13),0);
                var scale=new Vector3(Range(1.13f,1.65f),Range(1.39f,2.1f),1.6f);
                if (dressingOnly) continue;
                string name="SM_AF_DistantTreeline | ridge "+i+"-"+j;
                Transform child=root.Find(name);
                if(!child)
                {
                    child=new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer)).transform;
                    child.SetParent(root,false);
                }
                child.localPosition=position;
                child.localRotation=facing;
                child.localScale=scale;
                child.GetComponent<MeshFilter>().sharedMesh=mesh;
                var renderer=child.GetComponent<MeshRenderer>();
                renderer.sharedMaterials=source.sharedMaterials;
                renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }
    }
}
