using System;
using System.Collections.Generic;
using System.Numerics;

namespace HeroesOfDragonland.Multiplayer
{
    // Flat-shaded masonry. Packed AARRGGBB, alpha is the Borderwood emissive channel.
    internal sealed class WatchtowerGeometry
    {
        internal readonly List<Vector3> Points = new List<Vector3>();
        internal readonly List<uint> Tints = new List<uint>();
        internal readonly List<int> Faces = new List<int>();
        private static readonly Vector3 Up = Vector3.UnitY;
        private static readonly uint[] Stones = { 0x555962, 0x65696b, 0x595b5e, 0x747673, 0x626671, 0x6a6862 };
        private const uint Iron = 0x23252e, Gold = 0x22dc9339, Trim = 0x99938a, Oak = 0x583119;
        private readonly Random dice = new Random(421);

        private static Vector3 Radial(float degrees)
        {
            double a = degrees * Math.PI / 180;
            return new Vector3((float)Math.Sin(a), 0, (float)Math.Cos(a));
        }

        private void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, uint tint)
        {
            int n = Points.Count;
            Points.Add(a); Points.Add(b); Points.Add(c); Points.Add(d);
            for (int i = 0; i < 4; i++) Tints.Add(tint);
            Faces.Add(n); Faces.Add(n + 1); Faces.Add(n + 2);
            Faces.Add(n); Faces.Add(n + 2); Faces.Add(n + 3);
        }

        internal void Box(Vector3 center, Vector3 x, Vector3 y, Vector3 z, uint tint)
        {
            x *= .5f; y *= .5f; z *= .5f;
            for (int i = 0; i < 3; i++)
            {
                var a = center + z;
                var b = center - z;
                Quad(a-x-y, a+x-y, a+x+y, a-x+y, tint);
                Quad(b+x-y, b-x-y, b-x+y, b+x+y, tint);
                var swap = x; x = y; y = z; z = swap;
            }
        }

        private void Stone(float bearing, float width, float bottom, float top, float inside, float outside, uint tint)
        {
            var l = Radial(bearing - width * .5f);
            var r = Radial(bearing + width * .5f);
            var a = l * outside + Up * bottom;
            var b = r * outside + Up * bottom;
            var c = r * inside + Up * bottom;
            var d = l * inside + Up * bottom;
            var h = Up * (top - bottom);
            Quad(a,b,b+h,a+h,tint); Quad(b,c,c+h,b+h,tint);
            Quad(c,d,d+h,c+h,tint); Quad(d,a,a+h,d+h,tint);
            Quad(a+h,b+h,c+h,d+h,tint); Quad(d,c,b,a,tint);
        }

        private void Ring(float y, float height, float radius, uint color)
        {
            for (int i = 0; i < 24; i++) Stone(i*15, 15, y, y+height, radius-.23f, radius, color);
        }

        private void Banner(float angle, uint cloth, uint light)
        {
            var n = Radial(angle);
            var t = Radial(angle+90);
            var p = n*1.55f + Up*4.25f;
            Box(p, t*.88f, Up*.075f, n*.075f, Gold);
            Box(p-Up*.76f, t*.67f, Up*1.52f, n*.035f, cloth);
            for (int i = -1; i <= 1; i+=2)
            {
                Box(p+t*(i*.30f)-Up*.76f+n*.023f, t*.027f, Up*1.52f, n*.018f, Gold);
                var q = p-Up*1.5f+n*.019f;
                Quad(q, q+t*(i*.335f), q+t*(i*.335f)-Up*.34f, q+t*(i*.01f)-Up*.08f, cloth);
                var edge = p-Up*.82f+n*.045f;
                Box(edge+t*(i*.111f), t*.057f-Up*(i*.048f), Up*.32f+t*(i*.19f), n*.022f, Gold);
            }
            Box(p-Up*.52f+n*.045f, t*.14f-Up*.14f, t*.14f+Up*.14f, n*.05f, light);
            Box(p-Up*1.18f+n*.04f, t*.47f, Up*.04f, n*.025f, Gold);
        }

        private void Door(uint light)
        {
            var x = Vector3.UnitX;
            var z = Vector3.UnitZ;
            Box(z*1.63f+Up*.089f,x*1.78f,Up*.18f,z*.46f,Trim);
            Box(z*1.93f+Up*.055f,x*1.96f,Up*.11f,z*.24f,Iron);
            for (int i = -4; i <= 4; i++)
            {
                float height = 1.55f + (float)Math.Sqrt(.36 - i*i*.0169);
                Box(z*1.536f+x*(i*.13f)+Up*(height*.5f),x*.124f,Up*height,z*.09f,i%2==0?Oak:0x754727u);
            }
            for (int i = -1; i <= 1; i+=2)
                for (int j=0; j<5; j++)
                    Box(z*1.48f+x*(i*.72f)+Up*(j*.31f+.155f), x*.255f,Up*.30f,z*.32f,Trim);
            for (int i = -5; i<=5; i++)
            {
                var a = Radial(i*16.36f);
                var r = x*a.X + Up*a.Z;
                Box(z*1.48f+Up*1.55f+r*.726f, (x*a.Z-Up*a.X)*.199f, r*.26f, z*.33f, i==0?Gold:Trim);
            }
            for (int i=0; i<3; i++)
                Box(z*1.596f+Up*(.32f+i*.54f),x*1.17f,Up*.077f,z*.055f,Iron);
            Box(z*1.64f+Up*1.13f, (x-Up)*.16f,(x+Up)*.16f,z*.076f,Gold);
            Box(z*1.69f+Up*1.13f, (x-Up)*.095f,(x+Up)*.095f,z*.038f,light);
            var pad = z*WatchtowerRules.LandingDistance + Up*.067f;
            for (int i=0; i<32; i++)
            {
                var a = Radial(i*11.25f);
                var b = Radial(i*11.25f+10.5f);
                Quad(pad+a*.88f,pad+b*.88f,pad+b*.82f,pad+a*.82f,light);
                if (i%4==0) Box(pad+a*.69f, Radial(i*11.25f+90)*.07f,Up*.012f,a*.17f,Gold);
            }
        }

        internal void Build(bool blue, bool ruined)
        {
            uint cloth = blue ? 0x1045abu : 0x981e14u;
            uint light = blue ? 0xcb4fdaffu : 0xcaff6431u;
            Ring(.01f,.25f,1.66f,Iron);
            Ring(.26f,.13f,1.63f,Trim);
            for (int row=0; row<12; row++)
            {
                float y = .39f + row*.32f;
                for (int i=0;i<16;i++)
                {
                    // Offset courses need a supporting block below each exposed end.
                    if (ruined && row > 0 && !(row == 1 && (i < 3 || i == 6 || (i >= 9 && i < 13))
                        || row == 2 && (i == 1 || i == 11))) continue;
                    Stone(i*22.5f+(row%2)*11.25f,22.16f,y,y+.31f,1.08f,
                        1.46f + dice.Next(5)*.012f,Stones[dice.Next(Stones.Length)]);
                }
            }
            if (ruined)
            {
                for (int i=0;i<90;i++)
                {
                    var n=Radial(i*137.5f);
                    float radius=dice.Next(21)*.1f;
                    var tangent=Vector3.Cross(Up,n);
                    Box(n*radius+Up*(.67f-.29f*radius), tangent*.43f,(Up-n*.38f)*.33f,
                        (n+Up*.38f)*.48f,Stones[dice.Next(Stones.Length)]);
                }
                return;
            }

            Ring(.44f,3.8f,1.22f,Iron);
            Ring(2.49f,.12f,1.54f,Iron);
            Ring(2.53f,.035f,1.56f,Gold);
            Door(light);
            for (int i=0;i<6;i++) Banner(i*60+30,cloth,light);
            Ring(4.20f,.2f,1.57f,Trim);
            Ring(4.40f,.35f,1.54f,Iron);
            Ring(4.75f,.22f,1.8f,Trim);
            Ring(4.96f,.06f,1.81f,Gold);
            Ring(5.02f,.91f,1.34f,Iron);
            // Each pair of jambs leaves a narrow recessed slit at the exact firing bearing.
            for (int i=0;i<WatchtowerRules.Windows;i++)
            {
                float a=i*360f/WatchtowerRules.Windows;
                Stone(a,12,5.08f,5.83f,1.34f,1.39f,0xcbff9829);
                Stone(a-9,11.8f,5.02f,5.93f,1.32f,1.74f,Stones[i%6]);
                Stone(a+9,11.8f,5.02f,5.93f,1.32f,1.74f,Stones[(i+2)%6]);
                Stone(a+15,9,4.29f,4.76f,1.36f,1.75f,Stones[i%6]);
                Stone(a+15,14,6.20f,6.80f,1.31f,1.76f,Stones[(i+1)%6]);
                Stone(a+15,15,6.80f,6.91f,1.28f,1.8f,Trim);
            }
            Ring(5.93f,.18f,1.8f,Trim);
            Ring(6.11f,.10f,1.77f,Iron);
            for (int i=0;i<17;i++)
            {
                float x=(i-8)*.173f;
                float depth=2*(float)Math.Sqrt(1.56f*1.56f-x*x);
                Box(Up*6.055f+Vector3.UnitX*x,Vector3.UnitX*.17f,Up*.13f,Vector3.UnitZ*depth,Oak);
            }
            Box(Up*7.12f,Vector3.UnitX*.08f,Up*2.27f,Vector3.UnitZ*.08f,Oak);
            Box(Up*8.26f,Vector3.UnitX*.15f,Up*.16f,Vector3.UnitZ*.15f,Gold);
            // Wind-swept split standard, with a bright stitched edge.
            for(int i=0;i<10;i++)
            {
                var a = new Vector3(i*.171f,8.12f-i*.013f,(float)Math.Sin(i*.64f)*.16f);
                var b = new Vector3((i+1)*.171f,8.12f-(i+1)*.013f,(float)Math.Sin((i+1)*.64f)*.16f);
                Quad(a,b,b-Up*.05f,a-Up*.05f,Gold);
                Quad(a-Up*.05f,b-Up*.05f,b-Up*(i<7?.7f:.24f),a-Up*(i<7?.7f:.24f),cloth);
                if(i>=7) Quad(a-Up*.5f,b-Up*.5f,b-Up*.7f,a-Up*.7f,cloth);
            }
        }

        internal void Fragment(bool timber)
        {
            Box(Vector3.Zero, Vector3.UnitX * (timber ? .19f : .63f), Up * (timber ? 1.24f : .41f),
                Vector3.UnitZ * (timber ? .22f : .49f), timber ? Oak : Stones[1]);
        }

        internal void Arrow()
        {
            var x=Vector3.UnitX;
            var z=Vector3.UnitZ;
            Box(-z*.42f,x*.052f,Up*.052f,z*.84f,0x93f6b049);
            Box(-z*.75f,x*.16f,Up*.05f,z*.18f,Trim);
            Box(-z*.75f,x*.05f,Up*.16f,z*.18f,Trim);
            Box(-z*.06f,x*.10f,Up*.10f,z*.14f,0xcbfff2b1);
        }
    }
}
