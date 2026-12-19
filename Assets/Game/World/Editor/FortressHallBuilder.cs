using System;
using System.Linq;
using HeroesOfDragonland.Multiplayer;
using HeroesOfDragonland.Teams;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace HeroesOfDragonland.World.Editor
{
    internal static class FortressHallBuilder
    {
        private const string Kit = "Assets/Art/Environment/Prefabs/FortressRuins/SM_FR_";
        private const string Materials = "Assets/Art/Materials/Environment/";
        private const string AssetPath = "Assets/Art/Environment/Prefabs/FortressRuins/PV_FortressHalls.prefab";
        private const string RootName = "Fortress halls and drill yard";
        private const float OuterZ = 16.8f;

        private static Material Mat(string path) => AssetDatabase.LoadAssetAtPath<Material>(Materials + path + ".mat");
        private static Material Timber => Mat("FortressRuins/M_FR_Wood");
        private static Material Iron => Mat("FortressRuins/M_FR_Iron");
        private static Material Stone => Mat("FortressRuins/M_FR_Stone");

        private static Transform Group(Transform parent, string name)
        {
            var obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            return obj.transform;
        }

        private static Transform Piece(Transform parent, string name, Vector3 pos, Vector3 size, Material mat,
            bool solid = false, PrimitiveType shape = PrimitiveType.Cube)
        {
            var obj = GameObject.CreatePrimitive(shape);
            obj.name = name;
            obj.transform.SetParent(parent, false);
            obj.transform.localPosition = pos;
            obj.transform.localScale = size;
            obj.GetComponent<MeshRenderer>().sharedMaterial = mat;
            if (!solid) Object.DestroyImmediate(obj.GetComponent<Collider>());
            return obj.transform;
        }

        private static Transform Prop(Transform parent, string model, Vector3 pos, float yaw, Vector3 scale,
            bool solid = false)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(Kit + model + ".prefab");
            if (!asset) throw new InvalidOperationException("Missing fortress kit piece " + model);
            var obj = (GameObject)PrefabUtility.InstantiatePrefab(asset, parent);
            obj.transform.SetLocalPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0));
            obj.transform.localScale = scale;
            foreach (var collider in obj.GetComponentsInChildren<Collider>())
            {
                collider.enabled = solid;
                PrefabUtility.RecordPrefabInstancePropertyModifications(collider);
            }
            return obj.transform;
        }

        private static void Wall(Transform room, Vector3 start, Vector3 end)
        {
            Vector3 delta = end - start;
            float length = delta.magnitude;
            float yaw = Mathf.Abs(delta.z) > .01f ? 90 : 0;
            int bays = Mathf.CeilToInt(length / 3.8f);
            for (int i = 0; i < bays; i++)
            {
                Vector3 center = Vector3.Lerp(start, end, (i + .5f) / bays);
                Prop(room, "WallStraight", center, yaw, new Vector3(length / bays / 4f, 1.17f, .52f));
                Prop(room, "Battlement", center + Vector3.up * 3.46f, yaw,
                    new Vector3(length / bays / 4f, .51f, .62f));
            }
            var block = Group(room, "Continuous masonry").gameObject;
            block.transform.localPosition = (start + end) / 2 + Vector3.up * 1.83f;
            block.transform.localRotation = Quaternion.Euler(0,yaw,0);
            block.AddComponent<BoxCollider>().size = new Vector3(length + .13f, 3.8f, .65f);
            var nav = block.AddComponent<NavMeshModifier>();
            nav.overrideArea = true;
            nav.area = NavMesh.GetAreaFromName("Not Walkable");
        }

        private static void Beam(Transform parent, string name, Vector3 a, Vector3 b, float width, Material material)
        {
            var span = b - a;
            Piece(parent, name, (a+b)/2, new Vector3(width,width,span.magnitude), material)
                .localRotation = Quaternion.LookRotation(span);
        }

        private static void Hall(Transform root, int side)
        {
            var hall = Group(root, side > 0 ? "Council hall" : "Armoury hall");
            float z = side * 14.4f, outer = side * OuterZ;
            Wall(hall, new Vector3(-.6f,0,side*11.8f), new Vector3(-.6f,0,outer));
            Wall(hall, new Vector3(9,0,side*11.8f), new Vector3(9,0,outer));
            Wall(hall, new Vector3(-.6f,0,outer), new Vector3(1.7f,0,outer));
            Wall(hall, new Vector3(4.3f,0,outer), new Vector3(9,0,outer));
            Piece(hall,"Flagstone floor",new Vector3(4.2f,.055f,z),new Vector3(9.7f,.06f,4.9f),
                Mat("Biomes/M_BS_BattlefieldPaving"));
            Prop(hall,"Arch",new Vector3(3,0,outer),0,new Vector3(1,1,.62f));
            var passage = Group(hall,"Garrison ward").gameObject;
            passage.transform.localPosition = new Vector3(3,0,outer);
            var box = passage.AddComponent<BoxCollider>();
            box.center = Vector3.up * 2;
            box.size = new Vector3(2.85f,4,.65f);
            passage.AddComponent<FortressPassage>();
            passage.AddComponent<NavMeshModifier>().ignoreFromBuild = true;
            var volume = passage.AddComponent<NavMeshModifierVolume>();
            volume.center = Vector3.zero;
            volume.size = new Vector3(4,3,1.8f);
            var banner = Mat("Battlefield/M_FortressTeamA");
            for (int j=-1;j<=1;j+=2)
            {
                Piece(hall,"Garrison pennon",new Vector3(3+j*1.53f,2.1f,outer+side*.44f),
                    new Vector3(.38f,1.3f,.04f),banner);
                Prop(hall,"TorchHolder",new Vector3(3+j*1.85f,1.35f,outer+side*.31f),side>0?0:180,Vector3.one);
            }
            // Faction-coloured threads make the defender-only threshold visible from either side.
            for (int j=-1;j<=1;j++)
                Piece(hall,"Ward inlay",new Vector3(3,.106f,outer+j*.21f),new Vector3(2.65f,.025f,.055f),banner);

            // Pitched roof on three exposed hammer-beam frames, with ridge and purlins.
            for (int pitch=-1;pitch<=1;pitch+=2)
            {
                var roof = Piece(hall,"Slate roof slope",new Vector3(4.2f,4.52f,z+pitch*1.32f),
                    new Vector3(10.05f,.16f,2.99f),Stone);
                roof.localRotation = Quaternion.Euler(pitch*23,0,0);
                Beam(hall,"Eave plate",new Vector3(-.75f,3.83f,z+pitch*2.65f),
                    new Vector3(9.15f,3.83f,z+pitch*2.65f),.18f,Timber);
            }
            for (int i=0;i<4;i++)
            {
                float x=-.22f+i*2.91f;
                Beam(hall,"Tie beam",new Vector3(x,3.64f,z-2.37f),new Vector3(x,3.64f,z+2.37f),.19f,Timber);
                for (int j=-1;j<=1;j+=2)
                {
                    Beam(hall,"Principal rafter",new Vector3(x,3.8f,z+j*2.54f),new Vector3(x,4.99f,z),.16f,Timber);
                    Beam(hall,"Knee brace",new Vector3(x,2.78f,z+j*2.29f),new Vector3(x,3.66f,z+j*1.42f),.14f,Timber);
                }
            }
            Beam(hall,"Carved ridge",new Vector3(-.83f,5.08f,z),new Vector3(9.23f,5.08f,z),.17f,Iron);
            if (side > 0)
            {
                Table(hall,new Vector3(6.7f,0,z),2.65f,.94f,.84f);
                Table(hall,new Vector3(6.7f,0,z-1.08f),2.46f,.38f,.46f);
                Table(hall,new Vector3(6.7f,0,z+1.08f),2.46f,.38f,.46f);
                Piece(hall,"Campaign chart",new Vector3(6.77f,.927f,z),new Vector3(1.20f,.018f,.67f),Mat("Biomes/M_BS_OldCloth"));
                for (int i=0;i<5;i++)
                    Piece(hall,"Map counter",new Vector3(6.38f+i*.17f,.96f,z+.14f*Mathf.Sin(i*2)),
                        new Vector3(.08f,.048f,.08f),i%2==0?Iron:Timber, false, PrimitiveType.Cylinder);
                Prop(hall,"Barrel",new Vector3(.23f,0,z+.87f),22,Vector3.one,true);
            }
            else
            {
                Prop(hall,"WeaponRack",new Vector3(7.5f,0,z-.95f),12,Vector3.one,true);
                Prop(hall,"WeaponRack",new Vector3(.1f,0,z),90,Vector3.one,true);
                Prop(hall,"Crate",new Vector3(7.7f,0,z+.89f),-7,Vector3.one,true);
                Prop(hall,"Barrel",new Vector3(6.7f,0,z+.97f),0,Vector3.one,true);
                Table(hall,new Vector3(5.82f,0,z-1.5f),1.85f,.7f,.8f);
            }
        }

        private static void Table(Transform room,Vector3 pos,float length,float width,float height)
        {
            Piece(room,"Oak plank top",pos+Vector3.up*height,new Vector3(length,.15f,width),Timber,true);
            for (int i=-1;i<=1;i+=2)
                Piece(room,"Trestle",pos+new Vector3(i*length*.34f,height*.49f,0),
                    new Vector3(.16f,height,width*.85f),Timber,true);
        }

        private static void Yard(Transform root)
        {
            var yard = Group(root,"Open training court");
            for(int i=0;i<2;i++)
            {
                var model = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Environment/Models/SM_TrainingDummy.fbx");
                var dummy = (GameObject)PrefabUtility.InstantiatePrefab(model,yard);
                dummy.transform.SetLocalPositionAndRotation(new Vector3(6.65f,0,-6.8f+i*2.75f),Quaternion.Euler(0,-90,0));
                var mat=AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Materials/ModelPack/M_TrainingDummy.mat");
                foreach(var renderer in dummy.GetComponentsInChildren<MeshRenderer>())
                {
                    renderer.sharedMaterials=Enumerable.Repeat(mat,renderer.sharedMaterials.Length).ToArray();
                    PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
                }
                var block = Group(yard,"Dummy post").gameObject;
                block.transform.localPosition = dummy.transform.localPosition + Vector3.up*.83f;
                block.AddComponent<BoxCollider>().size = new Vector3(.6f,1.66f,.6f);
            }
            Prop(yard,"WeaponRack",new Vector3(7.45f,0,-9.6f),-90,Vector3.one,true);
            for(int i=0;i<3;i++)
                Piece(yard,"Drill line",new Vector3(5.55f-i*1.2f,.11f,-5.43f),
                    new Vector3(.065f,.018f,4.45f),Mat("Biomes/M_BS_OldCloth"));
        }

        private static GameObject BuildAsset()
        {
            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                var root = new GameObject(RootName);
                SceneManager.MoveGameObjectToScene(root,scene);
                Hall(root.transform,1);
                Hall(root.transform,-1);
                Yard(root.transform);
                return PrefabUtility.SaveAsPrefabAsset(root,AssetPath);
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        private static int PassageArea(string name)
        {
            int index=NavMesh.GetAreaFromName(name);
            if(index>=0) return index;
            var settings = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/NavMeshAreas.asset").First());
            var areas=settings.FindProperty("areas");
            for(int i=3;i<areas.arraySize;i++)
            {
                var entry=areas.GetArrayElementAtIndex(i).FindPropertyRelative("name");
                if(!string.IsNullOrEmpty(entry.stringValue)) continue;
                entry.stringValue=name;
                settings.ApplyModifiedPropertiesWithoutUndo();
                return i;
            }
            throw new InvalidOperationException("No navigation area available for "+name);
        }

        [MenuItem("Heroes of Dragonland/Battlefield/Install Fortress Halls")]
        public static void Install()
        {
            var scene=SceneManager.GetActiveScene();
            if(Application.isPlaying || scene.path!=BattlefieldSceneBuilder.ScenePath)
                throw new InvalidOperationException("Open the battlefield in Edit Mode.");
            var prefab=BuildAsset();
            foreach(var team in new[]{TeamId.TeamA,TeamId.TeamB})
            {
                bool blue=team==TeamId.TeamA;
                var fortress=GameObject.Find(blue?"Team A Fortress":"Team B Fortress").transform;
                var root=fortress.Find(RootName);
                if(root==null) root=((GameObject)PrefabUtility.InstantiatePrefab(prefab,fortress)).transform;
                root.name=RootName;
                int area=PassageArea(blue?FortressPassage.BlueArea:FortressPassage.RedArea);
                foreach(var ward in root.GetComponentsInChildren<FortressPassage>())
                {
                    var data=new SerializedObject(ward);
                    data.FindProperty("owner").intValue=(int)team;
                    data.ApplyModifiedPropertiesWithoutUndo();
                    var volume=ward.GetComponent<NavMeshModifierVolume>();
                    volume.area=area;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(volume);
                }
                foreach(var r in root.GetComponentsInChildren<MeshRenderer>().Where(r=>r.name is "Ward inlay" or "Garrison pennon"))
                {
                    r.sharedMaterial=Mat("Battlefield/M_Fortress"+team);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(r);
                }
            }
            Physics.SyncTransforms();
            BattlefieldBalancePass.RebuildNavigation();
        }
    }
}

