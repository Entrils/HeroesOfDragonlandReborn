using System;
using HeroesOfDragonland.Multiplayer;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering;

namespace HeroesOfDragonland.Art.Editor
{
    public static class BorderwoodOutworksBuilder
    {
        private const string Folder = "Assets/Art/Borderwood/Resources";
        private const string Path = Folder + "/BorderwoodOutworks.prefab";
        private static readonly string[] Names = { "Palisade", "Breastwork", "Freight", "Kegs", "Amphorae" };
        private static readonly byte[] Strength = { 66, 94, 34, 29, 17 };
        private static readonly Vector3[] Volumes =
        {
            new(2.42f,1.42f,.52f), new(2.24f,1.36f,.74f), new(1.54f,1.17f,.8f),
            new(1.42f,1,.69f), new(1.32f,.92f,.65f)
        };

        [MenuItem("Heroes of Dragonland/Map/Bake M128 outworks")]
        public static void Bake()
        {
            if (Application.isPlaying) throw new InvalidOperationException("Exit Play Mode first.");
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/Art/Borderwood","Resources");
            var material = AssetDatabase.LoadAssetAtPath<Material>(BorderwoodSurface.Folder + "BorderwoodAccents.mat");
            if (!material || !material.IsKeywordEnabled("_DETAIL")) throw new InvalidOperationException("Missing Borderwood detail material");
            var preview = EditorSceneManager.NewPreviewScene();
            try
            {
                var root = new GameObject("BorderwoodOutworks");
                SceneManager.MoveGameObjectToScene(root,preview);
                Build(root.transform,material);
                PrefabUtility.SaveAsPrefabAsset(root,Path,out bool ok);
                if (!ok) throw new InvalidOperationException("Outworks bake failed");
            }
            finally { EditorSceneManager.ClosePreviewScene(preview); }
        }

        private static void Build(Transform parent, Material material)
        {
            Mesh BakeProp(string key, Action<BorderwoodWorkshop> build)
            {
                var prop = new BorderwoodWorkshop();
                build(prop);
                return prop.Bake(key);
            }
            var forms = new Mesh[Names.Length,3];
            for(int kind=0;kind<Names.Length;kind++)
                for(int state=0;state<3;state++)
                    forms[kind,state]=BakeProp(Names[kind]+state,p=>p.Cover(kind,state));
            var wood=BakeProp("Splinter",p=>p.Fragment(false));
            var stone=BakeProp("Shard",p=>p.Fragment(true));
            var cart=BakeProp("Caravan",p=>p.Caravan());
            var forge=BakeProp("Smithy",p=>p.Smithy());
            var shrine=BakeProp("Shrine",p=>p.WayShrine());
            var sign=BakeProp("Waypost",p=>p.Waypost());
            var flags=BakeProp("Bunting",p=>p.Bunting());
            var gardens=new Mesh[4];
            for(int i=0;i<4;i++) gardens[i]=BakeProp("Garden"+i,p=>p.WildGarden(i));

            int index=0, serial=0;
            foreach(int side in new[]{1,-1})
            {
                GameObject Place(Mesh mesh,float x,float z,float yaw, float height=0)
                {
                    var item=new GameObject(mesh.name+"_"+serial++,typeof(MeshFilter),typeof(MeshRenderer));
                    item.transform.SetParent(parent,false);
                    item.transform.SetPositionAndRotation(new Vector3(side*x,height,side*z),Quaternion.Euler(0,yaw+(side==1?0:180),0));
                    item.GetComponent<MeshFilter>().sharedMesh=mesh;
                    var renderer=item.GetComponent<MeshRenderer>();
                    renderer.sharedMaterial=material;
                    renderer.shadowCastingMode=ShadowCastingMode.On;
                    renderer.lightProbeUsage=LightProbeUsage.Off;
                    renderer.reflectionProbeUsage=ReflectionProbeUsage.Off;
                    return item;
                }
                void Barricade(int kind,float x,float z,float yaw)
                {
                    var item=Place(forms[kind,0],x,z,yaw);
                    Solid(item,Volumes[kind]);
                    var cover=item.AddComponent<BreakableCover>();
                    cover.Configure(index++,Strength[kind],forms[kind,1],forms[kind,2],kind==1 || kind==4?stone:wood);
                }
                // Main gate, parapet and camp entrances retain their central travel lanes.
                Barricade(0,26.6f,3.8f,73); Barricade(0,26.6f,-3.8f,107);
                Barricade(2,27.7f,10.8f,-8); Barricade(3,27.7f,-10.7f,21);
                Barricade(4,22.3f,-5.85f,18); Barricade(2,11.8f,7.15f,-12);
                Barricade(1,13.2f,-6.8f,18); Barricade(3,6.1f,-6.88f,8);
                Barricade(4,9.64f,3.54f,83); Barricade(1,14.6f,14.45f,64);
                Barricade(0,7.4f,18.75f,-22); Barricade(2,27.9f,-17.6f,79);

                Solid(Place(cart,43.35f,13.32f,178),new Vector3(2.17f,1.29f,1.36f));
                Solid(Place(forge,41.25f,-13.44f,180),new Vector3(2.38f,1,1.25f));
                Solid(Place(shrine,12.5f,-13.6f,25),new Vector3(1.04f,1.59f,.88f));
                Solid(Place(shrine,27.83f,6.65f,90),new Vector3(1.04f,1.59f,.88f));
                Solid(Place(sign,22.13f,12.58f,-56),new Vector3(.43f,1.98f,.38f));
                Solid(Place(sign,6.85f,-15,21),new Vector3(.43f,1.98f,.38f));
                Place(flags,31.02f,-8.65f,90,3.37f);
                Place(flags,42.4f,-8.8f,90,3.64f);
                Place(flags,46.6f,14.12f,0,3.33f);
                Place(flags,29.03f,8.85f,90,3.15f);
                // Small ground details avoid the centre of paths. No collision or navigation cost.
                var patches = new Vector2[] { new(25.5f,4.95f),new(27.5f,-5.1f),new(22.5f,7.55f),
                    new(10,-7.72f),new(10.3f,7.63f),new(8.7f,3.4f),new(14.8f,-8f),new(12,-14.5f),
                    new(17,17.4f),new(26.9f,16.3f),new(29,-19.2f),new(32,22),new(26.9f,23.2f),
                    new(22,25),new(18.9f,-22),new(15.7f,-27),new(26,13.22f),new(14.15f,-9.6f),
                    new(26.3f,-6.7f),new(20.9f,13.68f),new(24.4f,-11f),new(33.5f,-22.3f),
                    new(5.4f,16.8f),new(13.8f,11.6f),new(9.2f,-12.1f),new(6.6f,-5.1f) };
                for(int i=0;i<patches.Length;i++)
                {
                    var place=patches[i];
                    var patch=Place(gardens[i%4],place.x,place.y,137*i);
                    patch.GetComponent<MeshRenderer>().shadowCastingMode=ShadowCastingMode.Off;
                    patch.transform.localScale=Vector3.one*(.77f+.12f*(i%5));
                }
            }
            if(index!=NetworkMatch.CoverCapacity) throw new InvalidOperationException("Slot capacity mismatch.");
        }

        private static void Solid(GameObject item,Vector3 size)
        {
            var box=item.AddComponent<BoxCollider>();
            box.size=size;
            box.center=Vector3.up*(size.y*.5f);
            var obstacle=item.AddComponent<NavMeshObstacle>();
            obstacle.shape=NavMeshObstacleShape.Box;
            obstacle.size=size;
            obstacle.center=box.center;
            obstacle.carving=true;
            obstacle.carveOnlyStationary=false;
        }
    }
}
