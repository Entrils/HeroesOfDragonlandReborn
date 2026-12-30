using UnityEngine;
using static UnityEngine.Vector3;

namespace HeroesOfDragonland.Art.Editor
{
    // Baked vertex-colour props. Alpha encodes the existing Borderwood surface effects.
    internal sealed partial class BorderwoodWorkshop
    {
        private readonly BorderwoodGeometry g = new();
        private static readonly Color Oak = new(.39f,.185f,.073f,0), Bark = new(.16f,.075f,.037f,0),
            End = new(.69f,.42f,.19f,0), Iron = new(.095f,.115f,.135f,0), Steel = new(.39f,.47f,.51f,0),
            Gilt = new(.87f,.52f,.135f,.16f), Stone = new(.32f,.355f,.39f,0), Moss = new(.21f,.31f,.104f,0),
            Linen = new(.8f,.67f,.42f,0), Teal = new(.044f,.30f,.32f,0), Red = new(.59f,.085f,.042f,0),
            Clay = new(.68f,.235f,.09f,0), Glow = new(1,.54f,.115f,.78f);
        internal Mesh Bake(string name) => g.Bake("BW128_" + name);

        private void Box(Vector3 center, Vector3 size, Color tint, float yaw = 0)
        {
            var half = Quaternion.Euler(0,yaw,0) * right * (size.x*.5f);
            Beam(center-half,center+half,size.y,size.z,tint);
        }

        // Rectangular beams also form braces, handles, spokes, and the rim segments of wheels.
        private void Beam(Vector3 a, Vector3 b, float height, float depth, Color color)
        {
            var axis = (b-a).normalized;
            var z = Cross(axis, Mathf.Abs(axis.y) > .97f ? forward : up).normalized;
            var y = Cross(z,axis) * (height*.5f);
            z *= depth*.5f;
            g.Quad(a-y-z,a+y-z,b+y-z,b-y-z,color);
            g.Quad(a-y+z,b-y+z,b+y+z,a+y+z,color);
            g.Quad(a+y-z,a+y+z,b+y+z,b+y-z,color*1.08f);
            g.Quad(a-y-z,b-y-z,b-y+z,a-y+z,color*.75f);
            g.Quad(a-y-z,a-y+z,a+y+z,a+y-z,color*.9f);
            g.Quad(b-y-z,b+y-z,b+y+z,b-y+z,color*.9f);
        }

        private void Rim(Vector3 p, float r, float width, Color color, int sides = 16)
        {
            for (int i=0; i<sides; i++)
            {
                Vector3 Point(int k) => p + r * (right*Mathf.Cos(k*Mathf.PI*2/sides)+up*Mathf.Sin(k*Mathf.PI*2/sides));
                Beam(Point(i),Point(i+1),width,width,color);
            }
        }

        private void Cask(Vector3 p, float s, bool cracked)
        {
            for (int i=0;i<14;i++)
            {
                if (cracked && (i==6 || i==7 || i==12)) continue;
                var a=BorderwoodGeometry.Radial(i*360f/14)*s;
                var b=BorderwoodGeometry.Radial((i+.965f)*360/14)*s;
                var mid=p+up*(.49f*s); var cap=p+up*(.98f*s);
                Color wood = Color.Lerp(Oak,End,.13f*(i%4));
                g.Quad(p+a*.32f,p+b*.32f,mid+b*.39f,mid+a*.39f,wood);
                g.Quad(mid+a*.39f,mid+b*.39f,cap+b*.32f,cap+a*.32f,wood);
                if (!cracked) g.Triangle(cap,cap+a*.32f,cap+b*.32f,Oak);
            }
            foreach (float h in new[]{.08f,.48f,.89f})
            {
                float radius=(h==.48f?.4f:.348f)*s;
                g.Spire(p+up*h*s,radius,radius,.06f*s,Iron,14);
                g.Spire(p+up*(h+.034f)*s-forward*radius,.022f*s,.022f*s,.02f*s,Steel,6);
            }
            if (!cracked) g.Spire(p+up*.98f*s+right*.14f*s,.046f*s,.04f*s,.025f*s,End);
        }

        private void Crate(Vector3 p, float s, bool cracked)
        {
            for(int i=0;i<5;i++)
            {
                var slat = p+right*((i-2)*.182f*s);
                if (cracked && i==2) continue;
                Box(slat+up*.455f*s,new Vector3(.174f,.89f,.88f)*s, i%2==0?Oak:Oak*.79f);
            }
            foreach(int d in new[]{-1,1})
            {
                var face=p+forward*(d*.46f*s);
                foreach(int k in new[]{-1,1})
                {
                    Box(face+right*k*.41f*s+up*.46f*s,new Vector3(.088f,.9f,.09f)*s,End);
                    Box(face+up*(.46f+.399f*k)*s,new Vector3(.83f,.09f,.09f)*s,End);
                    foreach(float y in new[]{.064f,.84f})
                        Box(face+new Vector3(k*.41f,y,d*.05f)*s,one*.045f*s,Iron);
                }
                Beam(face+new Vector3(-.368f,.105f,0)*s,face+new Vector3(cracked?.03f:.368f,cracked?.51f:.815f,0)*s,.092f*s,.085f*s,Linen*.73f);
            }
        }

        private void Amphora(Vector3 p, float s, Color glaze, bool cracked = false)
        {
            void Section(float h,float a,float b,float length,Color color)
                => g.Spire(p+up*h*s,a*s,b*s,length*s,color,12);
            Section(0,.18f,.32f,.44f,glaze);
            Section(.42f,.321f,.321f,.042f,Linen);
            Section(.46f,.32f,.295f,.085f,glaze);
            if(cracked) return;
            Section(.54f,.295f,.135f,.18f,glaze);
            Section(.72f,.135f,.12f,.11f,glaze);
            Section(.83f,.155f,.155f,.045f,Gilt);
            Section(.875f,.118f,.118f,.003f,Bark*.45f);
            foreach(int d in new[]{-1,1})
            {
                var outer=p+new Vector3(d*.365f,.7f,0)*s;
                Beam(p+new Vector3(d*.13f,.795f,0)*s,outer,.051f*s,.049f*s,glaze);
                Beam(outer,p+new Vector3(d*.29f,.5f,0)*s,.051f*s,.049f*s,glaze);
            }
        }

        private void Shield(Vector3 p, Color enamel)
        {
            Rim(p,.335f,.045f,Gilt,12);
            for (int i=0;i<12;i++)
            {
                Vector3 Edge(int k) => p + .33f*(right*Mathf.Cos(k*Mathf.PI/6)+up*Mathf.Sin(k*Mathf.PI/6));
                g.Triangle(p,Edge(i),Edge(i+1),i%3==0?enamel*.68f:enamel);
            }
            foreach(int d in new[]{-1,1})
            {
                Vector3 face=p+forward*.028f*d;
                Beam(face-right*.19f,face+right*.19f,.048f,.025f,Gilt);
                Beam(face-up*.24f,face+up*.24f,.048f,.025f,Gilt);
                Box(face,one*.12f,Steel,45);
            }
        }

        private void Palisade(bool cracked)
        {
            for (int i=-4;i<=4;i++)
            {
                var basePoint = right*i*.265f;
                float h = cracked && (i==0 || i==1 || i==-3) ? .55f : 1.24f + .12f*Mathf.Cos(i*4);
                g.Spire(basePoint,.153f,.142f,h,i%2==0?Oak:Bark*1.45f,8);
                g.Spire(basePoint+up*h,.142f,.018f,.29f,End,8,0,new Vector3(.04f,0,.03f));
            }
            foreach(int d in new[]{-1,1})
            {
                foreach(float h in new[]{.29f,.96f})
                {
                    if (cracked && h>.6f) continue;
                    Box(up*h+forward*.16f*d,new Vector3(2.48f,.145f,.086f),Bark);
                    for(int i=-2;i<=2;i++) Box(new Vector3(.52f*i,h,.211f*d),one*.058f,Steel);
                }
                if (!cracked) Shield(up*.87f+forward*.24f*d,Teal);
                foreach(int k in new[]{-1,1})
                    Beam(new Vector3(k*.92f,.045f,d*.42f),new Vector3(k*.92f,.85f,d*.13f),.12f,.13f,Oak);
            }
        }

        private void Masonry(bool cracked)
        {
            for(int row=0;row<4;row++)
            {
                int count=row%2==0?4:3;
                for(int i=0;i<count;i++)
                {
                    if (cracked && row>=2 && (i==1 || i==2 && row==3)) continue;
                    float w=2.24f/count;
                    var p=new Vector3(w*(i+.5f)-1.12f,.164f+.325f*row,0);
                    Box(p,new Vector3(w-.016f,.318f,.725f),Stone*(.78f+.08f*((i+row)%4)),(i%3-1)*2);
                    if(row==3) Box(p+up*.18f,new Vector3(w,.065f,.8f),Moss*.68f);
                    if(row==1 && i==1) foreach(int side in new[]{-1,1})
                        Box(p+forward*.375f*side,new Vector3(.52f,.065f,.05f),Gilt);
                }
            }
        }

        internal void Cover(int kind, int stage)
        {
            if (stage==2)
            {
                var rng=new System.Random(387+kind);
                for (int i=0;i<17;i++)
                {
                    var p=BorderwoodGeometry.Radial(i*77)*(.07f+.49f*(float)rng.NextDouble());
                    p.x*=kind<2?1.84f:1.04f;
                    var tint=kind==1?Stone:kind==4?Clay:i%5==0?Iron:Oak;
                    Box(p+up*.045f,new Vector3(.13f+.27f*(float)rng.NextDouble(),.065f+.08f*(float)rng.NextDouble(),.09f),tint*(.72f+i%4*.1f),i*37);
                }
                return;
            }
            bool cracked=stage==1;
            switch(kind)
            {
                case 0: Palisade(cracked); break;
                case 1: Masonry(cracked); break;
                case 2: Crate(right*.38f,.84f,false); Crate(left*.39f,.77f,cracked);
                    if(!cracked) Crate(up*.77f+left*.25f,.6f,false); break;
                case 3: Cask(right*.33f,1.08f,cracked); Cask(left*.38f,.81f,false); break;
                case 4: Amphora(left*.31f,1.25f,Teal,cracked); Amphora(right*.39f,.84f,Clay); break;
            }
        }

        internal void Fragment(bool stone) => Box(zero,new Vector3(.19f,.075f,.074f),stone?Stone:End,18);
    }
}
