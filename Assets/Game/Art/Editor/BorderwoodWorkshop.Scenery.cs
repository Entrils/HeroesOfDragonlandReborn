using UnityEngine;
using static UnityEngine.Vector3;

namespace HeroesOfDragonland.Art.Editor
{
    internal sealed partial class BorderwoodWorkshop
    {
        private void Lantern(Vector3 center, float s)
        {
            foreach(int d in new[]{-1,1})
            {
                Box(center+up*(.205f*s*d), new Vector3(.33f,.06f,.33f)*s,Iron);
                foreach(int k in new[]{-1,1}) Box(center+new Vector3(d*.123f,0,k*.123f)*s,
                    new Vector3(.029f,.42f,.029f)*s,Gilt);
            }
            Box(center,new Vector3(.23f,.38f,.23f)*s,Glow);
            g.Spire(center+up*.22f*s,.25f*s,.04f*s,.16f*s,Iron,4,45);
            Rim(center+up*.412f*s,.07f*s,.019f*s,Gilt,8);
        }

        private void Wheel(Vector3 hub, float r)
        {
            Rim(hub,r,.084f,Oak);
            Rim(hub,r+.045f,.032f,Iron);
            for (int j=0;j<10;j++)
            {
                float a=j*Mathf.PI/5;
                Beam(hub,hub+r*(right*Mathf.Cos(a)+up*Mathf.Sin(a)),.044f,.058f,End*.8f);
            }
            Box(hub,new Vector3(.19f,.19f,.25f),Iron,0);
            Box(hub,new Vector3(.11f,.11f,.286f),Gilt);
        }

        internal void Caravan()
        {
            foreach(int d in new[]{-1,1})
            {
                Beam(new Vector3(-1,.52f,d*.42f),new Vector3(2.18f,.13f,d*.42f),.102f,.094f,Bark);
                Wheel(new Vector3(-.12f,.58f,d*.68f),.518f);
                for (int j=0;j<3;j++)
                    Box(new Vector3(0,.66f+.135f*j,d*.54f),new Vector3(2.16f,.12f,.064f),j==1?Oak:Oak*.76f);
                foreach(int k in new[]{-1,1})
                {
                    Box(new Vector3(.95f*k,.83f,d*.58f),new Vector3(.075f,.69f,.064f),End);
                    Box(new Vector3(.95f*k,.93f,d*.62f),one*.05f,Steel);
                }
                Box(new Vector3(1.02f*d,.77f,0), new Vector3(.06f,.45f,1.08f),Bark);
            }
            Box(new Vector3(0,.56f,0),new Vector3(2.16f,.09f,1.09f),Oak);
            Crate(new Vector3(-.48f,.61f,0),.9f,false);
            Cask(new Vector3(.32f,.61f,.13f),.84f,false);
            Amphora(new Vector3(.76f,.63f,-.21f),.65f,Red);
            for(int i=0;i<5;i++)
            {
                float h=.94f+.055f*i;
                Box(new Vector3(.4f,h,-.33f),new Vector3(.73f,.052f,.23f),i%2==0?Teal:Linen);
            }
            Beam(new Vector3(-.92f,1,-.53f),new Vector3(-.92f,1.94f,-.53f),.06f,.065f,Oak);
            Lantern(new Vector3(-.92f,1.99f,-.53f),.82f);
        }

        internal void Smithy()
        {
            var stump=left*.53f;
            g.Spire(stump,.38f,.33f,.58f,Bark,12);
            g.Spire(stump+up*.55f,.34f,.34f,.04f,End,12);
            Box(stump+up*.64f,new Vector3(.69f,.12f,.37f),Iron);
            Box(stump+up*.77f,new Vector3(.42f,.2f,.29f),Iron);
            Box(stump+up*.94f,new Vector3(.81f,.19f,.38f),Steel*.65f);
            foreach(int d in new[]{-1,1})
                g.Triangle(stump+new Vector3(.37f,1.03f,d*.18f),stump+new Vector3(.84f,1.03f,0),stump+new Vector3(.37f,.87f,d*.18f),Steel);
            Box(stump+new Vector3(-.13f,1.108f,0),new Vector3(.16f,.158f,.29f),Iron);
            Beam(stump+new Vector3(-.13f,1.1f,0),stump+new Vector3(-.5f,.98f,-.37f),.052f,.053f,End);
            Vector3 pit=right*.73f;
            g.Spire(pit,.5f,.43f,.61f,Stone*.56f,10);
            g.Spire(pit+up*.6f,.46f,.46f,.096f,Iron,10);
            for (int i=0;i<18;i++)
            {
                Vector3 p=pit+BorderwoodGeometry.Radial(i*137.5f)*(.091f*(i%5))+up*.705f;
                Box(p,new Vector3(.145f,.108f,.135f),i%3==0?Glow:Bark*.5f,i*68);
                if (i%3==1) g.Spire(p,.066f,0,.2f+.044f*(i%4),new Color(1,.27f,.048f,1),5);
            }
            Beam(pit+new Vector3(-.42f,1.04f,.18f),pit+new Vector3(.58f,.78f,.08f),.05f,.07f,Iron);
            foreach(float y in new[]{.16f,.48f}) g.Spire(stump+up*y,.376f,.376f,.057f,Iron,12);
            for(int j=0;j<7;j++)
            {
                var p=new Vector3(-.67f+.165f*(j%4),.065f+.112f*(j/4),-.49f);
                Box(p,new Vector3(.157f,.108f,.215f),j%3==0?Gilt:Steel*.65f);
                Box(p+up*.062f,new Vector3(.096f,.019f,.17f),j%3==0?End:Steel);
            }
            Box(new Vector3(.677f,.67f,.55f),new Vector3(1.02f,.078f,.09f),Bark);
            for(int j=0;j<6;j++)
                Beam(new Vector3(.35f+.15f*j,.03f,.52f),new Vector3(.15f+.15f*j,1.37f+.07f*j,.61f),.046f,.06f,Steel*.55f);
        }

        internal void WayShrine()
        {
            g.Spire(zero,.66f,.58f,.18f,Stone,8);
            g.Spire(up*.18f,.47f,.34f,.24f,Stone*.78f,8);
            g.Spire(up*.42f,.27f,.18f,.66f,Stone,6);
            g.Spire(up*1.04f,.26f,.26f,.087f,Gilt,8);
            Rim(up*1.49f,.389f,.092f,Stone,16);
            Rim(up*1.49f,.311f,.038f,Gilt,16);
            for(int i=0;i<4;i++)
            {
                var a=i*Mathf.PI*.5f; var n=right*Mathf.Cos(a)+up*Mathf.Sin(a);
                Beam(up*1.49f+n*.36f,up*1.49f+n*.51f,.065f,.085f,Gilt);
            }
            Beam(up*1.8f,up*1.55f,.015f,.015f,Gilt);
            g.Spire(up*1.345f,.018f,.105f,.142f,Glow,6);
            g.Spire(up*1.487f,.105f,.018f,.142f,Glow,6);
            for(int i=-2;i<=2;i++)
            {
                var p=up*.18f+BorderwoodGeometry.Radial(180+i*18)*.515f;
                float h=.14f+.061f*(i*i%3);
                g.Spire(p,.041f,.039f,h,Linen,7);
                g.Spire(p+up*h,.023f,0,.082f,Glow,6);
            }
            Amphora(new Vector3(.72f,0,.02f),.5f,Teal);
            Amphora(new Vector3(-.67f,0,-.17f),.41f,Clay);
        }

        internal void Waypost()
        {
            Box(up*.98f,new Vector3(.13f,1.96f,.14f),Oak);
            foreach(int d in new[]{-1,1})
            {
                float y=1.48f+.145f*d;
                Box(new Vector3(.182f*d,y,0),new Vector3(1.1f,.243f,.09f),d>0?Teal:Red);
                foreach(int k in new[]{-1,1})
                {
                    var p=new Vector3(d*.56f,y,k*.05f);
                    Beam(p+up*.078f,p+right*d*.112f,.035f,.02f,Gilt);
                    Beam(p-up*.078f,p+right*d*.112f,.035f,.02f,Gilt);
                    Box(p-right*d*.31f,new Vector3(.25f,.025f,.02f),Gilt);
                }
            }
            Lantern(up*2.08f,.75f);
            Wheel(new Vector3(-.34f,.45f,-.23f),.388f);
        }

        internal void Bunting()
        {
            for(int i=0;i<13;i++)
            {
                Vector3 Tip(int k) => new Vector3((k-6.5f)*.39f, -.57f*Mathf.Sin(Mathf.PI*k/13),0);
                var a=Tip(i); var b=Tip(i+1);
                Beam(a,b,.022f,.027f,Bark);
                var fabric=i%3==0?Teal:i%3==1?Red:Linen;
                var point=(a+b)*.5f+down*(.4f+.09f*(i%2));
                g.Triangle(a,b,point,fabric);
                g.Triangle(a+down*.05f+right*.1f+back*.01f,b+down*.05f+left*.1f+back*.01f,point+up*.21f+back*.01f,Gilt);
            }
            foreach(int d in new[]{-1,1}) Lantern(new Vector3(2.535f*d,-.245f,0),.79f);
        }

        internal void WildGarden(int variant)
        {
            var rng=new System.Random(1016+variant);
            float R() => (float)rng.NextDouble();
            for(int i=0;i<7;i++)
            {
                Vector3 p=BorderwoodGeometry.Radial(i*137f)*R()*.68f;
                Box(p+up*.036f,new Vector3(.21f+R()*.19f,.126f,.13f+R()*.18f),Stone*(.5f+.41f*R()),R()*180);
                for(int j=0;j<5;j++)
                {
                    var a=BorderwoodGeometry.Radial(j*72+i*51);
                    var tip=p+up*(.18f+R()*.35f)+a*(.09f+.23f*R());
                    var green=Color.Lerp(Moss,Teal,R()*.54f);
                    green.a=240f/255;
                    g.Blade(p,Cross(a,up)*.048f,tip,green,green);
                }
                if(variant%2==0)
                {
                    var head=p+up*(.28f+.17f*R());
                    Beam(p,head,.012f,.012f,Moss);
                    for(int j=0;j<5;j++)
                    {
                        var dir=BorderwoodGeometry.Radial(j*72);
                        g.Triangle(head,head+dir*.081f+up*.047f,head+dir*.065f+Cross(dir,up)*.047f+up*.021f,
                            variant==0?Linen:new Color(.65f,.29f,.83f,0));
                    }
                    g.Spire(head,.024f,.018f,.043f,Gilt,5);
                }
                else
                {
                    var h=.12f+.16f*R();
                    g.Spire(p,.03f,.019f,h,Linen,6);
                    g.Spire(p+up*h,.098f,.033f,.081f,variant==1?Red:Clay,8);
                    g.Spire(p+up*(h+.081f),.025f,.018f,.01f,Linen,5);
                }
            }
        }
    }
}
